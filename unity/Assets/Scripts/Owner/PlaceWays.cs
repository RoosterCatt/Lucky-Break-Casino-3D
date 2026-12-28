using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Manager;
using UnityEngine;

namespace Lbc
{
    /// <summary>Answers for the rules whether a thing may stand somewhere: columns, furniture of the building, chairs, doors and the ways between them.
    /// Works on the grid of World with wider people (1.1 m ways). What did not fit before is never held against a new thing.</summary>
    public sealed class PlaceWays : IWays
    {
        private const float Cell = .25f, X0 = -24.5f, Z0 = -30.5f, Wide = .46f, ChairHalf = .2f; private const int NX = 196, NZ = 244;
        /// <summary>Chairs and dealer of a kind of game, in the space of the table.</summary>
        public sealed class Shape { public Vector3[] Seats; public Vector3? Dealer; public bool Chairs; }
        private sealed class Body { public string Id; public Vector3 At; public Quaternion Rot; public Vector2 Half; public Vector3[] Seats = new Vector3[0]; public bool Chairs; public Vector3? Dealer; public bool[] Before; }

        private readonly Func<string, string> _kindOf; private readonly Func<bool> _reserved; private static readonly Dictionary<string, Shape> _shapes = new Dictionary<string, Shape>();
        private static bool[] _hall; private static Solid[] _hallOf; private readonly bool[] _others = new bool[NX * NZ], _now = new bool[NX * NZ], _seen = new bool[NX * NZ]; private static readonly int[] _queue = new int[NX * NZ];
        private readonly List<Body> _bodies = new List<Body>(); private int _key; private readonly int[] _room = new int[16], _roomNow = new int[16]; private static byte[] _zone;
        /// <summary>For measuring: how long the answers took.</summary>
        public static double Longest, Sum; public static int Asked;
        /// <summary>What an unbought thing in the hand is ("blackjack", "" for a good): the rules do not say it.</summary>
        public string InHand = "";

        /// <summary>kindOf: the kind of game for an id, "" for a good. reserved: true while the building's fixed places are for sale.</summary>
        public PlaceWays(Func<string, string> kindOf, Func<bool> reserved) { _kindOf = kindOf; _reserved = reserved; }

        public static Shape ShapeOf(string kind)
        {
            if (_shapes.TryGetValue(kind, out var s)) return s; var t = GameRoot.Stations.FirstOrDefault(x => x.Plot.kind == kind); if (t == null) return new Shape { Seats = new Vector3[0] };
            Vector3 L(Vector3 p) { p = t.Root.InverseTransformPoint(p); p.y = 0; return p; }
            return _shapes[kind] = new Shape { Seats = t.Chairs.Where(c => c != null).Select(c => L(c.position)).ToArray(), Dealer = t.Dealer != null ? L(t.Dealer.T.position) : (Vector3?)null, Chairs = t.SeatHeight > .1f };
        }
        private Body Make(Footprint f, string kind)
        {
            var b = new Body { Id = f.Id, At = new Vector3((float)f.X, 0, -(float)f.Z), Rot = Quaternion.Euler(0, -(float)f.Yaw, 0), Half = new Vector2((float)f.Width, (float)f.Depth) / 2 }; if (kind == "") return b;
            var s = ShapeOf(kind); b.Seats = Array.ConvertAll(s.Seats, p => b.At + b.Rot * p); b.Chairs = s.Chairs; if (s.Dealer.HasValue) b.Dealer = b.At + b.Rot * s.Dealer.Value; return b;
        }

