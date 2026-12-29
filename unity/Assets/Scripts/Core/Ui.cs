using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lbc
{
    public enum Face { Text, Bold, Serif, Digits }

    /// <summary>Colours used all over the game.</summary>
    public static class Pal
    {
        public static readonly Color Gold = Hex("#E3B85A"), GoldDark = Hex("#8E6A28"), Cream = Hex("#F6EDD6"), Ink = Hex("#120E0B"), Glass = new Color(0.055f, 0.043f, 0.035f, 0.9f),
            Felt = Hex("#0E5A3A"), FeltDark = Hex("#0A4029"), Burgundy = Hex("#6B1326"), Red = Hex("#B3202A"), Green = Hex("#1F9A55"), Blue = Hex("#1F4FA0"), Black = Hex("#17171A"),
            Dim = Hex("#A89C84"), Edge = new Color(1, .93f, .8f, .16f), Slab = new Color(.052f, .044f, .038f, .95f), Win = Hex("#6FE08E"), Lose = Hex("#EE7A6A"), Cyan = Hex("#46D7F0"), Purple = Hex("#7A3FC0");
        public static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.magenta;
        public static Color A(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);
    }

    /// <summary>Letters come from the fonts of Windows; nothing is copied into the game.</summary>
    public static class Fonts
    {
        private static readonly TMP_FontAsset[] _made = new TMP_FontAsset[4];
        private static TMP_FontAsset _signs;
        private static readonly (string family, string style)[][] Names =
        {
            new[] { ("Segoe UI", "Regular"), ("Arial", "Regular") }, new[] { ("Segoe UI", "Bold"), ("Arial", "Bold") },
            new[] { ("Georgia", "Bold"), ("Times New Roman", "Bold") }, new[] { ("Bahnschrift", "Regular"), ("Consolas", "Bold") }
        };
        /// <summary>Draws every letter once while the house opens; a new letter in the middle of a walk stops the picture.</summary>
        public static void Warm(Face f) { const string Odd = "\u00A2\u00B0\u00B7\u00D7\u2013\u201C\u201D\u2192\u2212\u2605\u265A\u265B\u265E\u2660\u2663\u2665\u2666\u2713"; var sb = new System.Text.StringBuilder(); for (char c = ' '; c < 127; c++) sb.Append(c); Get(f).TryAddCharacters(sb + Odd, out string rest); if (_signs != null && !string.IsNullOrEmpty(rest)) _signs.TryAddCharacters(rest); }
        /// <summary>Linux has no Segoe UI and no Georgia: free fonts from Resources/fonts take their places.</summary>
        private static readonly string[] Files = { "Lato-Regular", "Lato-Bold", "DejaVuSerif-Bold", "Lato-Bold" };
        private static TMP_FontAsset Free(string file) { var f = Resources.Load<Font>("fonts/" + file); return f == null ? null : TMP_FontAsset.CreateFontAsset(f, 72, 7, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024); }
        public static TMP_FontAsset Get(Face f)
        {
            if (_made[(int)f] != null) return _made[(int)f];
            TMP_FontAsset a = null;
            if (!Keys.Windows) a = Free(Files[(int)f]); if (a == null) foreach (var (family, style) in Names[(int)f]) { a = TMP_FontAsset.CreateFontAsset(family, style, 72); if (a != null) break; }
            if (a == null) a = TMP_Settings.defaultFontAsset;
            if (_signs == null && !Keys.Windows) _signs = Free("DejaVuSans"); if (_signs == null) _signs = TMP_FontAsset.CreateFontAsset("Segoe UI Symbol", "Regular", 72);
            if (_signs != null && a.fallbackFontAssetTable == null) a.fallbackFontAssetTable = new List<TMP_FontAsset>(); if (_signs != null && !a.fallbackFontAssetTable.Contains(_signs)) a.fallbackFontAssetTable.Add(_signs);
            return _made[(int)f] = a;
        }
    }

    /// <summary>Simple shapes made once in code.</summary>
    public static class Shapes
    {
        private static Sprite Make(int size, float border, Func<float, float, float> alpha)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var px = new Color32[size * size]; float h = size / 2f;
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) px[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(alpha(x + .5f - h, y + .5f - h))));
            t.SetPixels32(px); t.Apply(true, false);
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, Vector4.one * border);
        }
        private static float Box(float x, float y, float half, float r) { float dx = Mathf.Max(Mathf.Abs(x) - half + r, 0), dy = Mathf.Max(Mathf.Abs(y) - half + r, 0); return r - Mathf.Sqrt(dx * dx + dy * dy); }
        private static Sprite _round, _outline, _circle, _ring, _soft, _wedge;
        public static Sprite Round => _round ??= Make(64, 30, (x, y) => Box(x, y, 31.5f, 28) + .5f);
        public static Sprite Outline => _outline ??= Make(64, 30, (x, y) => { float d = Box(x, y, 31.5f, 28); return Mathf.Min(d + .5f, 5f - d); });
        public static Sprite Circle => _circle ??= Make(256, 0, (x, y) => 127f - Mathf.Sqrt(x * x + y * y));
        public static Sprite Ring => _ring ??= Make(256, 0, (x, y) => { float d = 127f - Mathf.Sqrt(x * x + y * y); return Mathf.Min(d, 13f - d); });
        public static Sprite Soft => _soft ??= Make(128, 0, (x, y) => { float d = Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y) / 63f); return d * d * (3 - 2 * d); });
        /// <summary>A full disc used with Image.fillAmount for wheel wedges.</summary>
        public static Sprite Wedge => _wedge ??= Make(512, 0, (x, y) => 255f - Mathf.Sqrt(x * x + y * y));
    }

    /// <summary>
    /// Drawing by plain calls, every frame or once: panels, text, pictures, buttons. The same calls draw the screen
    /// interface and the pictures on 3D surfaces (see <see cref="Pad"/>). Origin top left, y downwards.
    /// On the screen the height is always 1080 units; <see cref="W"/> is the width (2560 on a 21:9 screen).
    /// </summary>
    public sealed class Ui
    {
        private sealed class Cell
        {
            public RectTransform Rt; public GameObject ImgGo, TxtGo, RawGo; public Image Img; public TextMeshProUGUI Txt; public RawImage Raw;
            public string S; public float Size; public Face F;
        }
        private readonly RectTransform _root; private readonly List<Cell> _cells = new List<Cell>(); private int _n;
        private static TextMeshProUGUI _ruler; private static readonly Dictionary<(string, int), float> _widths = new Dictionary<(string, int), float>();
        public float W, H = 1080;
        public Vector2 Mouse { get; private set; } = new Vector2(-999, -999);
        /// <summary>True while the mouse is over a button or panel, so that the table below ignores it.</summary>
        public bool Over { get; private set; }
        public bool Clicked { get; private set; }
        public Action ClickSound;
        private bool _overNow, _modal, _modalNext, _inside; private string _drag; private float _dt;
        private readonly Dictionary<string, float> _anim = new Dictionary<string, float>();
        private sealed class Note { public string S; public Color C; public float T, Life; }
        private readonly List<Note> _notes = new List<Note>();

        public Ui(RectTransform root, bool screen = false) { _root = root; _screen = screen; }

        // ---- size of the texts: only small ones grow, only on the screen, never on tables and machines
        private readonly bool _screen; private bool _scaled; public static float TextScale = 1; internal static float Scale(float size) => Grown(size) / size; private static float Grown(float size) => TextScale == 1 || size >= 34 ? size : Mathf.Min(34, size * TextScale);

        // ---- menus by arrow keys and Enter
        private readonly List<Rect> _stops = new List<Rect>(), _stopsBefore = new List<Rect>(); private Vector2? _focus; private bool _menuNow, _menuBefore, _go; private int _side; private Vector2 _mouseBefore;
        /// <summary>This frame shows a menu: its buttons can be reached with the arrow keys. Call before drawing it.</summary>
        public void Navigate() { if (!_menuNow) _stops.Clear(); _menuNow = true; }
        private void Nav()
        {
            if (!_screen) return; _stopsBefore.Clear(); _stopsBefore.AddRange(_stops); _stops.Clear(); _menuBefore = _menuNow; _menuNow = false; _go = false; _side = 0; Keys.Typing = _typing; _typing = false; if (!_menuBefore) { _focus = null; return; } if (Keys.Listening) return;
            if (!Robot && ((Vector2)Input.mousePosition - _mouseBefore).sqrMagnitude > 9) { _mouseBefore = Input.mousePosition; _focus = null; } Vector2 d = Pressed(KeyCode.DownArrow) ? Vector2.up : Pressed(KeyCode.UpArrow) ? Vector2.down : Pressed(KeyCode.RightArrow) ? Vector2.right : Pressed(KeyCode.LeftArrow) ? Vector2.left : Vector2.zero; if (Pressed(KeyCode.Return) || Pressed(KeyCode.KeypadEnter)) _go = _focus.HasValue; if (d == Vector2.zero || _stopsBefore.Count == 0) return;
            if (_focus.HasValue && !_stopsBefore.Any(r => (r.center - _focus.Value).sqrMagnitude < 4)) _focus = null; if (!_focus.HasValue) { _focus = _stopsBefore[0].center; return; } if (d.x != 0 && _onSlider) { _side = (int)d.x; return; }
            float best = 1e9f; Vector2 from = _focus.Value; Rect here = new Rect(from, Vector2.zero); foreach (var r in _stopsBefore) if ((r.center - from).sqrMagnitude < 4) { here = r; break; } foreach (var r in _stopsBefore) { var v = r.center - from; float along = Vector2.Dot(v, d), off = Mathf.Abs(d.x != 0 ? v.y : v.x); if (along < 6) continue; if (d.x != 0 && off > 12 && (d.x > 0 ? r.xMin < here.xMax - 1 : r.xMax > here.xMin + 1)) continue; /* above or below, not beside: at the edge the arrow stays */ float score = along + off * 2.2f + (d.x != 0 && off > 12 ? 4000 : 0); /* sideways: first of all along the same row */ if (score < best) { best = score; _focus = r.center; } } if (best < 1e9f) ClickSound?.Invoke();
        }
        private bool _onSlider, _typing;
        private bool Stop(float x, float y, float w, float h) { if (!_menuNow || _modal && !_inside) return false; var r = new Rect(x, y, w, h); _stops.Add(r); return _focus.HasValue && (r.center - _focus.Value).sqrMagnitude < 4; }

        internal Vector2? Focus => _focus;
        /// <summary>The arrow keys have chosen a button inside this box.</summary>
        public bool Chosen(float x, float y, float w, float h) => _menuBefore && _focus is Vector2 f && f.x >= x && f.x < x + w && f.y >= y && f.y < y + h;

        /// <summary>A line to type a name into. Escape and Enter stay keys of the menu.</summary>
        public string Edit(float x, float y, float w, string text, int most = 18)
        {
            _typing = true; string typed = Robot ? RobotText : Input.inputString; RobotText = ""; if (_modal && !_inside) typed = ""; foreach (char c in typed) if (c == '\b') { if (text.Length > 0) text = text.Substring(0, text.Length - 1); } else if (!char.IsControl(c) && text.Length < most) text += c;
            Round(x, y, w, 54, 10, new Color(.08f, .06f, .05f)); Outline(x, y, w, 54, 10, Pal.Gold); Text(text + (Time.unscaledTime % 1 < .5f ? "|" : ""), x + 16, y + 10, 30, Pal.Cream, 0, Face.Bold); return text;
        }

        /// <summary>The robot player of the tests: a made-up mouse and keyboard that go the same way as the real ones.</summary>
        public static bool Robot; public static Vector2 RobotMouse; public static bool RobotClick, RobotRight; public static string RobotText = ""; public static KeyCode RobotKey; public static readonly HashSet<KeyCode> RobotHeld = new HashSet<KeyCode>(); public readonly List<(string label, Vector2 at)> Seen = new List<(string, Vector2)>();
        /// <summary>Somebody writes a message or a name: keys mean letters then.</summary>
        public static bool Typing;
        public static bool Held(KeyCode k) => !Typing && ( Robot ? RobotHeld.Contains(k) : Input.GetKey(k));
        public static bool Pressed(KeyCode k) => !Typing && (Robot ? RobotKey == k : Input.GetKeyDown(k));
        public static bool RightClick => !Turning && (Robot ? RobotRight : Input.GetMouseButtonDown(1)); /// <summary>The mouse turns the head at a table, in this picture or the one before: it points at nothing and presses nothing.</summary>
        public static int TurningAt = -9; private static bool Turning => Time.frameCount - TurningAt <= 1;
        public void Begin(float w, float h, bool live)
        {
            _n = 0; W = w; H = h; _dt = Time.deltaTime; _scaled = _screen; TextScale = _scaled ? Options.TextSize : 1; Nav(); Over = _overNow || _modalNext; _overNow = false; _modal = _modalNext; _modalNext = false; _inside = false;
            if (live) { Vector3 m = Input.mousePosition; Mouse = new Vector2(m.x / Screen.width * W, (1 - m.y / Screen.height) * H); Clicked = Input.GetMouseButtonDown(0); }
            else if (Robot && _screen) { Mouse = RobotMouse; Clicked = RobotClick; Seen.Clear(); }
            else { Mouse = new Vector2(-999, -999); Clicked = false; }
            if (_screen && Turning) { Mouse = new Vector2(-999, -999); Clicked = false; }
        }

        private bool _slid; public void End() { if (_screen) { if (!_slid) _onSlider = false; _slid = false; } for (int i = _n; i < _cells.Count; i++) if (_cells[i].Rt.gameObject.activeSelf) _cells[i].Rt.gameObject.SetActive(false); }

        // ---- basic drawing

        private Cell Next()
        {
            if (_n == _cells.Count)
            {
                var go = new GameObject("c", typeof(RectTransform)) { layer = _root.gameObject.layer }; var rt = (RectTransform)go.transform; rt.SetParent(_root, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.sizeDelta = Vector2.zero; _cells.Add(new Cell { Rt = rt });
            }
            var c = _cells[_n++]; if (!c.Rt.gameObject.activeSelf) c.Rt.gameObject.SetActive(true); return c;
        }
        private static void Show(GameObject go, bool on) { if (go != null && go.activeSelf != on) go.SetActive(on); }
        private GameObject Child(Cell c, string n) { var go = new GameObject(n, typeof(RectTransform)) { layer = _root.gameObject.layer }; go.transform.SetParent(c.Rt, false); return go; }

        private static void Place(RectTransform r, float x, float y, float w, float h, float turn)
        {
            r.pivot = new Vector2(.5f, .5f); r.anchorMin = r.anchorMax = new Vector2(.5f, .5f);
            r.anchoredPosition = new Vector2(x + w / 2, -y - h / 2); r.sizeDelta = new Vector2(w, h); r.localRotation = turn == 0 ? Quaternion.identity : Quaternion.Euler(0, 0, -turn);
        }

        /// <summary>A sprite or filled shape. turn is in degrees clockwise.</summary>
        public void Sprite(Sprite s, float x, float y, float w, float h, Color c, float turn = 0, float corner = 0, float fill = 1, bool keepShape = false)
        {
            var cell = Next(); if (cell.Img == null) { cell.ImgGo = Child(cell, "i"); cell.Img = cell.ImgGo.AddComponent<Image>(); cell.Img.raycastTarget = false; }
            Show(cell.ImgGo, true); Show(cell.TxtGo, false); Show(cell.RawGo, false);
            var i = cell.Img; i.sprite = s; i.color = c; i.preserveAspect = keepShape;
            if (corner > 0) { i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 30f / corner; }
            else if (fill < 1) { i.type = Image.Type.Filled; i.fillMethod = Image.FillMethod.Radial360; i.fillOrigin = (int)Image.Origin360.Top; i.fillClockwise = true; i.fillAmount = fill; }
            else i.type = Image.Type.Simple;
            Place(i.rectTransform, x, y, w, h, turn);
        }
        public void Rect(float x, float y, float w, float h, Color c, float turn = 0) => Sprite(null, x, y, w, h, c, turn);
        public void Round(float x, float y, float w, float h, float corner, Color c, float turn = 0) => Sprite(Shapes.Round, x, y, w, h, c, turn, Mathf.Max(1, Mathf.Min(corner, Mathf.Min(w, h) / 2)));
        public void Outline(float x, float y, float w, float h, float corner, Color c, float turn = 0) => Sprite(Shapes.Outline, x, y, w, h, c, turn, Mathf.Max(1, Mathf.Min(corner, Mathf.Min(w, h) / 2)));
        public void Circle(float cx, float cy, float r, Color c) => Sprite(Shapes.Circle, cx - r, cy - r, r * 2, r * 2, c);
        public void Ring(float cx, float cy, float r, Color c) => Sprite(Shapes.Ring, cx - r, cy - r, r * 2, r * 2, c);
        /// <summary>Slice of a disc from a start angle (degrees clockwise from the top).</summary>
        public void Wedge(float cx, float cy, float r, float from, float degrees, Color c) => Sprite(Shapes.Wedge, cx - r, cy - r, r * 2, r * 2, c, from, 0, Mathf.Min(degrees / 360f, .9999f));
        public void Line(float x0, float y0, float x1, float y1, float thick, Color c)
        {
            float dx = x1 - x0, dy = y1 - y0, l = Mathf.Sqrt(dx * dx + dy * dy); Rect((x0 + x1) / 2 - l / 2, (y0 + y1) / 2 - thick / 2, l, thick, c, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
        }
        /// <summary>Frame of a straight box.</summary>
        public void Frame(float x, float y, float w, float h, float thick, Color c) { Rect(x, y, w, thick, c); Rect(x, y + h - thick, w, thick, c); Rect(x, y, thick, h, c); Rect(x + w - thick, y, thick, h, c); }
        public void Texture(Texture t, float x, float y, float w, float h, Color c, float turn = 0)
        {
            var cell = Next(); if (cell.Raw == null) { cell.RawGo = Child(cell, "r"); cell.Raw = cell.RawGo.AddComponent<RawImage>(); cell.Raw.raycastTarget = false; }
            Show(cell.RawGo, true); Show(cell.ImgGo, false); Show(cell.TxtGo, false); cell.Raw.texture = t; cell.Raw.color = c; Place(cell.Raw.rectTransform, x, y, w, h, turn);
        }

        /// <summary>One line of text; align 0 left, 0.5 middle, 1 right; y is the top of the line.</summary>
        public void Text(string s, float x, float y, float size, Color? color = null, float align = 0, Face face = Face.Text) => Put(s, x, y + size * .66f, size, color ?? Pal.Cream, align, face, 0);
        /// <summary>Text around a middle point, made smaller until it fits.</summary>
        public void Center(string s, float cx, float cy, float size, Color? color = null, Face face = Face.Bold, float maxWidth = 0, float turn = 0)
        {
            if (maxWidth > 0) { float w = Width(s, size, face); if (w > maxWidth) { float want = Grown(size) * maxWidth / w; size = TextScale == 1 ? want : want / TextScale; } }
            Put(s, cx, cy, size, color ?? Pal.Cream, .5f, face, turn);
        }
        private void Put(string s, float x, float cy, float size, Color c, float align, Face face, float turn)
        {
            size = Grown(size); var cell = Next();
            if (cell.Txt == null)
            {
                cell.TxtGo = Child(cell, "t"); var t = cell.Txt = cell.TxtGo.AddComponent<TextMeshProUGUI>(); t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow; t.richText = false;
                t.alignment = TextAlignmentOptions.Midline; cell.F = (Face)(-1);
            }
            Show(cell.TxtGo, true); Show(cell.ImgGo, false); Show(cell.RawGo, false); var x2 = cell.Txt;
            if (cell.F != face) { x2.font = Fonts.Get(face); cell.F = face; }
            if (cell.S != s) { x2.text = s; cell.S = s; }
            if (cell.Size != size) { x2.fontSize = size; cell.Size = size; }
            x2.color = c; var a = align == 0 ? TextAlignmentOptions.MidlineLeft : align == 1 ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.Midline; if (x2.alignment != a) x2.alignment = a;
            var r = x2.rectTransform; r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.pivot = new Vector2(align, .5f); r.sizeDelta = new Vector2(10, 10); r.anchoredPosition = new Vector2(x, -cy); r.localRotation = turn == 0 ? Quaternion.identity : Quaternion.Euler(0, 0, -turn);
        }

        /// <summary>Letters along a circle: middle angle in degrees clockwise from the top; inside = readable from the centre outwards at the bottom.</summary>
        public void Arc(string s, float cx, float cy, float radius, float middle, float size, Color color, Face face = Face.Serif, bool inside = false, float spacing = 1.04f)
        {
            float step = Mathf.Rad2Deg / radius, sign = inside ? -1 : 1, total = 0; foreach (char ch in s) total += Width(ch == ' ' ? "n" : ch.ToString(), size, face) * spacing;
            float a = middle - sign * total * step / 2;
            foreach (char ch in s)
            {
                float w = Width(ch == ' ' ? "n" : ch.ToString(), size, face) * spacing * step; a += sign * w / 2; float r = a * Mathf.Deg2Rad;
                if (ch != ' ') Center(ch.ToString(), cx + Mathf.Sin(r) * radius, cy - Mathf.Cos(r) * radius, size, color, face, 0, inside ? a + 180 : a); a += sign * w / 2;
            }
        }

        public static float Width(string s, float size, Face face = Face.Text)
        {
            if (string.IsNullOrEmpty(s)) return 0; size = Grown(size); var key = (s, (int)face); if (_widths.TryGetValue(key, out float w)) return w * size;
            if (_ruler == null) { var go = new GameObject("ruler", typeof(RectTransform), typeof(Canvas)); UnityEngine.Object.DontDestroyOnLoad(go); var t = new GameObject("t", typeof(RectTransform)); t.transform.SetParent(go.transform); _ruler = t.AddComponent<TextMeshProUGUI>(); _ruler.textWrappingMode = TextWrappingModes.NoWrap; _ruler.richText = false; go.GetComponent<Canvas>().enabled = false; }
            _ruler.font = Fonts.Get(face); _ruler.fontSize = 100; w = _ruler.GetPreferredValues(s, 99999, 99999).x / 100f; if (_widths.Count > 6000) _widths.Clear(); _widths[key] = w; return w * size;
        }

        /// <summary>Text broken into lines. Returns the height used.</summary>
        public float Paragraph(string s, float x, float y, float width, float size, Color? c = null, Face face = Face.Text, float align = 0)
        {
            float top = y, ax = x + width * align;
            foreach (string para in s.Split('\n'))
            {
                string line = "";
                foreach (string word in para.Split(' ')) { string next = line.Length == 0 ? word : line + " " + word; if (line.Length > 0 && Width(next, size, face) > width) { Text(line, ax, y, size, c, align, face); y += Grown(size) * 1.32f; line = word; } else line = next; }
                Text(line, ax, y, size, c, align, face); y += Grown(size) * 1.32f;
            }
            return y - top;
        }

        // ---- things that react

        public bool Hover(float x, float y, float w, float h) => (!_modal || _inside) && Mouse.x >= x && Mouse.x < x + w && Mouse.y >= y && Mouse.y < y + h;
        public bool Key(Act a) => a != Act.None && (!_modal || _inside) && Keys.Down(a);
        public bool Key(KeyCode k) => k != KeyCode.None && (!_modal || _inside) && Pressed(k);

        /// <summary>Dark glass with a quiet edge. The mouse does not reach the table through it.</summary>
        public void Panel(float x, float y, float w, float h, float alpha = 1)
        {
            Round(x + 2, y + 6, w, h, 14, new Color(0, 0, 0, .3f * alpha)); Round(x, y, w, h, 14, Pal.A(Pal.Slab, alpha)); Outline(x, y, w, h, 14, Pal.A(Pal.Edge, alpha)); if (Hover(x, y, w, h)) _overNow = true;
        }

        /// <summary>A dialog was opened with <see cref="Modal"/> in this frame.</summary>
        public bool DialogOpen => _modalNext;
        /// <summary>Darkens the screen; what is drawn after this call is the open dialog and gets mouse and keys alone.</summary>
        public void Modal(float dark = .6f) { _modalNext = true; _inside = true; Rect(0, 0, W, H, new Color(0, 0, 0, dark)); }

        /// <summary>A button. True when clicked or when its key is pressed.</summary>
        public bool Button(float x, float y, float w, float h, string label, bool enabled = true, Act key = Act.None, bool primary = false, string sub = null, Color? tone = null)
        {
            bool over = Hover(x, y, w, h); if (over) _overNow = true; bool aim = enabled && Stop(x, y, w, h); string id = label + (int)x + "," + (int)y;
            _anim.TryGetValue(id, out float a); a = Mathf.Lerp(a, (over || aim) && enabled ? 1 : 0, 1 - Mathf.Exp(-_dt * 14)); _anim[id] = a;
            Color face = tone ?? (primary ? Pal.Hex("#D3A548") : new Color(.165f, .142f, .12f, .96f)); if (!enabled) face = new Color(.11f, .1f, .09f, .8f); face = Color.Lerp(face, Pal.Cream, a * (primary ? .25f : .14f));
            float y2 = y - a * 1.5f, corner = Mathf.Min(10, h / 4); if (enabled) Round(x, y + 3, w, h, corner, new Color(0, 0, 0, .35f)); Round(x, y2, w, h, corner, face); if (!primary || !enabled) Outline(x, y2, w, h, corner, enabled ? Color.Lerp(Pal.Edge, Pal.Gold, a) : new Color(1, .93f, .8f, .06f));
            Color ink = !enabled ? new Color(.47f, .44f, .39f) : primary && tone == null ? Pal.Ink : Pal.Cream; string cap = _number > 0 ? _number.ToString() : Keys.Name(key); if (aim) Outline(x - 5, y2 - 5, w + 10, h + 10, corner + 5, Pal.Cream); float size = Mathf.Min(27, h * .44f), cs = Mathf.Min(17, h * .34f), cw = cap == "" ? 0 : Mathf.Max(cs * 1.6f, Width(cap, cs, Face.Bold) + cs * .8f), room = cap == "" ? 20 : 2 * cw + 32;
            // the key stands in a small box at the right; on narrow buttons it stands small above the words
            bool tight = cap != "" && w - room < Mathf.Min(Width(label, size, Face.Bold), w * .5f); Center(label, x + w / 2 - (cap == "" || tight || Width(label, size, Face.Bold) < w - room ? 0 : cw / 2 + 4), y2 + h / 2 - (sub != null ? h * .15f : 0) + (tight ? h * .14f : 0), size, ink, Face.Bold, tight ? w - 14 : cap == "" ? w - 20 : w - cw - 34);
            if (cap != "" && !tight) { float ch = cs * 1.6f, cy = y2 + h / 2 - ch / 2; Round(x + w - cw - 10, cy, cw, ch, 5, Pal.A(ink, .14f)); Center(cap, x + w - 10 - cw / 2, y2 + h / 2, cs, Pal.A(ink, .8f)); }
            if (sub != null) Center(sub, x + w / 2, y2 + h * .74f, size * .66f, ink, Face.Text, w - 16); if (tight) Text(cap, x + w - 9, y2 + 4, 15, Pal.A(ink, .65f), 1, Face.Bold);
            if (Robot && _screen && enabled && (!_modal || _inside)) Seen.Add((label, new Vector2(x + w / 2, y + h / 2))); bool hit = enabled && (over && Clicked || aim && _go || !(_go && key == Act.Confirm) && Key(key)); if (hit) ClickSound?.Invoke(); return hit;
        }
        /// <summary>A row or a card that can be chosen: no box of its own, only a light behind it. What stands in it is drawn after this call.</summary>
        public bool Area(float x, float y, float w, float h, string label, bool chosen = false, Act key = Act.None)
        {
            bool over = Hover(x, y, w, h); if (over) _overNow = true; bool aim = Stop(x, y, w, h); if (chosen) Round(x, y, w, h, 12, new Color(.89f, .72f, .35f, .16f)); else if (key != Act.None) Round(x, y, w, h, 12, new Color(1, .93f, .8f, .05f)); if (over || aim) Round(x, y, w, h, 12, new Color(1, .93f, .8f, .08f)); if (chosen) Round(x, y + 10, 5, h - 20, 3, Pal.Gold); if (aim) Outline(x - 3, y - 3, w + 6, h + 6, 14, Pal.Cream);
            if (Robot && _screen && (!_modal || _inside)) Seen.Add((label, new Vector2(x + w / 2, y + h / 2))); bool hit = over && Clicked || aim && _go || Key(key); if (hit) ClickSound?.Invoke(); return hit;
        }
        private int _number;
        /// <summary>A choice in a talk: its key is the number of the choice, 1 to 9.</summary>
        public bool Choice(int number, float x, float y, float w, float h, string label, bool enabled = true, bool primary = false) { _number = number; bool hit = Button(x, y, w, h, label, enabled, Act.None, primary); _number = 0; if (!hit && enabled && (Key(KeyCode.Alpha0 + number) || Key(KeyCode.Keypad0 + number))) { ClickSound?.Invoke(); hit = true; } return hit; }
        /// <summary>Old form with a fixed key, for work that is not moved over to Act yet.</summary>
        public bool Button(float x, float y, float w, float h, string label, bool enabled, KeyCode key, bool primary = false, string sub = null, Color? tone = null) => Button(x, y, w, h, label, enabled, Act.None, primary, sub, tone) | (enabled && Key(key));

        /// <summary>A row of buttons in the middle of the bottom edge. The first is the main one. Returns the index used, or -1.</summary>
        public int Actions(params (string label, bool enabled, Act key)[] items)
        {
            const float w = 200, gap = 14; float x = W / 2 - (items.Length * (w + gap) - gap) / 2; if (W < 1700) x = Mathf.Max(x, Mathf.Min(724, W - items.Length * (w + gap) - 12)); /* never over the chips on narrow screens */ int hit = -1;
            for (int i = 0; i < items.Length; i++, x += w + gap) if (Button(x, H - 96, w, 66, items[i].label, items[i].enabled, items[i].key, i == 0)) hit = i; return hit;
        }

        public float Slider(float x, float y, float w, float value, string label, string shown)
        {
            Text(label, x, y - 32, 22, Pal.Dim); Text(shown, x + w, y - 32, 22, Pal.Cream, 1, Face.Bold); bool over = Hover(x - 12, y - 12, w + 24, 36); if (over) _overNow = true; bool aim = Stop(x, y - 34, w, 46); if (aim) { _onSlider = true; _slid = true; if (_side != 0) { value = Mathf.Clamp01(value + _side * .05f); _side = 0; } }
            string id = label + (int)y; if (over && Clicked) _drag = id; if (!Input.GetMouseButton(0)) _drag = null; if (_drag == id) value = Mathf.Clamp01((Mouse.x - x) / w);
            Round(x, y, w, 12, 6, new Color(.2f, .17f, .14f)); Round(x, y, Mathf.Max(12, w * value), 12, 6, Pal.GoldDark); if (aim) Circle(x + w * value, y + 6, 16, Pal.Cream); Circle(x + w * value, y + 6, 12, Pal.Gold); return value;
        }
        public void Bar(float x, float y, float w, float h, float value, Color c) { Round(x, y, w, h, h / 2, new Color(.18f, .15f, .13f)); if (value > .01f) Round(x, y, Mathf.Max(h, w * Mathf.Clamp01(value)), h, h / 2, c); }

        /// <summary>A short message at the top of the screen.</summary>
        public void Toast(string s, Color? c = null, float seconds = 3) { _notes.RemoveAll(n => n.S == s); if (_notes.Count > 2) _notes.RemoveAt(0); _notes.Add(new Note { S = s, C = c ?? Pal.Cream, Life = seconds }); }
        public void ClearToasts() => _notes.Clear(); /// <summary>Messages are on the screen now.</summary>
        public bool Noted => _notes.Count > 0; /// <summary>For the tests: what they say.</summary>
        internal string Notes => string.Join(" / ", _notes.Select(n => n.S));
        public void Toasts()
        {
            if (GuestMob.Quiet || GuestMob.WholePage || PauseMenu.OnPot) return; /* they wait until the page is closed */ bool page = GuestMob.PageOpen; float y = page ? 8 : 130; for (int i = _notes.Count - 1; i >= (page ? Mathf.Max(0, _notes.Count - 1) : 0); i--)
            {
                if (i == _notes.Count - 1) y = Mathf.Max(130, Encounters.Low + 10, Hud.Low(this)); /* below the answers and the box of the round */ var n = _notes[i]; n.T += _dt; if (n.T > n.Life) { _notes.RemoveAt(i); continue; }
                float a = Mathf.Min(1, Mathf.Min(n.T * 5, (n.Life - n.T) * 2)), w = Width(n.S, 26, Face.Bold) + 64; Round(W / 2 - w / 2, y, w, 50, 12, Pal.A(Pal.Slab, a)); Outline(W / 2 - w / 2, y, w, 50, 12, Pal.A(Pal.Edge, a)); Center(n.S, W / 2, y + 25, 26, Pal.A(n.C, a)); y += 60;
            }
        }
        public void Prompt(string key, string text, string sub = null)
        {
            float kw = Mathf.Max(38, Width(key, 24, Face.Bold) + 18), w = Mathf.Max(Width(text, 30, Face.Bold) + kw + 56, sub == null ? 0 : Width(sub, 21) + 40), h = sub == null ? 64 : 96, x = W / 2 - w / 2, y = H * .7f;
            Round(x, y, w, h, 14, Pal.Slab); Outline(x, y, w, h, 14, Pal.Edge); Round(x + 16, y + 13, kw, 38, 9, Pal.Gold); Center(key, x + 16 + kw / 2, y + 32, 24, Pal.Ink); Text(text, x + 30 + kw, y + 11, 30, Pal.Cream, 0, Face.Bold); if (sub != null) Center(sub, W / 2, y + 74, 21, Pal.Dim, Face.Text);
        }
    }

    /// <summary>
    /// A picture for a 3D surface, drawn with the calls of <see cref="Ui"/>: printed felt, screens, cards.
    /// Draw again only when something changed.
    /// </summary>
    public sealed class Pad
    {
        public const int Layer = 6;
        private static Camera _cam; private static RectTransform _root; private static Ui _ui;
        public readonly RenderTexture Texture; public readonly int W, H;
        public Pad(int w, int h)
        {
W = w; H = h; Texture = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { useMipMap = true, autoGenerateMips = false, anisoLevel = 8, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp }; Texture.Create();
        }
        // the sheets the pictures are drawn on: kept, because a new one stops the picture for up to 0.2 s when the graphics memory has to be asked for it
        private static readonly List<RenderTexture> _sheets = new List<RenderTexture>();
        private static RenderTexture Sheet(int w, int h)
        {
            int at = _sheets.FindIndex(s => s.width == w && s.height == h); RenderTexture t; if (at >= 0) { t = _sheets[at]; _sheets.RemoveAt(at); } else { if (_sheets.Count == 6) { _sheets[0].Release(); UnityEngine.Object.Destroy(_sheets[0]); _sheets.RemoveAt(0); } t = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "sheet" }; t.Create(); }
            _sheets.Add(t); return t;
        }
        // while loading, hundreds of pictures of a few sizes follow each other: one own sheet, given back when play begins. It used to be a pooled one that was released after going back to the pool;
        // the only crash ever seen (2026-12-25 06:10, "Resolving a destination texture that is NULL") came from that line, in Art.Card. It never happened again, so the reason is likely, not proven.
        private static RenderTexture _first;
        private static RenderTexture First(int w, int h)
        {
            if (_first != null && (_first.width != w || _first.height != h)) FirstGone(); if (_first == null) _first = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "first sheet" }; return _first;
        }
        private static void FirstGone() { if (_first == null) return; _first.Release(); UnityEngine.Object.Destroy(_first); _first = null; }
        /// <summary>Asks for a sheet of this size while the house opens.</summary>
        public static void Keep(int w, int h) => Sheet(w, h);
        public void Draw(Color back, Action<Ui> paint)
        {
            if (_cam == null)
            {
                var far = new Vector3(0, -500, 0); var go = new GameObject("PadCamera"); UnityEngine.Object.DontDestroyOnLoad(go); go.transform.position = far + Vector3.back * 10; _cam = go.AddComponent<Camera>(); _cam.enabled = false; _cam.orthographic = true; _cam.nearClipPlane = .1f; _cam.farClipPlane = 50; _cam.cullingMask = 1 << Layer; _cam.clearFlags = CameraClearFlags.SolidColor;
                var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); Stage.Plain(data);
                var cv = new GameObject("PadCanvas", typeof(RectTransform), typeof(Canvas)) { layer = Layer }; UnityEngine.Object.DontDestroyOnLoad(cv); cv.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace; cv.GetComponent<Canvas>().additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3; _root = (RectTransform)cv.transform; _root.position = far; _ui = new Ui(_root);
            }
            _root.gameObject.SetActive(true); _root.sizeDelta = new Vector2(W, H); _cam.orthographicSize = H / 2f; _cam.aspect = (float)W / H; _cam.backgroundColor = back; if (GameRoot.Ready) FirstGone(); var tmp = GameRoot.Ready ? Sheet(W, H) : First(W, H); if (!tmp.IsCreated() && !tmp.Create() || !Texture.IsCreated() && !Texture.Create()) { Debug.LogError("no graphics memory for a picture of " + W + "x" + H); _root.gameObject.SetActive(false); return; } _cam.targetTexture = tmp;
            float grown = Ui.TextScale; _ui.Begin(W, H, false); paint(_ui); _ui.End(); Ui.TextScale = grown; Canvas.ForceUpdateCanvases(); _cam.Render(); _cam.targetTexture = null; Graphics.Blit(tmp, Texture); Texture.GenerateMips(); _root.gameObject.SetActive(false);
        }
    }
}
