using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    // world.json is written with z to the south. Everything below is already turned to Unity: north is +Z.
    [Serializable] public class Plot { public string id, kind; public float x, z, yaw; public int variant; /* a game for guest mode only: owner mode does not know it */ public bool extra; [NonSerialized] public Vector3 Pos; [NonSerialized] public Quaternion Rot; }
    [Serializable] public class Zone { public string id, name, floor; public float[] rect; public float ceiling; public Rect Area; }
    [Serializable] public class Solid { public string id, kind; public float[] rect; public float height; public Rect Area; }
    /// <summary>A chair of the building (h = seat height) or a place to stand (h = 0). Forward of Rot is where the person looks.</summary>
    [Serializable] public class Place { public string id, kind; public float x, z, yaw, h; [NonSerialized] public Vector3 Pos; [NonSerialized] public Quaternion Rot; }
    [Serializable] public class Point { public float x, y, z, yaw; public float[] clerk; public Vector3 Pos => new Vector3(x, y, -z); public Vector3 Clerk => new Vector3(clerk[0], 0, -clerk[1]); }
    [Serializable] public class Points { public Point cage, bar, exit, chandelier; }
    [Serializable] public class RoomLight { public float[] pos, color, dir; public float intensity, radius, angle; }

    /// <summary>The floor plan: zones, walls, plots, walking and way finding.</summary>
    public static partial class World
    {
        [Serializable] private class FileShape { public Point spawn; public Zone[] zones; public Solid[] solids; public Points points; public Plot[] plots; public Place[] seats, stands; }
        [Serializable] private class LightFile { public RoomLight[] items; }
        public static Point Spawn; public static Zone[] Zones; public static Solid[] Solids; public static Points Points; public static Plot[] Plots; public static Place[] Seats, Stands; public static RoomLight[] Lights = new RoomLight[0];

        /// <summary>Width and depth of the space a game takes on the floor (without the seats).</summary>
        public static Vector2 Footprint(string kind) => kind switch
        {
            "blackjack" => new Vector2(2.1f, 1.2f), "ultimate" => new Vector2(2.1f, 1.2f), "baccarat" => new Vector2(2.8f, 1.4f), "roulette" => new Vector2(3f, 1.4f), "craps" => new Vector2(3.6f, 1.6f),
            "poker" => new Vector2(2.7f, 1.5f), "moneywheel" => new Vector2(2.4f, 1.6f), "slot" => new Vector2(.78f, .74f), "keno" => new Vector2(1.4f, .8f), "bingo" => new Vector2(1.6f, .8f), "race" => new Vector2(2.9f, 1.9f), "threecard" => new Vector2(2.1f, 1.2f), "paigow" => new Vector2(2.1f, 1.2f), "war" => new Vector2(2.1f, 1.2f), "faro" => new Vector2(2.4f, 1.25f), "sicbo" => new Vector2(2.46f, 1.24f),
            "scoundrel" => new Vector2(2f, 1.2f), "pazaak" => new Vector2(1.8f, 1.2f), _ => new Vector2(1.5f, 1.2f)
        };

        /// <summary>Extra furniture that belongs to a game but stands beside its table (the bingo blower). In the way only while the game is there.</summary>
        private sealed class Side { public Plot Plot; public Vector3 Local; public Quaternion Home; public Vector2 half; public Plot plot => Plot; public Vector3 at => Plot.Pos + Plot.Rot * Local; public Quaternion rot => Plot.Rot * Quaternion.Inverse(Home); }
        private static readonly List<Side> _extra = new List<Side>(); public static void AddSolid(Plot plot, Vector3 at, float w, float d) { at.y = 0; _extra.Add(new Side { Plot = plot, Local = Quaternion.Inverse(plot.Rot) * (at - plot.Pos), Home = plot.Rot, half = new Vector2(w, d) / 2 }); }

        // ---- the owner moves games and puts things down (Owner\Place*.cs)

        /// <summary>A thing of the owner that is no game: a plant, a sofa, a statue.</summary>
        public sealed class Thing { public string Id; public Vector3 Pos; public Quaternion Rot; public Vector2 Half; }
        public static readonly List<Thing> Things = new List<Thing>();
        /// <summary>The furniture beside a game goes over to the plot that has its model now.</summary>
        internal static void Lend(Plot from, Plot to) { foreach (var e in _extra) if (e.Plot == from) e.Plot = to; }

        private static string _text;
        /// <summary>world.json for owner mode: without the extra games.</summary>
        public static string OwnerText => System.Text.RegularExpressions.Regex.Replace(_text, @",\s*\{[^{}]*""extra""\s*:\s*true[^{}]*\}", "");

        /// <summary>file = a world.json on disk instead of the built-in one, only for tests.</summary>
        public static void Load(string file = null)
        {
            _text = file != null ? System.IO.File.ReadAllText(file) : Resources.Load<TextAsset>("world").text; var f = JsonUtility.FromJson<FileShape>(_text); Seats = f.seats ?? new Place[0]; Stands = f.stands ?? new Place[0]; foreach (var p in Seats.Concat(Stands)) { p.Pos = new Vector3(p.x, 0, -p.z); p.Rot = Quaternion.Euler(0, -p.yaw, 0); } Spawn = f.spawn; Zones = f.zones; Solids = f.solids; Points = f.points; Plots = f.plots;
            foreach (var z in Zones) z.Area = Turn(z.rect); foreach (var s in Solids) s.Area = Turn(s.rect); foreach (var p in Plots) { p.Pos = new Vector3(p.x, 0, -p.z); p.Rot = Quaternion.Euler(0, -p.yaw, 0); }
            var l = Resources.Load<TextAsset>("lights"); if (l != null) Lights = JsonUtility.FromJson<LightFile>("{\"items\":" + l.text + "}").items ?? Lights;
            BuildGrid(_ => true);
        }
        private static Rect Turn(float[] r) => UnityEngine.Rect.MinMaxRect(r[0], -r[3], r[2], -r[1]);
        public static Zone ZoneAt(Vector3 p) => Zones.FirstOrDefault(z => z.Area.Contains(new Vector2(p.x, p.z)));

        // ---- walking: a grid of 25 cm squares, blocked where a body does not fit

        private const float Cell = .25f, X0 = -24.5f, Z0 = -30.5f; private const int NF = 196, NX = NF * MaxFloors, NZ = 244; private static bool[] _blocked; private static readonly bool[] _tight = new bool[NX * NZ]; private static Func<Plot, bool> _filled = _ => true;
        /// <summary>Goes up when furniture came or went.</summary>
        public static int Version { get; private set; } public static IEnumerable<(Vector3 at, Vector2 half)> Beside() => _extra.Where(e => _filled(e.plot)).Select(e => (e.at, Mathf.Abs((e.rot * Vector3.forward).x) > .7f ? new Vector2(e.half.y, e.half.x) : e.half)).Concat(Things.Select(t => (t.Pos, Mathf.Abs((t.Rot * Vector3.forward).x) > .7f ? new Vector2(t.Half.y, t.Half.x) : t.Half)));
        public static void BuildGrid(Func<Plot, bool> filled)
        {
            Version++;
            const float r = .27f; _filled = filled; if (_blocked == null) _blocked = new bool[NX * NZ]; if (_walls == null || _wallsOf != Solids) { _wallsOf = Solids; _walls = new bool[NX * NZ]; for (int k = 0; k < _walls.Length; k++) _walls[k] = true; Paste(_walls, Walls(r, 0, Zones, Solids), 0); } Array.Copy(_walls, _blocked, _walls.Length);
            foreach (var s in GameRoot.Stations) if (s.SeatHeight > .1f && filled(s.Plot)) foreach (var c in s.Chairs) if (c != null) Chair(c.position); foreach (var s in Seats) Chair(s.Pos);
            foreach (var e in _extra) if (filled(e.plot)) for (int j = J(e.at.z) - 5; j <= J(e.at.z) + 5; j++) for (int i = I(e.at.x) - 5; i <= I(e.at.x) + 5; i++) { var q = Quaternion.Inverse(e.rot) * (Mid(i, j) - e.at); if (Mathf.Abs(q.x) < e.half.x + r && Mathf.Abs(q.z) < e.half.y + r) _blocked[j * NX + i] = true; }
            foreach (var o in Things) { int n = Mathf.CeilToInt((o.Half.magnitude + r) / Cell) + 1, ci = I(o.Pos.x), cj = J(o.Pos.z); var inv = Quaternion.Inverse(o.Rot); for (int j = Mathf.Max(0, cj - n); j <= Mathf.Min(NZ - 1, cj + n); j++) for (int i = Mathf.Max(0, ci - n); i <= Mathf.Min(NX - 1, ci + n); i++) { var q = inv * (Mid(i, j) - o.Pos); if (Mathf.Abs(q.x) < o.Half.x + r && Mathf.Abs(q.z) < o.Half.y + r) _blocked[j * NX + i] = true; } }
            foreach (var plot in Plots) if (filled(plot))
            {
                var h = Footprint(plot.kind) / 2 + Vector2.one * r; var inv = Quaternion.Inverse(plot.Rot); int ci = I(plot.Pos.x), cj = J(plot.Pos.z);
                for (int j = Mathf.Max(0, cj - 12); j < Mathf.Min(NZ, cj + 13); j++) for (int i = Mathf.Max(0, ci - 12); i < Mathf.Min(NX, ci + 13); i++) { var q = inv * (Mid(i, j) - plot.Pos); if (Mathf.Abs(q.x) < h.x && Mathf.Abs(q.z) < h.y) _blocked[j * NX + i] = true; }
            }
            for (int j = 0; j < NZ; j++) for (int i = 0; i < NX; i++) { if (!_used[i / NF]) { i += NF - 1; continue; } bool t = false; for (int b = Mathf.Max(0, j - 1); b <= Mathf.Min(NZ - 1, j + 1) && !t; b++) for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(NX - 1, i + 1); a++) if (_blocked[b * NX + a]) { t = true; break; } _tight[j * NX + i] = t; }
        }
        private static bool[] _walls; private static Solid[] _wallsOf;
        /// <summary>The part of the grid that never changes: walls and the furniture of the building.</summary>
        private static bool[] Walls(float r, int floor, Zone[] Zones, Solid[] Solids)
        {
            var g = new bool[NF * NZ]; int I(float x) => Mathf.Clamp((int)((x + floor * Apart - X0) / Cell), 0, NF - 1); Vector3 Mid(int i, int j) => new Vector3(X0 + (i + .5f) * Cell - floor * Apart, 0, Z0 + (j + .5f) * Cell); /* one floor, may run beside the game */
            for (int j = 0; j < NZ; j++) for (int i = 0; i < NF; i++) { var p = Mid(i, j); bool b = true; foreach (var z in Zones) if (z.Area.Contains(new Vector2(p.x, p.z))) { b = false; break; } if (b) foreach (var s in Solids) if (s.Area.Contains(new Vector2(p.x, p.z))) { b = false; break; } g[j * NF + i] = b; }
            foreach (var s in Solids) { float w = s.id.Contains("_lowtable") ? .12f : r; /* only the legs pass a low table: with more room nobody gets to the middle of a sofa */ for (int j = J(s.Area.yMin - w); j <= J(s.Area.yMax + w); j++) for (int i = I(s.Area.xMin - w); i <= I(s.Area.xMax + w); i++) { var p = Mid(i, j); if (p.x > s.Area.xMin - w && p.x < s.Area.xMax + w && p.z > s.Area.yMin - w && p.z < s.Area.yMax + w) g[j * NF + i] = true; } }
            return g;
        }
        private static void Chair(Vector3 c) { for (int j = J(c.z) - 2; j <= J(c.z) + 2; j++) for (int i = I(c.x) - 2; i <= I(c.x) + 2; i++) if (i >= 0 && j >= 0 && i < NX && j < NZ && (Mid(i, j) - new Vector3(c.x, 0, c.z)).sqrMagnitude < .43f * .43f) _blocked[j * NX + i] = true; }
        private static int I(float x) { int k = FloorOf(x); return k * NF + Mathf.Clamp((int)((x + k * Apart - X0) / Cell), 0, NF - 1); } private static int J(float z) => Mathf.Clamp((int)((z - Z0) / Cell), 0, NZ - 1); private static Vector3 Mid(int i, int j) => new Vector3(X0 + (i % NF + .5f) * Cell - i / NF * Apart, 0, Z0 + (j + .5f) * Cell);
        public static bool Free(Vector3 p) => !_blocked[J(p.z) * NX + I(p.x)];

        /// <summary>True when the point is inside a wall, a table or a piece of furniture. Exact, not on the grid.</summary>
        public static bool Inside(Vector3 p) { var q = new Vector2(p.x, p.z); foreach (var s in Solids) if (s.Area.Contains(q)) return true; foreach (var e in _extra) if (_filled(e.plot)) { var l = Quaternion.Inverse(e.rot) * (p - e.at); if (Mathf.Abs(l.x) < e.half.x && Mathf.Abs(l.z) < e.half.y) return true; } foreach (var o in Things) { var l = Quaternion.Inverse(o.Rot) * (p - o.Pos); if (Mathf.Abs(l.x) < o.Half.x && Mathf.Abs(l.z) < o.Half.y) return true; } foreach (var plot in Plots) if ((plot.Pos - p).sqrMagnitude < 9 && _filled(plot)) { var l = Quaternion.Inverse(plot.Rot) * (p - plot.Pos); var h = Footprint(plot.kind) / 2; if (Mathf.Abs(l.x) < h.x && Mathf.Abs(l.z) < h.y) return true; } return false; }

        /// <summary>Moves a walking body and lets it slide along walls and furniture.</summary>
        public static Vector3 Slide(Vector3 p, Vector3 step, float radius = .28f)
        {
            int parts = Mathf.CeilToInt(step.magnitude / .1f); for (int n = 0; n < parts; n++)
            {
                p += step / parts; for (int round = 0; round < 2; round++)
                {
                    foreach (var s in Solids) p = Push(p, new Vector3(s.Area.center.x, 0, s.Area.center.y), Quaternion.identity, s.Area.size / 2, radius);
                    foreach (var e in _extra) if (_filled(e.plot)) p = Push(p, e.at, e.rot, e.half, radius);
                    foreach (var o in Things) if ((o.Pos - p).sqrMagnitude < 9) p = Push(p, o.Pos, o.Rot, o.Half, radius);
                    foreach (var q in Plots) if ((q.Pos - p).sqrMagnitude < 9 && _filled(q)) p = Push(p, q.Pos, q.Rot, Footprint(q.kind) / 2, radius);
                }
            }
            return p;
        }
        private static Vector3 Push(Vector3 p, Vector3 c, Quaternion rot, Vector2 half, float r)
        {
            var l = Quaternion.Inverse(rot) * (p - c); float nx = Mathf.Clamp(l.x, -half.x, half.x), nz = Mathf.Clamp(l.z, -half.y, half.y), dx = l.x - nx, dz = l.z - nz, d = Mathf.Sqrt(dx * dx + dz * dz); if (d >= r) return p;
            if (d > 1e-4f) { l.x = nx + dx / d * r; l.z = nz + dz / d * r; } else if (half.x - Mathf.Abs(l.x) < half.y - Mathf.Abs(l.z)) l.x = Mathf.Sign(l.x) * (half.x + r); else l.z = Mathf.Sign(l.z) * (half.y + r);
            var w = c + rot * l; w.y = p.y; return w;
        }

        private static float[] _cost = new float[NX * NZ], _avoid = new float[NX * NZ]; private static int[] _from = new int[NX * NZ], _stamp = new int[NX * NZ], _avoidStamp = new int[NX * NZ]; private static int _run, _goal, _gi, _gj;
        // a heap of (estimate, cell), smallest first
        private static float[] _hf = new float[4096]; private static int[] _hn = new int[4096]; private static int _heap;
        private static void Add(float f, int n) { if (_heap == _hf.Length) { Array.Resize(ref _hf, _heap * 2); Array.Resize(ref _hn, _heap * 2); } int i = _heap++; while (i > 0) { int up = (i - 1) / 2; if (_hf[up] <= f) break; _hf[i] = _hf[up]; _hn[i] = _hn[up]; i = up; } _hf[i] = f; _hn[i] = n; }
        private static (float f, int n) Take() { var top = (_hf[0], _hn[0]); float f = _hf[--_heap]; int n = _hn[_heap], i = 0; while (true) { int c = i * 2 + 1; if (c >= _heap) break; if (c + 1 < _heap && _hf[c + 1] < _hf[c]) c++; if (_hf[c] >= f) break; _hf[i] = _hf[c]; _hn[i] = _hn[c]; i = c; } _hf[i] = f; _hn[i] = n; return top; }

        /// <summary>A way from a to b around walls and tables, or null when there is none. Keeps off the furniture where there is room, and goes round the given people.</summary>
        public static List<Vector3> Path(Vector3 a, Vector3 b, List<Vector3> people = null) => Open(a, b, people) && Search(int.MaxValue) ? Close(b) : null;
        private static bool Open(Vector3 a, Vector3 b, List<Vector3> people)
        {
            int start = Near(a), goal = Near(b); if (start < 0 || goal < 0) return false; _run++; _heap = 0; _cost[start] = 0; _from[start] = -1; _stamp[start] = _run; _goal = goal; _gi = goal % NX; _gj = goal / NX;
            if (people != null) foreach (var p in people) for (int j = Mathf.Max(0, J(p.z) - 2); j <= Mathf.Min(NZ - 1, J(p.z) + 2); j++) for (int i = Mathf.Max(0, I(p.x) - 2); i <= Mathf.Min(NX - 1, I(p.x) + 2); i++) if ((Mid(i, j) - p).sqrMagnitude < .36f) { _avoidStamp[j * NX + i] = _run; _avoid[j * NX + i] = 14; }
            Add(0, start); return true;
        }
        /// <summary>Looks at so many cells at most. True: finished.</summary>
        private static bool Search(int most)
        {
            int goal = _goal, gi = _gi, gj = _gj; while (_heap > 0)
            {
                if (most-- == 0) return false; var top = Take(); int n = top.n; if (n == goal) break; int i = n % NX, j = n / NX; float h0 = Mathf.Sqrt((i - gi) * (i - gi) + (j - gj) * (j - gj)); if (top.f > _cost[n] + h0 + .01f) continue;
                for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++)
                {
                    if (di == 0 && dj == 0) continue; int x = i + di, y = j + dj; if (x < 0 || y < 0 || x >= NX || y >= NZ) continue; int m = y * NX + x; if (_blocked[m] || di != 0 && dj != 0 && (_blocked[j * NX + x] || _blocked[y * NX + i])) continue;
                    float c = _cost[n] + (di != 0 && dj != 0 ? 1.414f : 1) + (_tight[m] ? .7f : 0) + (_avoidStamp[m] == _run ? _avoid[m] : 0); if (_stamp[m] == _run && c >= _cost[m] - .001f) continue; _stamp[m] = _run; _cost[m] = c; _from[m] = n; Add(c + Mathf.Sqrt((x - gi) * (x - gi) + (y - gj) * (y - gj)), m);
                }
            }
            return true;
        }
        private static List<Vector3> Close(Vector3 b)
        {
            int goal = _goal; if (_stamp[goal] != _run) return null; var raw = new List<int>(); for (int n = goal; n >= 0; n = _from[n]) raw.Add(n); raw.Reverse(); Vector3 At(int k) => Mid(raw[k] % NX, raw[k] / NX);
            var way = new List<Vector3> { At(0) }; int at = 0; while (at < raw.Count - 1) { int far = Mathf.Min(raw.Count - 1, at + 60); while (far > at + 1 && !Straight(raw, at, far)) far -= Mathf.Max(1, (far - at) / 4); way.Add(At(far)); at = far; }
            if (Free(b)) way[way.Count - 1] = b; return way;
        }
        /// <summary>The same search, a little in every frame: a way through the whole house takes several milliseconds. It has lists of its own, so other ways can be asked for in between.</summary>
        public sealed class Slow
        {
            private float[] _c = new float[NX * NZ], _a = new float[NX * NZ], _f = new float[4096]; private int[] _fr = new int[NX * NZ], _st = new int[NX * NZ], _as = new int[NX * NZ], _hc = new int[4096]; private int _r, _h, _g, _i, _j; private Vector3 _to;
            public bool Done { get; private set; } = true; public List<Vector3> Way { get; private set; }
            private void Swap() { (_cost, _c) = (_c, _cost); (_avoid, _a) = (_a, _avoid); (_hf, _f) = (_f, _hf); (_from, _fr) = (_fr, _from); (_stamp, _st) = (_st, _stamp); (_avoidStamp, _as) = (_as, _avoidStamp); (_hn, _hc) = (_hc, _hn); (_run, _r) = (_r, _run); (_heap, _h) = (_h, _heap); (_goal, _g) = (_g, _goal); (_gi, _i) = (_i, _gi); (_gj, _j) = (_j, _gj); }
            public void Begin(Vector3 a, Vector3 b, List<Vector3> people) { _to = b; Way = null; Swap(); try { Done = !Open(a, b, people); } finally { Swap(); } }
            public void Step(int cells) { if (Done) return; Swap(); try { if (Search(cells)) { Done = true; Way = Close(_to); } } finally { Swap(); } }
        }
        /// <summary>The straight line may replace a piece of the way when it is free and no closer to furniture and people than the piece itself.</summary>
        private static bool Straight(List<int> raw, int from, int to)
        {
            int tight = 1; for (int k = from; k <= to; k++) if (Costly(raw[k])) tight++; Vector3 a = Mid(raw[from] % NX, raw[from] / NX), b = Mid(raw[to] % NX, raw[to] / NX); int n = Mathf.CeilToInt(Vector3.Distance(a, b) / .12f), last = -1; for (int i = 0; i <= n; i++) { var p = Vector3.Lerp(a, b, (float)i / n); int c = J(p.z) * NX + I(p.x); if (c == last) continue; last = c; if (_blocked[c] || Costly(c) && --tight < 0) return false; } return true;
        }
        private static bool Costly(int c) => _tight[c] || _avoidStamp[c] == _run;
        private static int Near(Vector3 p) { int i = I(p.x), j = J(p.z); if (!_blocked[j * NX + i]) return j * NX + i; for (int r = 1; r < 14; r++) for (int dj = -r; dj <= r; dj++) for (int di = -r; di <= r; di++) { if (Mathf.Max(Mathf.Abs(di), Mathf.Abs(dj)) != r) continue; int x = i + di, y = j + dj; if (x >= 0 && y >= 0 && x < NX && y < NZ && !_blocked[y * NX + x]) return y * NX + x; } return -1; }
    }
}