        public string Why(Footprint thing, IReadOnlyList<Footprint> others)
        {
            double t = Time.realtimeSinceStartupAsDouble; string why = Answer(thing, others); t = (Time.realtimeSinceStartupAsDouble - t) * 1000; Longest = Math.Max(Longest, t); Sum += t; Asked++; return why;
        }
        private string Answer(Footprint thing, IReadOnlyList<Footprint> others)
        {
            if (thing.Depth <= .2) return OnWall(thing); // pictures and screens; nothing that stands is so thin
            var me = Make(thing, thing.Id == "" ? InHand : _kindOf(thing.Id)); Prepare(others);
            foreach (var s in World.Solids) if (Hits(me, Mid(s.Area), Quaternion.identity, s.Area.size / 2, .01f)) return s.id.StartsWith("column") ? "Into a column." : s.height > 2 ? "Into the wall." : "Something stands there.";
            foreach (var s in World.Seats) if (Gap(me, s.Pos) < .22f) return "Something stands there.";
            foreach (var d in new[] { World.Points.exit.Pos, OwnerMode.BackDoor }) if (Gap(me, d) < 1.2f) return "Keep the door free.";
            if (_reserved()) foreach (var p in World.Plots) if (!p.extra && !GameRoot.IsFilled(p) && p.id != thing.Id && _kindOf(p.id) != "" && !_bodies.Any(b => b.Id == p.id) && Hits(me, p.Pos, p.Rot, World.Footprint(p.kind) / 2, 0)) return "This space is reserved.";
            foreach (var o in _bodies) { foreach (var c in o.Seats) if (o.Chairs && Gap(me, c) < ChairHalf) return "Chairs in the way."; foreach (var c in me.Seats) if (Gap(o, c) < ChairHalf || o.Chairs && me.Chairs && o.Seats.Any(x => (x - c).sqrMagnitude < .16f)) return "Chairs need room."; if (me.Dealer.HasValue && Gap(o, me.Dealer.Value) < .25f || o.Dealer.HasValue && Gap(me, o.Dealer.Value) < .25f) return "Dealer needs room."; }
            foreach (var c in me.Seats) if (World.ZoneAt(c) == null || World.Solids.Any(s => Out(c - Mid(s.Area), s.Area.size / 2) < ChairHalf)) return "Chairs need room.";
            Array.Copy(_others, _now, _now.Length); Stamp(_now, me); Flood(_now);
            foreach (var c in me.Seats) if (!Reached(c, me)) return "No way to it."; if (me.Dealer.HasValue && !Reached(me.Dealer.Value, me)) return "No way for the dealer.";
            Count(_roomNow); for (int i = 0; i < World.Zones.Length; i++) if (_room[i] > 40 && _roomNow[i] < _room[i] * .5f) return "Blocks the way.";
            foreach (var o in _bodies) for (int i = 0; i <= o.Seats.Length; i++) if (o.Before[i] && !Reached(i < o.Seats.Length ? o.Seats[i] : o.Dealer.Value, o)) return "Blocks the way.";
            return "";
        }

        private static string OnWall(Footprint thing)
        {
            var p = new Vector3((float)thing.X, 0, -(float)thing.Z); var rot = Quaternion.Euler(0, -(float)thing.Yaw, 0); // -Z of a picture looks into the room
            foreach (float side in new[] { -.45f, 0, .45f }) { var q = p + rot * new Vector3((float)thing.Width * side, 0, (float)thing.Depth / 2 + .08f); if (!World.Solids.Any(s => s.height > 2.7f && s.Area.Contains(new Vector2(q.x, q.z)))) return "Needs a wall."; }
            return "";
        }

        // ---- the others: once for all pictures of a drag

        /// <summary>Forget what was counted (after loading, or when the house changes).</summary>
        public void Fresh() => _key = 0;
        private void Prepare(IReadOnlyList<Footprint> others)
        {
            int key = 17; foreach (var o in others) key = unchecked(key * 31 + o.GetHashCode()); if (key == 0) key = 1; if (key == _key) return; _key = key; _bodies.Clear(); foreach (var o in others) _bodies.Add(Make(o, _kindOf(o.Id)));
            if (_hall == null || _hallOf != World.Solids) Hall(); Array.Copy(_hall, _others, _hall.Length); foreach (var b in _bodies) Stamp(_others, b); Flood(_others); Count(_room);
            foreach (var b in _bodies) { b.Before = new bool[b.Seats.Length + 1]; for (int i = 0; i < b.Seats.Length; i++) b.Before[i] = Reached(b.Seats[i], b); b.Before[b.Seats.Length] = b.Dealer.HasValue && Reached(b.Dealer.Value, b); }
        }
        private static void Hall()
        {
            _hallOf = World.Solids; _hall = new bool[NX * NZ]; _zone = new byte[NX * NZ]; for (int j = 0; j < NZ; j++) for (int i = 0; i < NX; i++) { var p = At(i, j); int z = Array.FindIndex(World.Zones, x => x.Area.Contains(new Vector2(p.x, p.z))); _zone[j * NX + i] = (byte)(z + 1); _hall[j * NX + i] = z < 0 && !World.Free(p); }
            foreach (var s in World.Solids) Rect(_hall, Mid(s.Area), Quaternion.identity, s.Area.size / 2, s.id.StartsWith("rope") || s.height < 1.3f ? .3f : Wide); foreach (var s in World.Seats) Rect(_hall, s.Pos, Quaternion.identity, Vector2.one * .1f, .3f);
        }
        private static void Stamp(bool[] g, Body b) { Rect(g, b.At, b.Rot, b.Half, Wide); if (b.Chairs) foreach (var c in b.Seats) Rect(g, c, b.Rot, Vector2.one * .15f, Wide); }

