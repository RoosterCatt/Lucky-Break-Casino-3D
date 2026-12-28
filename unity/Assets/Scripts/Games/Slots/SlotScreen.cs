using System;
using System.Collections.Generic;
using Casino.Core.Slots;
using UnityEngine;

namespace Lbc.Games
{
    /// <summary>
    /// The living screen of the machine the player sits at; there is only one and it moves from cabinet to cabinet.
    /// Four sheets on top of each other: still picture, reels (a mesh that scrolls), shade, and lines or panels.
    /// Units are the pixels of <see cref="SlotSkin"/>.
    /// </summary>
    public sealed class SlotScreen
    {
        private static SlotScreen _one; public static SlotScreen One => _one != null && _one._go != null ? _one : _one = new SlotScreen();
        // a few more for machines where guests play close to the eye
        private static readonly List<SlotScreen> _lent = new List<SlotScreen>();
        /// <summary>A screen for a guest's machine, or null when all are in use.</summary>
        public static SlotScreen Lend(Slot s, SlotSkin k) { _lent.RemoveAll(x => x._go == null); var free = _lent.Find(x => x.Owner == null); if (free == null) { if (_lent.Count >= 4) return null; _lent.Add(free = new SlotScreen()); } free.Take(s, k); return free; }
        public Slot Owner { get; private set; } private SlotSkin _k; private readonly GameObject _go, _overGo; private readonly Pad _back = new Pad(SlotSkin.W, SlotSkin.H), _over = new Pad(SlotSkin.W, SlotSkin.H); private readonly Material _overMat, _reelMat; private readonly Mesh _reels, _shade;
        private readonly List<Vector3> _v = new List<Vector3>(); private readonly List<Vector2> _uv = new List<Vector2>(); private readonly List<int> _t = new List<int>(); private string _shown;

        private SlotScreen()
        {
            _go = new GameObject("slot screen"); Material Sheet(Texture t, int q, bool premultiplied) { var m = Kit.Clear(Color.white, t); m.SetFloat("_Cull", 0); if (premultiplied) m.SetFloat("_Src", 1); m.renderQueue = 3000 + q; return m; }
            Mesh Add(string n, Material m, float z, out GameObject g) { g = new GameObject(n); g.transform.SetParent(_go.transform, false); g.transform.localPosition = new Vector3(0, 0, z); var mesh = new Mesh { name = n }; mesh.MarkDynamic(); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return mesh; }
            Full(Add("back", Sheet(_back.Texture, 1, true), -3, out _)); _reelMat = Sheet(null, 2, false); _reels = Add("reels", _reelMat, -4, out _); var shade = Sheet(SlotSkin.Roll.texture, 3, false); shade.SetColor("_BaseColor", new Color(.05f, .02f, .03f, 1)); _shade = Add("shade", shade, -5, out _); _overMat = Sheet(_over.Texture, 4, true); Full(Add("over", _overMat, -6, out _overGo)); _go.SetActive(false);
        }
        private void Full(Mesh m) { Begin(); Quad(0, 0, SlotSkin.W, SlotSkin.H, 0, 0, 1, 1); End(m); }
        private void Begin() { _v.Clear(); _uv.Clear(); _t.Clear(); }
        private void Quad(float x, float y, float w, float h, float u0, float v0, float u1, float v1)
        {
            int n = _v.Count; x -= SlotSkin.W / 2f; y = SlotSkin.H / 2f - y; _v.Add(new Vector3(x, y - h)); _v.Add(new Vector3(x, y)); _v.Add(new Vector3(x + w, y)); _v.Add(new Vector3(x + w, y - h)); _uv.Add(new Vector2(u0, v0)); _uv.Add(new Vector2(u0, v1)); _uv.Add(new Vector2(u1, v1)); _uv.Add(new Vector2(u1, v0)); _t.Add(n); _t.Add(n + 1); _t.Add(n + 2); _t.Add(n); _t.Add(n + 2); _t.Add(n + 3);
        }
        private void End(Mesh m) { m.Clear(); m.SetVertices(_v); m.SetUVs(0, _uv); m.SetTriangles(_t, 0); m.bounds = new Bounds(Vector3.zero, new Vector3(1400, 900, 20)); }

        public void Take(Slot s, SlotSkin k)
        {
            Owner = s; _k = k; _go.transform.SetParent(s.Root, false); _go.transform.localPosition = Slot.ScreenAt; _go.transform.localRotation = Quaternion.Euler(Slot.Tilt, 0, 0); _go.transform.localScale = Vector3.one * (.48f / SlotSkin.W); _reelMat.SetTexture("_BaseMap", k.Atlas); _shown = null; _overGo.SetActive(false);
            Begin(); for (int r = 0; r < k.M.ReelCount; r++) { var c = k.CellAt(0, r); Quad(c.x, k.Window.y, c.width, k.Window.height, 0, 0, 1, 1); } End(_shade); _go.SetActive(true);
        }
        /// <summary>The player got up: the resting picture of the cabinet shows again.</summary>
        public void Free(Slot s) { if (Owner != s) return; Owner = null; _go.SetActive(false); _go.transform.SetParent(null, false); }

