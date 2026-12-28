using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Lbc.Games
{
    /// <summary>
    /// Paints vector shapes with smooth edges into memory: the slot symbols and the pictures behind the reels. Used once per
    /// picture at the start. Colours are kept multiplied with their cover. y runs downwards.
    /// </summary>
    public sealed class Ink
    {
        private const int Sub = 4;
        public readonly int W, H; public readonly float[] R, G, B, A; private readonly float _s, _ox, _oy; private readonly List<Vector2Int>[] _cross; private readonly float[] _cov;

        /// <summary>w x h pixels; a point (x, y) of a drawing lands on pixel (ox + x * scale, oy + y * scale).</summary>
        public Ink(int w, int h, float scale = 1, float ox = 0, float oy = 0)
        {
            W = w; H = h; _s = scale; _ox = ox; _oy = oy; int n = w * h; R = new float[n]; G = new float[n]; B = new float[n]; A = new float[n]; _cov = new float[w + 2]; _cross = new List<Vector2Int>[h * Sub]; for (int i = 0; i < _cross.Length; i++) _cross[i] = new List<Vector2Int>();
        }

        // ---- outlines

        private struct Outline { public List<Vector2> P; public bool Closed; }

        /// <summary>M x y, L x y, C (three points), Z; E = ellipse, B = box, a leading N = overlapping parts stay filled.</summary>
        private static List<Outline> Parse(string s, out bool solid)
        {
            solid = false; var all = new List<Outline>(); Outline cur = default; int i = 0; var n = new List<float>();
            void Done() { if (cur.P != null && cur.P.Count > 1) all.Add(cur); cur = default; }
            while (i < s.Length)
            {
                char c = s[i++]; if (c == ' ' || c == '\r' || c == '\n') continue; if (c == 'N') { solid = true; continue; }
                n.Clear(); while (i < s.Length && !char.IsLetter(s[i])) { while (i < s.Length && s[i] == ' ') i++; int a = i; while (i < s.Length && s[i] != ' ' && !char.IsLetter(s[i])) i++; if (i > a) n.Add(F(s.Substring(a, i - a))); }
                switch (c)
                {
                    case 'M': Done(); cur = new Outline { P = new List<Vector2> { new Vector2(n[0], n[1]) } }; for (int k = 2; k + 1 < n.Count; k += 2) cur.P.Add(new Vector2(n[k], n[k + 1])); break;
                    case 'L': for (int k = 0; k + 1 < n.Count; k += 2) cur.P.Add(new Vector2(n[k], n[k + 1])); break;
                    case 'C': for (int k = 0; k + 5 < n.Count; k += 6) { Vector2 p0 = cur.P[cur.P.Count - 1], p1 = new Vector2(n[k], n[k + 1]), p2 = new Vector2(n[k + 2], n[k + 3]), p3 = new Vector2(n[k + 4], n[k + 5]); for (int q = 1; q <= 14; q++) { float t = q / 14f, u = 1 - t; cur.P.Add(u * u * u * p0 + 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * p3); } } break;
                    case 'Z': cur.Closed = true; Done(); break;
                    case 'E': { Done(); var p = new List<Vector2>(); for (int q = 0; q < 44; q++) { float a = q * Mathf.PI / 22; p.Add(new Vector2(n[0] + Mathf.Cos(a) * n[2], n[1] + Mathf.Sin(a) * n[3])); } all.Add(new Outline { P = p, Closed = true }); break; }
                    case 'B': Done(); all.Add(new Outline { P = new List<Vector2> { new Vector2(n[0], n[1]), new Vector2(n[0] + n[2], n[1]), new Vector2(n[0] + n[2], n[1] + n[3]), new Vector2(n[0], n[1] + n[3]) }, Closed = true }); break;
                }
            }
            Done(); return all;
        }
        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        // ---- fillings: #rrggbb, #aarrggbb (as in WPF), L x0 y0 x1 y1;colour at;..., R cx cy rx ry;colour at;...

        private sealed class Paint
        {
            private readonly Color[] _c; private readonly float[] _at; private readonly float[] _g; private readonly bool _round; private Rect _box;
            public Paint(string s)
            {
                if (s[0] == '#') { _c = new[] { Hex(s) }; return; }
                var part = s.Substring(1).Split(';'); _round = s[0] == 'R'; _g = Array.ConvertAll(part[0].Trim().Split(' '), F); _c = new Color[part.Length - 1]; _at = new float[_c.Length];
                for (int i = 0; i < _c.Length; i++) { var q = part[i + 1].Split(' '); _c[i] = Hex(q[0]); _at[i] = F(q[1]); }
            }
            public static Color Hex(string h) => Pal.Hex(h.Length == 9 ? "#" + h.Substring(3) + h.Substring(1, 2) : h);
            public void Fit(Rect box) => _box = box;
            public Color At(float x, float y)
            {
                if (_at == null) return _c[0]; float u = (x - _box.x) / Mathf.Max(.001f, _box.width), v = (y - _box.y) / Mathf.Max(.001f, _box.height), t;
                if (_round) { float a = (u - _g[0]) / _g[2], b = (v - _g[1]) / _g[3]; t = Mathf.Sqrt(a * a + b * b); } else { float dx = _g[2] - _g[0], dy = _g[3] - _g[1]; t = ((u - _g[0]) * dx + (v - _g[1]) * dy) / (dx * dx + dy * dy); }
                if (t <= _at[0]) return _c[0]; for (int i = 1; i < _c.Length; i++) if (t <= _at[i]) return Color.Lerp(_c[i - 1], _c[i], (t - _at[i - 1]) / Mathf.Max(.0001f, _at[i] - _at[i - 1])); return _c[_c.Length - 1];
            }
        }

        /// <summary>Several shapes, one per line: filling | pen~width | outline; "-" = none.</summary>
        public Ink Draw(string art)
        {
            foreach (string raw in art.Split('\n')) { string line = raw.Trim(); if (line.Length == 0) continue; var f = line.Split('|'); Shape(f[0], f[1], f[2]); } return this;
        }
        /// <summary>The space a drawing takes on its field, half line widths included.</summary>
        public static Rect Extent(string art)
        {
            Vector2 lo = Vector2.one * 999, hi = -lo; foreach (string raw in art.Split('\n')) { var f = raw.Trim().Split('|'); if (f.Length < 3) continue; float r = f[1] == "-" ? 0 : F(f[1].Split('~')[1]) / 2; foreach (var q in Parse(f[2], out _)) foreach (var p in q.P) { lo = Vector2.Min(lo, p - Vector2.one * r); hi = Vector2.Max(hi, p + Vector2.one * r); } } return new Rect(lo, hi - lo);
        }
        /// <summary>Lays another picture of the same size on top.</summary>
        public Ink With(Ink o) { for (int i = 0; i < A.Length; i++) { float k = 1 - o.A[i]; R[i] = R[i] * k + o.R[i]; G[i] = G[i] * k + o.G[i]; B[i] = B[i] * k + o.B[i]; A[i] = A[i] * k + o.A[i]; } return this; }
        public void Shape(string fill, string pen, string path)
        {
            var o = Parse(path, out bool solid); if (o.Count == 0) return; Vector2 lo = o[0].P[0], hi = lo; foreach (var q in o) foreach (var p in q.P) { lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p); } var box = new Rect(lo, hi - lo);
            if (fill != "-") { foreach (var q in o) for (int i = 0; i < q.P.Count; i++) Edge(q.P[i], q.P[(i + 1) % q.P.Count]); Flush(new Paint(fill), box, solid); }
            if (pen != "-") { var p = pen.Split('~'); float r = F(p[1]) / 2; foreach (var q in o) { int n = q.P.Count; for (int i = 0; i < (q.Closed ? n : n - 1); i++) Bar(q.P[i], q.P[(i + 1) % n], r); foreach (var c in q.P) Dot(c, r); } Flush(new Paint(p[0]), box, true); }
        }
        private void Bar(Vector2 a, Vector2 b, float r) { var d = b - a; if (d.sqrMagnitude < 1e-8f) return; d = d.normalized * r; var n = new Vector2(-d.y, d.x); Edge(a + n, a - n); Edge(a - n, b - n); Edge(b - n, b + n); Edge(b + n, a + n); }
        private void Dot(Vector2 c, float r) { int n = r * _s > 4 ? 16 : 8; var last = c + new Vector2(r, 0); for (int i = 1; i <= n; i++) { float a = i * 2 * Mathf.PI / n; /* same way round as Bar, or the two would cancel each other */ var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; Edge(last, p); last = p; } }

        private void Edge(Vector2 a, Vector2 b)
        {
            float x0 = (_ox + a.x * _s), y0 = (_oy + a.y * _s) * Sub, x1 = (_ox + b.x * _s), y1 = (_oy + b.y * _s) * Sub; if (y0 == y1) return; int dir = 1; if (y0 > y1) { (x0, x1) = (x1, x0); (y0, y1) = (y1, y0); dir = -1; }
            int from = Mathf.Max(0, Mathf.CeilToInt(y0 - .5f)), to = Mathf.Min(_cross.Length - 1, Mathf.CeilToInt(y1 - .5f) - 1); float k = (x1 - x0) / (y1 - y0); for (int s = from; s <= to; s++) _cross[s].Add(new Vector2Int(Mathf.RoundToInt((x0 + (s + .5f - y0) * k) * 256), dir));
        }
        private static readonly Comparison<Vector2Int> ByX = (a, b) => a.x.CompareTo(b.x);
        private void Flush(Paint paint, Rect box, bool solid)
        {
            paint.Fit(box); for (int y = 0; y < H; y++)
            {
                int lo = W, hi = -1; for (int s = y * Sub; s < (y + 1) * Sub; s++)
                {
                    var l = _cross[s]; if (l.Count == 0) continue; l.Sort(ByX); int wind = 0; for (int i = 0; i + 1 < l.Count; i++) { wind += l[i].y; if (solid ? wind != 0 : (i & 1) == 0) Span(l[i].x / 256f, l[i + 1].x / 256f, ref lo, ref hi); } l.Clear();
                }
                for (int x = lo; x <= hi; x++) { float c = Mathf.Min(1, _cov[x]); _cov[x] = 0; if (c <= .002f) continue; var p = paint.At((x + .5f - _ox) / _s, (y + .5f - _oy) / _s); Over(y * W + x, p, c); }
            }
        }
        private void Span(float a, float b, ref int lo, ref int hi)
        {
            a = Mathf.Max(0, a); b = Mathf.Min(W, b); if (b <= a) return; int i = (int)a, j = Mathf.Min(W - 1, (int)b); if (i >= W) return; lo = Mathf.Min(lo, i); hi = Mathf.Max(hi, j); if (i == j) { _cov[i] += (b - a) / Sub; return; }
            _cov[i] += (i + 1 - a) / Sub; for (int x = i + 1; x < j; x++) _cov[x] += 1f / Sub; _cov[j] += (b - j) / Sub;
        }
        private void Over(int i, Color c, float cover) { float a = c.a * cover, k = 1 - a; R[i] = R[i] * k + c.r * a; G[i] = G[i] * k + c.g * a; B[i] = B[i] * k + c.b * a; A[i] = A[i] * k + a; }

        // ---- finish

        private float[] Blurred(float[] src, int r, bool upDownOnly = false)
        {
            var a = (float[])src.Clone(); var b = new float[a.Length]; for (int pass = 0; pass < 2; pass++)
            {
                if (upDownOnly) (a, b) = (b, a); else for (int y = 0; y < H; y++) { float sum = 0; for (int x = -r; x < W; x++) { if (x + r < W) sum += a[y * W + x + r]; if (x - r - 1 >= 0) sum -= a[y * W + x - r - 1]; if (x >= 0) b[y * W + x] = sum / (2 * r + 1); } }
                for (int x = 0; x < W; x++) { float sum = 0; for (int y = -r; y < H; y++) { if (y + r < H) sum += b[(y + r) * W + x]; if (y - r - 1 >= 0) sum -= b[(y - r - 1) * W + x]; if (y >= 0) a[y * W + x] = sum / (2 * r + 1); } }
            }
            return a;
        }
        private float Get(float[] f, int x, int y) => f[Mathf.Clamp(y, 0, H - 1) * W + Mathf.Clamp(x, 0, W - 1)];

        /// <summary>Makes a flat drawing look like polished enamel: rounded edges, shine on top, a rim in the given colour and a soft shadow.</summary>
        public void Gloss(Color rim)
        {
            var near = Blurred(A, 3); var wide = Blurred(A, 7); int d = 4; var shade = new float[A.Length];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                int i = y * W + x; float a = A[i]; if (a < .01f) continue; float slope = Get(near, x + d, y + d) - Get(near, x - d, y - d), body = Get(wide, x + 7, y + 7) - Get(wide, x - 7, y - 7), lum = (R[i] + G[i] + B[i]) / 3;
                R[i] = lum + (R[i] - lum) * 1.14f; G[i] = lum + (G[i] - lum) * 1.14f; B[i] = lum + (B[i] - lum) * 1.14f;
                float up = Mathf.Clamp01(slope * .75f + body * .3f), down = Mathf.Clamp01(-slope * .5f - body * .3f); float curve = H * (.44f + .1f * Mathf.Sin((float)x / W * Mathf.PI)); if (y < curve) up = Mathf.Min(1, up + .15f * (.45f + .55f * y / curve) * Mathf.Clamp01((wide[i] - .55f) * 3) * Mathf.Clamp01((curve - y) / 3)); up *= a; down = 1 - down;
                R[i] = Mathf.Clamp(R[i] * down * (1 - up) + up, 0, a); G[i] = Mathf.Clamp(G[i] * down * (1 - up) + up, 0, a); B[i] = Mathf.Clamp(B[i] * down * (1 - up) + up * .96f, 0, a);
            }
            var soft = Blurred(A, 5); for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                int i = y * W + x; float edge = Mathf.Clamp01((near[i] - .06f) * 7) * rim.a, sh = Mathf.Clamp01(Get(soft, x - 4, y - 6) * 1.1f) * .55f, a = A[i], ea = edge * (1 - a), sa = sh * (1 - a) * (1 - edge); R[i] += rim.r * ea; G[i] += rim.g * ea; B[i] += rim.b * ea; A[i] = a + ea + sa;
            }
        }
        /// <summary>The same picture smeared up and down, as an eye sees it on a fast reel.</summary>
        public Ink Smear(int r) { var o = new Ink(W, H); Blurred(R, r, true).CopyTo(o.R, 0); Blurred(G, r, true).CopyTo(o.G, 0); Blurred(B, r, true).CopyTo(o.B, 0); Blurred(A, r, true).CopyTo(o.A, 0); return o; }

        /// <summary>Copies the picture into a texture memory of width tw at (tx, ty), counted from the top.</summary>
        public void Into(Color32[] t, int tw, int th, int tx, int ty)
        {
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int i = y * W + x; float a = Mathf.Clamp01(A[i]), k = a > .004f ? 255 / a : 0; t[(th - 1 - ty - y) * tw + tx + x] = new Color32((byte)Mathf.Clamp(R[i] * k, 0, 255), (byte)Mathf.Clamp(G[i] * k, 0, 255), (byte)Mathf.Clamp(B[i] * k, 0, 255), (byte)(a * 255)); }
        }
        public Texture2D Picture() { var px = new Color32[W * H]; Into(px, W, H, 0, 0); var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; t.SetPixels32(px); t.Apply(false, true); return t; }
    }
}