        // ---- the grid

        private static Vector3 At(int i, int j) => new Vector3(X0 + (i + .5f) * Cell, 0, Z0 + (j + .5f) * Cell); private static Vector3 Mid(Rect r) => new Vector3(r.center.x, 0, r.center.y); private static int I(float x) => Mathf.Clamp((int)((x - X0) / Cell), 0, NX - 1); private static int J(float z) => Mathf.Clamp((int)((z - Z0) / Cell), 0, NZ - 1);
        private static void Rect(bool[] g, Vector3 c, Quaternion rot, Vector2 half, float more)
        {
            float r = more, reach = half.magnitude + r; Vector3 x = rot * Vector3.right, z = rot * Vector3.forward; for (int j = J(c.z - reach); j <= J(c.z + reach); j++) for (int i = I(c.x - reach); i <= I(c.x + reach); i++) { float dx = X0 + (i + .5f) * Cell - c.x, dz = Z0 + (j + .5f) * Cell - c.z, a = Mathf.Max(0, Mathf.Abs(dx * x.x + dz * x.z) - half.x), b = Mathf.Max(0, Mathf.Abs(dx * z.x + dz * z.z) - half.y); if (a * a + b * b < r * r) g[j * NX + i] = true; }
        }
        /// <summary>Everything that can be reached from the front door.</summary>
        private void Flood(bool[] shut)
        {
            Array.Clear(_seen, 0, _seen.Length); int from = 0, to = 0; var e = World.Points.exit.Pos; for (int j = J(e.z) - 4; j <= J(e.z) + 4; j++) for (int i = I(e.x) - 4; i <= I(e.x) + 4; i++) { int n = j * NX + i; if (!shut[n] && to == 0) { _queue[to++] = n; _seen[n] = true; } }
            var seen = _seen; var q = _queue; while (from < to) { int n = q[from++], m = n + 1; if (!shut[m] && !seen[m]) { seen[m] = true; q[to++] = m; } m = n - 1; if (!shut[m] && !seen[m]) { seen[m] = true; q[to++] = m; } m = n + NX; if (!shut[m] && !seen[m]) { seen[m] = true; q[to++] = m; } m = n - NX; if (!shut[m] && !seen[m]) { seen[m] = true; q[to++] = m; } } // the edge of the grid lies outside the walls and is always shut
        }
        private void Count(int[] rooms) { Array.Clear(rooms, 0, rooms.Length); for (int n = 0; n < _seen.Length; n++) if (_seen[n] && _zone[n] > 0) rooms[_zone[n] - 1]++; }
        /// <summary>Can somebody walk to this chair or place, from the side that is away from the table?</summary>
        private bool Reached(Vector3 p, Body b)
        {
            for (int j = J(p.z) - 5; j <= J(p.z) + 5; j++) for (int i = I(p.x) - 5; i <= I(p.x) + 5; i++) { if (i < 0 || j < 0 || i >= NX || j >= NZ || !_seen[j * NX + i]) continue; var d = At(i, j) - p; if (d.sqrMagnitude < 1.3f && Vector3.Dot(d, p - b.At) > -.05f) return true; } return false;
        }

        // ---- exact distances

        private static float Out(Vector3 l, Vector2 half) { float x = Mathf.Max(0, Mathf.Abs(l.x) - half.x), z = Mathf.Max(0, Mathf.Abs(l.z) - half.y); return Mathf.Sqrt(x * x + z * z); }
        private static float Gap(Body b, Vector3 p) => Out(Quaternion.Inverse(b.Rot) * (new Vector3(p.x, 0, p.z) - b.At), b.Half);
        private static bool Hits(Body a, Vector3 at, Quaternion rot, Vector2 half, float slack)
        {
            var d = at - a.At; if (d.sqrMagnitude > (half.magnitude + a.Half.magnitude) * (half.magnitude + a.Half.magnitude)) return false; Vector3 ax = a.Rot * Vector3.right, az = a.Rot * Vector3.forward, bx = rot * Vector3.right, bz = rot * Vector3.forward;
            foreach (var n in new[] { ax, az, bx, bz }) if (Mathf.Abs(Vector3.Dot(d, n)) > a.Half.x * Mathf.Abs(Vector3.Dot(ax, n)) + a.Half.y * Mathf.Abs(Vector3.Dot(az, n)) + half.x * Mathf.Abs(Vector3.Dot(bx, n)) + half.y * Mathf.Abs(Vector3.Dot(bz, n)) - slack) return false; return true;
        }
    }
}
