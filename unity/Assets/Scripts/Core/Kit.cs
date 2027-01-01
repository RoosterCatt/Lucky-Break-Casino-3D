using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Core.Poker;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lbc
{
    /// <summary>Models by name, their moving parts, colours and live pictures.</summary>
    public static class Kit
    {
        private static readonly Dictionary<string, GameObject> _models = new Dictionary<string, GameObject>();
        private static readonly Dictionary<(Material, Color), Material> _tints = new Dictionary<(Material, Color), Material>();
        private static readonly Dictionary<(Material, Texture, float), Material> _pics = new Dictionary<(Material, Texture, float), Material>();
        private static Shader _shader;
        public static Shader Shader => _shader != null ? _shader : _shader = Shader.Find("LBC/Surface");
        public static bool Has(string model) { if (!_models.TryGetValue(model, out var m)) _models[model] = m = Resources.Load<GameObject>("models/" + model); return m != null; }

        /// <summary>True when the model is in memory already; asks for nothing.</summary>
        public static bool Loaded(string model) => _models.TryGetValue(model, out var m) && m != null;
        /// <summary>Nobody needs this model any more; Resources.UnloadUnusedAssets may take it.</summary>
        internal static void Forget(string model) => _models.Remove(model);
        /// <summary>Tables were taken away: this shelf kept the pictures of their felts alive, 370 MB for every floor. Whoever still shows one keeps its material; the next one is made again.</summary>
        internal static void ForgetPads() => _pics.Clear();
        /// <summary>A model that was loaded in the background.</summary>
        public static void Known(string model, GameObject loaded) { if (loaded != null) _models[model] = loaded; }

        /// <summary>Puts a model of assets/models into the scene; a missing model becomes a plain empty object.</summary>
        public static GameObject Model(string name, Transform parent, Vector3 at = default, float turn = 0, float scale = 1)
        {
            GameObject go; if (Has(name)) { go = UnityEngine.Object.Instantiate(_models[name], parent); go.name = name; } else { Debug.LogWarning("Model missing: " + name); go = new GameObject(name); go.transform.SetParent(parent, false); }
            go.transform.localPosition = at; go.transform.localRotation = Quaternion.Euler(0, turn, 0); go.transform.localScale = Vector3.one * scale; return go;
        }
        /// <summary>A named part or marker anywhere below a model, or null.</summary>
        public static Transform Find(Transform root, string name) { if (root.name == name) return root; foreach (Transform c in root) { var f = Find(c, name); if (f != null) return f; } return null; }
        public static Transform Find(GameObject root, string name) => Find(root.transform, name);

        private static void Swap(GameObject root, string material, Func<Material, Material> make)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials; bool hit = false; for (int i = 0; i < ms.Length; i++) if (ms[i] != null && ms[i].name == material) { ms[i] = make(ms[i]); hit = true; } if (hit) r.sharedMaterials = ms;
            }
        }
        /// <summary>Colours a tint_ material of one instance. Same colour = shared material, so use a small set of colours.</summary>
        public static void Tint(GameObject root, string material, Color c) => Swap(root, material, m => { if (!_tints.TryGetValue((m, c), out var t)) { _tints[(m, c)] = t = new Material(m) { name = m.name }; t.SetColor("_BaseColor", c); if (m.GetColor("_Emission").maxColorComponent > .01f) t.SetColor("_Emission", c.linear * 2.5f); } return t; });
        /// <summary>Puts a live picture on a canvas_ material. glow &gt; 0 makes it shine like a screen (1 is a normal screen).</summary>
        public static void Canvas(GameObject root, string material, Texture tex, float glow = 0) => Swap(root, material, m => { if (!_pics.TryGetValue((m, tex, glow), out var t)) { _pics[(m, tex, glow)] = t = new Material(m) { name = m.name }; t.SetTexture("_BaseMap", tex); t.SetColor("_BaseColor", Color.white); t.SetFloat("_CanvasGlow", glow); } return t; });
        /// <summary>Glow colour of one material on this instance only.</summary>
        public static Material Own(GameObject root, string material) { Material own = null; Swap(root, material, m => own ??= new Material(m) { name = m.name }); return own; }

        public static Material Clear(Color c, Texture tex = null, bool unlit = true)
        {
            var m = new Material(Shader); m.SetColor("_BaseColor", c); if (tex != null) m.SetTexture("_BaseMap", tex); m.SetFloat("_Unlit", unlit ? 1 : 0); m.SetFloat("_Src", (float)BlendMode.SrcAlpha); m.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0); m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false); m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("DepthNormals", false); return m;
        }
        private static Mesh _quad;
        /// <summary>Flat square of 1 x 1 m lying on the ground, picture top towards +Z.</summary>
        public static GameObject Flat(Transform parent, Material m, string name = "flat")
        {
            if (_quad == null) { _quad = new Mesh { name = "flat", vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) }, uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, normals = Enumerable.Repeat(Vector3.up, 4).ToArray(), triangles = new[] { 0, 1, 2, 0, 2, 3 } }; _quad.RecalculateBounds(); }
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = _quad; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; return go;
        }
        /// <summary>Glowing letters standing in the room.</summary>
        public static TextMeshPro Sign(Transform parent, string text, Vector3 at, float height, Color color, Face face = Face.Serif, float glow = 1.6f)
        {
            var go = new GameObject("sign"); go.transform.SetParent(parent, false); go.transform.localPosition = at; var t = go.AddComponent<TextMeshPro>(); t.font = Fonts.Get(face); t.text = text; t.fontSize = height * 10; t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap; t.color = color; t.rectTransform.sizeDelta = new Vector2(6, 1);
            t.fontMaterial.SetColor("_FaceColor", color * glow); return t;
        }
    }

    /// <summary>Pictures of cards, chips and dice, drawn once.</summary>
    public static class Art
    {
        private static readonly Dictionary<int, Texture> _cards = new Dictionary<int, Texture>(); private static readonly Dictionary<decimal, Texture> _chips = new Dictionary<decimal, Texture>(); private static Texture _back, _die;
        private static readonly Color Red = Pal.Hex("#C0141F"), Black = Pal.Hex("#15151A");
        // pips: column (-1, 0, 1), row 0 top .. 1 bottom
        private static readonly float[][] Pips =
        {
            null, null, new[] { 0f, 0, 0, 1 }, new[] { 0f, 0, 0, .5f, 0, 1 }, new[] { -1f, 0, 1, 0, -1, 1, 1, 1 }, new[] { -1f, 0, 1, 0, 0, .5f, -1, 1, 1, 1 }, new[] { -1f, 0, 1, 0, -1, .5f, 1, .5f, -1, 1, 1, 1 },
            new[] { -1f, 0, 1, 0, 0, .25f, -1, .5f, 1, .5f, -1, 1, 1, 1 }, new[] { -1f, 0, 1, 0, 0, .25f, -1, .5f, 1, .5f, 0, .75f, -1, 1, 1, 1 }, new[] { -1f, 0, 1, 0, -1, .333f, 1, .333f, 0, .5f, -1, .667f, 1, .667f, -1, 1, 1, 1 },
            new[] { -1f, 0, 1, 0, 0, .167f, -1, .333f, 1, .333f, -1, .667f, 1, .667f, 0, .833f, -1, 1, 1, 1 }
        };
        /// <summary>Draws all cards, chips and the die, a few in each step: done while the house opens, so that nobody waits for the first card at a table.</summary>
        public static System.Collections.IEnumerator Warm() { for (int r = 2; r <= 14; r++) { for (int s = 0; s < 4; s++) Card(new Card((Rank)r, (Suit)s)); yield return null; } _ = CardBack; _ = Die; foreach (decimal v in new decimal[] { 1, 5, 10, 25, 50, 100, 500, 1000 }) Chip(v); yield return null; }
        public static Texture Card(Card c)
        {
            int key = (int)c.Rank * 4 + (int)c.Suit; if (_cards.TryGetValue(key, out var t)) return t; const int w = 320, h = 448; var ink = c.IsRed ? Red : Black; string s = c.SuitGlyph; int r = (int)c.Rank;
            var pad = new Pad(w, h); pad.Draw(Pal.Hex("#FBF8EF"), g =>
            {
                g.Outline(3, 3, w - 6, h - 6, 22, new Color(.75f, .72f, .66f)); if (r == 0) { Joker(g, w, h); return; } /* the joker of Pai Gow Poker is a card without rank */
                for (int k = 0; k < 2; k++) { float a = k * 180, x = k == 0 ? 38 : w - 38, y = k == 0 ? 46 : h - 46, y2 = k == 0 ? 102 : h - 102; g.Center(c.RankLabel, x, y, c.RankLabel.Length > 1 ? 58 : 66, ink, Face.Bold, 0, a); g.Center(s, x, y2, 52, ink, Face.Bold, 0, a); }
                if (r == 14) g.Center(s, w / 2f, h / 2f, 230, ink);
                else if (r <= 10) { var p = Pips[r]; for (int i = 0; i < p.Length; i += 2) g.Center(s, w / 2f + p[i] * 62, 74 + p[i + 1] * (h - 148), r > 8 ? 76 : 88, ink, Face.Bold, 0, p[i + 1] > .5f ? 180 : 0); }
                else
                {
                    var tone = c.IsRed ? Pal.Hex("#B8282F") : Pal.Hex("#2A3F78"); var gold = Pal.Hex("#C99A3C"); g.Round(72, 40, w - 144, h - 80, 14, Color.Lerp(tone, Color.white, .82f)); g.Outline(72, 40, w - 144, h - 80, 14, tone);
                    for (int k = 0; k < 2; k++)
                    {
                        float d = k == 0 ? -1 : 1, a = k * 180, cx = w / 2f, cy = h / 2f; g.Center(r == 13 ? "♚" : r == 12 ? "♛" : "♞", cx, cy + d * 88, 150, tone, Face.Bold, 0, a); g.Center(s, cx + d * 58, cy + d * 142, 40, ink, Face.Bold, 0, a);
                    }
                    g.Rect(72, h / 2f - 15, w - 144, 30, gold); for (int i = 0; i < 6; i++) g.Rect(88 + i * 29, h / 2f - 7, 14, 14, tone, 45);
                }
            });
            return _cards[key] = pad.Texture;
        }
        private static void Joker(Ui g, int w, int h)
        {
            Color violet = Pal.Hex("#5B2A86"), gold = Pal.Hex("#C99A3C"); for (int k = 0; k < 2; k++) for (int i = 0; i < 5; i++) g.Center("JOKER"[i].ToString(), k == 0 ? 32 : w - 32, k == 0 ? 42 + i * 40 : h - 42 - i * 40, 40, violet, Face.Bold, 0, k * 180);
            g.Round(72, 40, w - 144, h - 80, 14, Color.Lerp(violet, Color.white, .84f)); g.Outline(72, 40, w - 144, h - 80, 14, violet); for (int i = 0; i < 12; i++) { float a = i * 30 * Mathf.Deg2Rad; g.Circle(w / 2f + Mathf.Sin(a) * 66, h / 2f - Mathf.Cos(a) * 66, i % 3 == 0 ? 11 : 6, i % 3 == 0 ? gold : violet); }
            g.Center("★", w / 2f, h / 2f, 120, gold); foreach (int s in new[] { -1, 1 }) g.Center("★", w / 2f, h / 2f + s * 138, 40, violet);
        }
        public static Texture CardBack
        {
            get
            {
                if (_back != null) return _back; const int w = 320, h = 448; var pad = new Pad(w, h); pad.Draw(Pal.Hex("#F3EBDB"), g =>
                {
                    g.Round(16, 16, w - 32, h - 32, 14, Pal.Hex("#6B1326")); for (int j = 0; j < 14; j++) for (int i = 0; i < 9; i++) { g.Rect(26 + i * 31, 20 + j * 30.4f, 16, 16, new Color(.89f, .72f, .35f, .4f), 45); g.Rect(30 + i * 31, 24 + j * 30.4f, 8, 8, Pal.Hex("#6B1326"), 45); }
                    g.Outline(24, 24, w - 48, h - 48, 10, Pal.Gold); g.Circle(w / 2f, h / 2f, 74, Pal.Hex("#4A0B19")); g.Ring(w / 2f, h / 2f, 74, Pal.Gold); g.Center("LB", w / 2f, h / 2f, 76, Pal.Gold, Face.Serif);
                }); return _back = pad.Texture;
            }
        }
        public static (Color body, Color spots) ChipColors(decimal v) => v >= 100000 ? (Pal.Hex("#16264E"), Pal.Hex("#E8C46A")) : v >= 25000 ? (Pal.Hex("#E9E2CE"), Pal.Hex("#8A1F2B")) : v >= 10000 ? (Pal.Hex("#0F5A52"), Pal.Hex("#F2D98C")) : v >= 5000 ? (Pal.Hex("#96305F"), Pal.Hex("#F6E8D8")) : v >= 1000 ? (Pal.Hex("#D9A52B"), Pal.Hex("#221A0C")) : v >= 500 ? (Pal.Hex("#6A2C9C"), Pal.Hex("#F2D98C")) : v >= 100 ? (Pal.Hex("#1B1B20"), Pal.Hex("#EDE6D2")) : v >= 50 ? (Pal.Hex("#D0661B"), Pal.Hex("#FFF2DC")) : v >= 25 ? (Pal.Hex("#137A45"), Pal.Hex("#F4EFE0")) : v >= 10 ? (Pal.Hex("#1D4FA8"), Pal.Hex("#F4EFE0")) : v >= 5 ? (Pal.Hex("#B31B26"), Pal.Hex("#F4EFE0")) : (Pal.Hex("#E9E4D6"), Pal.Hex("#2B4C8C"));
        public static string Short(decimal v) => v >= 1000000 ? (v / 1000000).ToString("0.#") + "M" : v >= 10000 ? (v / 1000).ToString("0.#") + "K" : v == Math.Floor(v) ? v.ToString("0") : v.ToString("0.00");
        /// <summary>Top view of a chip, for the screen and for the chip's face.</summary>
        public static Texture Chip(decimal v)
        {
            if (_chips.TryGetValue(v, out var t)) return t; var (b, s) = ChipColors(v); var pad = new Pad(192, 192); pad.Draw(new Color(b.r, b.g, b.b, 0), g => ChipFace(g, 96, 96, 94, v)); return _chips[v] = pad.Texture;
        }
        public static void ChipFace(Ui g, float cx, float cy, float r, decimal v)
        {
            var (b, s) = ChipColors(v); g.Circle(cx, cy, r, b); for (int i = 0; i < 6; i++) { float a = i * 60 * Mathf.Deg2Rad; g.Rect(cx + Mathf.Sin(a) * r * .88f - r * .13f, cy - Mathf.Cos(a) * r * .88f - r * .1f, r * .26f, r * .2f, s, i * 60); }
            g.Circle(cx, cy, r * .7f, s); g.Circle(cx, cy, r * .64f, Color.Lerp(b, Color.black, .12f)); string n = v == 5000 ? "5K" : Short(v); g.Center(n, cx, cy, r * (n.Length > 3 ? .46f : n.Length > 2 ? .56f : .72f), v >= 25000 ? s : Color.Lerp(s, Color.white, .4f), Face.Bold);
        }
        public static Texture Die
        {
            get
            {
                if (_die != null) return _die; const int n = 128; var pad = new Pad(n * 3, n * 2); pad.Draw(Pal.Hex("#B01420"), g =>
                {
                    for (int f = 0; f < 6; f++) { float x = f % 3 * n + n / 2f, y = f / 3 * n + n / 2f; int v = f + 1; const float o = 32, r = 13; void D(float dx, float dy) => g.Circle(x + dx * o, y + dy * o, r, Color.white); if (v % 2 == 1) D(0, 0); if (v > 1) { D(-1, -1); D(1, 1); } if (v > 3) { D(1, -1); D(-1, 1); } if (v == 6) { D(-1, 0); D(1, 0); } }
                }); return _die = pad.Texture;
            }
        }
    }

    /// <summary>One card in the room. Face up or down, moves by <see cref="Station.Move"/>.</summary>
    public sealed class CardObj
    {
        public const float W = .0635f, D = .0889f; public readonly GameObject Go; public Transform T => Go.transform; public Card? Card { get; private set; } public bool FaceUp = true;
        public CardObj(Transform parent, Card? card, float scale) { Go = Kit.Model("card", parent, default, 0, scale); Kit.Canvas(Go, "canvas_back", Art.CardBack); Show(card); }
        public void Show(Card? card) { Card = card; Kit.Canvas(Go, "canvas_front", card.HasValue ? Art.Card(card.Value) : Art.CardBack); }
        public static Quaternion Rot(float turn, bool up) => Quaternion.Euler(0, turn, up ? 0 : 180);
    }

    /// <summary>Columns of real chips for an amount of money.</summary>
    public sealed class ChipStack
    {
        private static readonly decimal[] Values = { 100000, 25000, 10000, 5000, 1000, 500, 100, 50, 25, 10, 5, 1 }; private const float R = .0195f, T = .0034f;
        private readonly List<(decimal v, GameObject go)> _chips = new List<(decimal, GameObject)>(); public readonly GameObject Go; public Transform Tr => Go.transform; public decimal Amount { get; private set; } = -1; private readonly float _scale; private readonly int _perColumn;
        public ChipStack(Transform parent, Vector3 at, float scale = 1.25f, int perColumn = 12) { Go = new GameObject("chips"); Go.transform.SetParent(parent, false); Go.transform.localPosition = at; _scale = scale; _perColumn = perColumn; Set(0); }
        public float Height => Mathf.Min(_chips.Count, _perColumn) * T * _scale;
        public void Set(decimal amount)
        {
            if (amount == Amount) return; Amount = amount; var want = new List<decimal>(); decimal left = amount; foreach (var v in Values) while (left >= v && want.Count < _perColumn * 5) { want.Add(v); left -= v; }
            for (int i = 0; i < want.Count; i++)
            {
                if (i < _chips.Count && _chips[i].v != want[i]) { UnityEngine.Object.Destroy(_chips[i].go); _chips[i] = (want[i], Make(want[i])); } else if (i >= _chips.Count) _chips.Add((want[i], Make(want[i])));
                int col = i / _perColumn, row = i % _perColumn; float a = col == 0 ? 0 : (col - 1) * 60 + 30, d = col == 0 ? 0 : R * 2.06f; var h = i * 137.5f; _chips[i].go.transform.localPosition = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * d + Mathf.Sin(h) * .0006f, row * T, Mathf.Cos(a * Mathf.Deg2Rad) * d + Mathf.Cos(h) * .0006f) * _scale; _chips[i].go.transform.localRotation = Quaternion.Euler(0, h % 360, 0);
            }
            while (_chips.Count > want.Count) { UnityEngine.Object.Destroy(_chips[_chips.Count - 1].go); _chips.RemoveAt(_chips.Count - 1); }
        }
        private GameObject Make(decimal v) { var g = Kit.Model("chip", Go.transform, default, 0, _scale); var (b, s) = Art.ChipColors(v); Kit.Tint(g, "tint_primary", b); Kit.Tint(g, "tint_secondary", s); Kit.Canvas(g, "canvas_face", Art.Chip(v)); return g; }
        public void Destroy() { if (Go != null) UnityEngine.Object.Destroy(Go); }
    }
}