        /// <summary>Redraws the still picture when its text changed.</summary>
        public void Back(string key, Action<Ui> paint) { if (key == _shown) return; _shown = key; _back.Draw(Color.black, paint); }
        public void Over(Action<Ui> paint) { _overGo.SetActive(paint != null); if (paint != null) _over.Draw(Color.clear, paint); }
        public void OverLight(float k) => _overMat.SetColor("_BaseColor", new Color(k, k, k).gamma * new Color(1, 1, 1, k));

        /// <summary>Places the symbols. top = number of the strip place that stands at the first row, may lie between two.</summary>
        public void Reels(SlotReel[] reels, Func<int, int, float> size)
        {
            Begin(); const float u = .25f; float side0 = Mathf.Min(_k.CellW, _k.CellH) * 1.06f; var w = _k.Window; for (int r = 0; r < reels.Length; r++)
            {
                var reel = reels[r]; float cx = _k.CellAt(0, r).center.x; int first = Mathf.FloorToInt(reel.Top - _k.Shift / _k.CellH), last = Mathf.CeilToInt(reel.Top + (w.height - _k.Shift) / _k.CellH);
                for (int i = first; i <= last; i++)
                {
                    int s = reel.At(i); if (s < 0) continue; float side = side0 * (reel.Moving ? 1 : size(i - Mathf.RoundToInt(reel.Top), r)), cy = w.y + _k.Shift + (i - reel.Top + .5f) * _k.CellH, y0 = cy - side / 2, y1 = cy + side / 2; float a = Mathf.Max(y0, w.y), b = Mathf.Min(y1, w.yMax); if (b <= a) continue;
                    float top = 1 - s / 4 * u - (reel.Fast ? .5f : 0); Quad(cx - side / 2, a, side, b - a, s % 4 * u, top - u * (b - y0) / side, s % 4 * u + u, top - u * (a - y0) / side);
                }
            }
            End(_reels);
        }
        /// <summary>Where the mouse points on the screen, in pixels of the picture.</summary>
        public Vector2 Mouse(Ui ui) { var r = GameRoot.MouseRay(ui); var o = _go.transform.InverseTransformPoint(r.origin); var d = _go.transform.InverseTransformDirection(r.direction); if (d.z <= .0001f) return new Vector2(-9999, -9999); var p = o + d * (-o.z / d.z); return new Vector2(p.x + SlotSkin.W / 2f, SlotSkin.H / 2f - p.y); }
    }

    /// <summary>One reel: a piece of strip that runs past the window and stops at the place the rules decided.</summary>
    public sealed class SlotReel
    {
        private const float Settle = .26f; private int[] _seq = new int[0]; private float _pos, _v, _speed, _late = 1; private int _rows;
        public bool Moving { get; private set; } public bool Fast => Moving && _v > _speed * .55f; public float Top { get; private set; } = 1; public bool Resting => !Moving && _late >= 1;
        public int At(int i) => i >= 0 && i < _seq.Length ? _seq[i] : -1;

        /// <summary>The window at a stop with one more symbol above and below it.</summary>
        private static int[] Around(SlotSkin k, Reel reel, int stop, int rows) { var a = new int[rows + 2]; for (int i = 0; i < a.Length; i++) a[i] = k.Index(reel.At(stop - 1 + i)); return a; }
        public void Show(SlotSkin k, Reel reel, int stop, int rows) { _rows = rows; _seq = Around(k, reel, stop, rows); _pos = Top = 1; Moving = false; _late = 1; }
        /// <summary>Runs for the given seconds, then stands at the stop.</summary>
        public void Start(SlotSkin k, Reel reel, int stop, float seconds, float speed)
        {
            var now = new int[_rows + 2]; for (int i = 0; i < now.Length; i++) now[i] = At(i); var end = Around(k, reel, stop, _rows); int lead = Mathf.Max(2, Mathf.RoundToInt(speed * (seconds - .11f))); var s = new List<int>(end); for (int i = 0; i < lead; i++) s.Add(k.Index(reel.At(UnityEngine.Random.Range(0, reel.Length)))); s.AddRange(now); _seq = s.ToArray(); _pos = end.Length + lead + 1; _speed = speed; _v = -speed * .12f; Moving = true; Top = _pos;
        }
        /// <summary>Stop as soon as possible, a little later for each reel to the right.</summary>
        public void Hurry(float rows) { if (Moving) _pos = Mathf.Min(_pos, 1 + rows); }
        /// <summary>True in the moment the reel stops.</summary>
        public bool Step(float dt)
        {
            if (Moving) { _v = Mathf.MoveTowards(_v, _speed, _speed * dt / .2f); _pos -= _v * dt; if (_pos > 1) { Top = _pos; return false; } Moving = false; _late = 0; _pos = Top = 1; return true; }
            if (_late < 1) { _late = Mathf.Min(1, _late + dt / Settle); Top = 1 - .15f * Mathf.Sin(_late * Mathf.PI) * (1 - _late * .5f); if (_late >= 1) Top = 1; } return false;
        }
    }
}
