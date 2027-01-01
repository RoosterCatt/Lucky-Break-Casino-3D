using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    /// <summary>What a player wants in this moment. The only thing the movement needs; with friends the host can work it out again from the same wishes.</summary>
    public struct MoveWish { /* x right, y forward, seen from Yaw, not longer than 1 */ public Vector2 Go; public float Yaw; public bool Sprint, Slow, Crouch, Jump; }

    /// <summary>A thing in the room with a height: wall, table, chair, bar.</summary>
    public sealed class Block { public Vector3 At; public Quaternion Rot = Quaternion.identity; public Vector2 Half; public float Top; public bool Stand, Chair; /* lamp that hangs low over it: height of its lower edge, 0 = none, and half its length and width */ public float Lamp; public Vector2 LampHalf; public Station Station; public Transform T; public string Kind = ""; }

    /// <summary>The body of one player. Player is a number; nothing here knows who sits at this computer.</summary>
    public sealed class Mover
    {
        public int Player; /* the feet */ public Vector3 Pos, Vel; public float Yaw, Breath = 1, Low, Dip; public bool Grounded = true, Tired; /* what the feet stand on, null = the floor */ public Block On; public float Sprinting;
        internal Vector3 Safe, From, To; internal float Climb = -1, ClimbLength; internal Block Goal; internal float Fall, Walked, Rest; /* a sudden sideways push, for the camera to smooth */ public Vector3 Snap;
        public bool Climbing => Climb >= 0; /// <summary>Height of the eyes over the feet.</summary>
        public float Eye => Mathf.Min(Mathf.Lerp(1.66f, .95f, Low) - Dip, Move.UnderLamp(Pos) - Pos.y); /// <summary>How well the body is seen, 1 = standing in the open, less when crouching. For the mob.</summary>
        public float Seen => Mathf.Lerp(1, .45f, Low) * (Pos.y > .4f ? 1.6f : 1); public float Speed => new Vector2(Vel.x, Vel.z).magnitude;
    }

    /// <summary>Walking, sprinting, jumping, crouching and climbing for every body, in one place. Never outside the house, never stuck.</summary>
    public static class Move
    {
        public const float Radius = .28f, Walk = 2.9f, Run = 5.2f, Slow = 1.4f, Low = 1.5f, Gravity = 13, StepUp = .22f, Reach = .8f, Highest = 1.25f; /* a jump of half a metre */ private static readonly float Up = Mathf.Sqrt(2 * Gravity * .5f);
        /// <summary>The body came down on something (null = floor) from this height.</summary>
        public static event Action<Mover, Block, float> Landed; /// <summary>One step was made on something (null = floor).</summary>
        public static event Action<Mover, Block> Stepped;

        // ---- the room with its heights

        private static readonly List<Block> _blocks = new List<Block>(); private static int _version = -1; /// <summary>Things thrown over: in the way for a while.</summary>
        public static readonly List<Block> Extra = new List<Block>();
        /// <summary>Height a body can stand on, 0 = not at all.</summary>
        public static float TableTop(string kind) => kind switch { "craps" => .9f, "poker" => .8f, "moneywheel" => .95f, "keno" => .75f, "bingo" => .75f, "slot" => 0, "race" => 0, _ => .8f };
        private static float FurnitureTop(Solid s) => s.kind switch { "bar" => 1.1f, "endtable" => s.height, "pokertable" => .8f, "sofa" => .46f, "hightable" => 1.05f, "lowtable" => .45f, "seatrow" => .46f, "bin" => .8f, _ => 0 };
        /// <summary>The lamps of the hall over the tables (hall_items.py, table_lamp).</summary>
        private static Block WithLamp(Block b) { (b.Lamp, b.LampHalf) = b.Kind switch { "blackjack" => (2.41f, new Vector2(.6f, .25f)), "ultimate" => (2.41f, new Vector2(.6f, .25f)), "threecard" => (2.41f, new Vector2(.6f, .25f)), "paigow" => (2.41f, new Vector2(.6f, .25f)), "war" => (2.41f, new Vector2(.6f, .25f)), "faro" => (2.41f, new Vector2(1.05f, .2f)), "roulette" => (2.41f, new Vector2(1.05f, .2f)), "baccarat" => (2.41f, new Vector2(1.05f, .2f)), "craps" => (2.41f, new Vector2(1.25f, .2f)), "poker" => (2.24f, new Vector2(.98f, .2f)), "pokertable" => (2.24f, new Vector2(.98f, .2f)), _ => (0, default) }; return b; }
        /// <summary>How high the eyes may be here: whoever stands on a table ducks under its lamp.</summary>
        public static float UnderLamp(Vector3 p)
        {
            if (p.y < .3f) return 99; float most = 99; foreach (var b in Blocks) if (b.Lamp > 0 && Close(b, p)) { var l = Quaternion.Inverse(b.Rot) * (Flat(p) - b.At); float d = new Vector2(Mathf.Max(0, Mathf.Abs(l.x) - b.LampHalf.x), Mathf.Max(0, Mathf.Abs(l.z) - b.LampHalf.y)).magnitude; most = Mathf.Min(most, b.Lamp - .2f + Mathf.Max(0, d - .18f) * 1.6f); } return most;
        }
        public static List<Block> Blocks
        {
            get
            {
                if (_version == World.Version) return _blocks; _version = World.Version; _blocks.Clear(); Extra.Clear();
                foreach (var s in World.Solids) { float t = FurnitureTop(s); _blocks.Add(new Block { At = new Vector3(s.Area.center.x, 0, s.Area.center.y), Half = s.Area.size / 2, Top = t > 0 ? t : 99, Stand = t > 0, Kind = s.kind ?? "wall" }); foreach (var b in _blocks) WithLamp(b); }
                foreach (var (at, half) in World.Beside()) _blocks.Add(new Block { At = at, Half = half, Top = 99, Kind = "beside" });
                foreach (var p in World.Plots) if (GameRoot.IsFilled(p)) { var st = GameRoot.Stations.FirstOrDefault(x => x.Plot == p); if (st == null) continue; float t = TableTop(p.kind); var f = World.Footprint(p.kind) / 2; if (p.kind == "moneywheel") { _blocks.Add(new Block { At = p.Pos + p.Rot * new Vector3(0, 0, .37f), Rot = p.Rot, Half = new Vector2(f.x, f.y - .37f), Top = 99, Kind = p.kind }); _blocks.Add(new Block { At = p.Pos + p.Rot * new Vector3(0, 0, -.4f), Rot = p.Rot, Half = new Vector2(f.x, .4f), Top = t, Stand = true, Station = st, Kind = p.kind }); } else _blocks.Add(WithLamp(new Block { At = p.Pos, Rot = p.Rot, Half = f, Top = t > 0 ? t : 99, Stand = t > 0, Station = st, Kind = p.kind })); }
                foreach (var s in GameRoot.Stations) if (s.SeatHeight > .1f && GameRoot.IsFilled(s.Plot)) foreach (var c in s.Chairs) if (c != null && c.childCount > 0) _blocks.Add(new Block { At = Flat(c.position), Half = Vector2.one * .19f, Top = s.SeatHeight, Stand = true, Chair = true, T = c, Station = s, Kind = "chair" });
                /* chairs of the hall; an armchair on its own is wider, seats of a sofa belong to the sofa */ foreach (var s in World.Seats) if (s.kind == "bar" || s.kind == "poker" || !World.Solids.Any(x => x.Area.Contains(new Vector2(s.Pos.x, s.Pos.z)))) _blocks.Add(new Block { At = s.Pos, Half = Vector2.one * (s.kind == "bar" || s.kind == "poker" ? .19f : .3f), Top = s.h, Stand = true, Chair = true, Kind = "chair" }); return _blocks;
            }
        }
        private static Vector3 Flat(Vector3 p) { p.y = 0; return p; }
        private static float Room(Block b) => b.Chair ? .17f : Radius; // between chairs one squeezes through
        /// <summary>Distance from a point to the edge of a block, negative inside, and the nearest point.</summary>
        private static float Gap(Block b, Vector3 p, out Vector3 near) { var l = Quaternion.Inverse(b.Rot) * (Flat(p) - b.At); float nx = Mathf.Clamp(l.x, -b.Half.x, b.Half.x), nz = Mathf.Clamp(l.z, -b.Half.y, b.Half.y); near = b.At + b.Rot * new Vector3(nx, 0, nz); float d = new Vector2(l.x - nx, l.z - nz).magnitude; return d > 0 ? d : -Mathf.Min(b.Half.x - Mathf.Abs(l.x), b.Half.y - Mathf.Abs(l.z)); }
        private static bool Close(Block b, Vector3 p) { float r = b.Half.x + b.Half.y + .5f; return (b.At.x - p.x) * (b.At.x - p.x) + (b.At.z - p.z) * (b.At.z - p.z) < r * r; }
        private static IEnumerable<Block> Things() { foreach (var b in Blocks) yield return b; foreach (var b in Extra) yield return b; }
        private static bool InWay(Block b, float feet) => b.Top > feet + StepUp;
        private static Vector3 Push(Block b, Vector3 p)
        {
            float r = Room(b); var l = Quaternion.Inverse(b.Rot) * (Flat(p) - b.At); if (Mathf.Abs(l.x) >= b.Half.x + r || Mathf.Abs(l.z) >= b.Half.y + r) return p; float nx = Mathf.Clamp(l.x, -b.Half.x, b.Half.x), nz = Mathf.Clamp(l.z, -b.Half.y, b.Half.y), dx = l.x - nx, dz = l.z - nz, d = Mathf.Sqrt(dx * dx + dz * dz); if (d >= r) return p;
            if (d > 1e-4f) { l.x = nx + dx / d * r; l.z = nz + dz / d * r; } else if (b.Half.x - Mathf.Abs(l.x) < b.Half.y - Mathf.Abs(l.z)) l.x = Mathf.Sign(l.x) * (b.Half.x + r); else l.z = Mathf.Sign(l.z) * (b.Half.y + r); var w = b.At + b.Rot * l; w.y = p.y; return w;
        }
        /// <summary>True when a body with its feet at p stands in nothing and inside the house.</summary>
        public static bool Fits(Vector3 p, float slack = .06f) { if (World.ZoneAt(p) == null && !Floors.Cabin(p)) return false; foreach (var b in Things()) if (InWay(b, p.y) && Close(b, p) && Gap(b, p, out _) < Room(b) - slack) return false; return true; }
        /// <summary>True when no wall stands between two places: every step of the way is in some room.</summary>
        public static bool Open(Vector3 a, Vector3 b) { int n = Mathf.CeilToInt(Flat(b - a).magnitude / .08f); for (int i = 1; i < n; i++) { var p = Vector3.Lerp(a, b, i / (float)n); bool room = false; foreach (var z in World.Zones) if (z.Area.Contains(new Vector2(p.x, p.z))) { room = true; break; } if (!room && !Floors.Cabin(p)) return false; } return true; }
        /// <summary>What carries the feet at this place: the highest thing not above them.</summary>
        private static Block Under(Vector3 p, float feet) { Block best = null; foreach (var b in Things()) if (b.Stand && b.Top <= feet + StepUp && (best == null || b.Top > best.Top) && Close(b, p) && Gap(b, p, out _) <= .05f) best = b; return best; }

        /// <summary>Puts a body somewhere; when something stands there, beside it.</summary>
        public static void Place(Mover b, Vector3 at, float yaw)
        {
            at.y = 0; if (!Fits(at)) { bool found = false; for (int ring = 1; ring < 40 && !found; ring++) for (int i = 0; i < ring * 6 && !found; i++) { float a = i * Mathf.PI * 2 / (ring * 6); var q = at + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * ring * .15f; if (Fits(q) && World.Free(q)) { at = q; found = true; } } if (!found) { at = World.Spawn.Pos; at.y = 0; } }
            b.Pos = b.Safe = at; b.Vel = Vector3.zero; b.Yaw = yaw; b.On = null; b.Grounded = true; b.Climb = -1; b.Fall = b.Dip = b.Low = b.Sprinting = 0;
        }

        /// <summary>The same body once more, for looking ahead.</summary>
        public static void Copy(Mover a, Mover b) { b.Pos = a.Pos; b.Vel = a.Vel; b.Yaw = a.Yaw; b.Low = a.Low; b.Safe = a.Safe; b.On = a.On; b.Grounded = a.Grounded; b.Fall = a.Fall; }

        // ---- one moment

        public static void Step(Mover b, MoveWish w, float dt)
        {
            if (dt <= 0) return; if (float.IsNaN(w.Go.x + w.Go.y + w.Yaw)) w = default; if (w.Go.sqrMagnitude > 1) w.Go.Normalize(); b.Yaw = w.Yaw; if (w.Jump) Leap(b, w); int parts = Mathf.Clamp(Mathf.CeilToInt(dt / .02f), 1, 12); for (int i = 0; i < parts; i++) Part(b, w, dt / parts);
        }
        private static void Leap(Mover b, MoveWish w)
        {
            if (b.Climbing || !b.Grounded ) return; var (goal, to) = Target(b, w); if (goal != null) { b.Goal = goal; b.From = b.Pos; b.To = to; b.Climb = 0; b.ClimbLength = .28f + .34f * (goal.Top - b.Pos.y); b.Vel = Vector3.zero; b.Grounded = false; return; } b.Vel.y = Up; b.Grounded = false; b.On = null; b.Fall = b.Pos.y;
        }
        /// <summary>What a jump would climb on now, null = nothing. For the hint on the screen.</summary>
        public static Block CanClimb(Mover b) => b.Climbing || !b.Grounded ? null : Target(b, new MoveWish { Yaw = b.Yaw }).goal;
        private static (Block goal, Vector3 to) Target(Mover b, MoveWish w)
        {
            var dir = Quaternion.Euler(0, w.Yaw, 0) * (w.Go.sqrMagnitude > .1f ? new Vector3(w.Go.x, 0, w.Go.y) : Vector3.forward); Block best = null; Vector3 at = default; float bs = 99;
            foreach (var t in Things()) if (t.Stand && t.Top > b.Pos.y + StepUp && t.Top <= b.Pos.y + Highest && Close(t, b.Pos))
                { float d = Gap(t, b.Pos, out var near); if (d > Radius + Reach || d < 0) continue; var to = near - Flat(b.Pos); if (Vector3.Angle(dir, to) > 58) continue; float score = d + (t.Chair ? .25f : 0); if (score >= bs || t.Chair && Taken(t)) continue; var l = Quaternion.Inverse(t.Rot) * (near + to.normalized * .32f - t.At); l.x = Mathf.Clamp(l.x, -Mathf.Max(0, t.Half.x - .22f), Mathf.Max(0, t.Half.x - .22f)); l.z = Mathf.Clamp(l.z, -Mathf.Max(0, t.Half.y - .22f), Mathf.Max(0, t.Half.y - .22f)); var p = t.At + t.Rot * l; p.y = t.Top; if (!Fits(p) || !Open(b.Pos, p)) continue; best = t; at = p; bs = score; }
            return (best, at);
        }
        /// <summary>The nearest thing beside this place that carries a body and is not higher than the fall began.</summary>
        private static (Block, Vector3) Edge(Vector3 p, float from)
        {
            Block best = null; Vector3 at = default; float bs = .7f; foreach (var t in Things()) if (t.Stand && t.Top <= from + StepUp && Close(t, p)) { float d = Gap(t, p, out var near); if (d >= bs) continue; var l = Quaternion.Inverse(t.Rot) * (near - t.At); l.x = Mathf.Clamp(l.x, -Mathf.Max(0, t.Half.x - .1f), Mathf.Max(0, t.Half.x - .1f)); l.z = Mathf.Clamp(l.z, -Mathf.Max(0, t.Half.y - .1f), Mathf.Max(0, t.Half.y - .1f)); var q = t.At + t.Rot * l; q.y = t.Top; if (!Fits(q) || !Open(p, q)) continue; best = t; at = q; bs = d; } return (best, at);
        }
        private static bool Taken(Block chair) { foreach (var p in Person.All) if (p.Go != null && p.Pose == Pose.Sit && (Flat(p.T.position) - chair.At).sqrMagnitude < .12f) return true; return false; }

        private static void Part(Mover b, MoveWish w, float dt)
        {
            b.Dip = Mathf.MoveTowards(b.Dip, 0, dt * .55f); if (b.Climbing)
            {
                b.Climb += dt / b.ClimbLength; float k = Mathf.Clamp01(b.Climb), up = Mathf.SmoothStep(0, 1, Mathf.Clamp01(k * 1.35f)), on = Mathf.SmoothStep(0, 1, Mathf.Clamp01((k - .3f) / .7f)); b.Pos = new Vector3(Mathf.Lerp(b.From.x, b.To.x, on), Mathf.Lerp(b.From.y, b.To.y, up) + Mathf.Sin(k * Mathf.PI) * .07f, Mathf.Lerp(b.From.z, b.To.z, on)); if (k < 1) return;
                b.Climb = -1; b.Pos = b.To; b.Grounded = true; b.On = b.Goal; b.Dip = .1f; b.Vel = Vector3.zero; Landed?.Invoke(b, b.On, .3f); return;
            }
            bool low = w.Crouch && b.Grounded; b.Low = Mathf.MoveTowards(b.Low, low ? 1 : 0, dt * 6); bool wants = w.Go.sqrMagnitude > .01f, fast = w.Sprint && wants && w.Go.y > -.1f && b.Low < .3f;
            // breath: eight seconds of sprinting, back after about six
            if (fast && !b.Tired) { b.Breath = Mathf.Max(0, b.Breath - dt / 8); b.Rest = 0; if (b.Breath <= 0) b.Tired = true; } else if ((b.Rest += dt) > .6f) { b.Breath = Mathf.Min(1, b.Breath + dt / 6); if (b.Breath > .35f) b.Tired = false; }
            float top = b.Low > .5f ? Low : w.Slow ? Slow : fast ? b.Tired ? 3.9f : Run : Walk; b.Sprinting = Mathf.MoveTowards(b.Sprinting, fast && !b.Tired && b.Speed > Walk ? 1 : 0, dt * 4);
            var want = Quaternion.Euler(0, w.Yaw, 0) * new Vector3(w.Go.x, 0, w.Go.y) * top; var flat = new Vector3(b.Vel.x, 0, b.Vel.z); flat = Vector3.MoveTowards(flat, want, (b.Grounded ? wants ? 17 : 22 : 5) * dt); var before = b.Pos; float vy = b.Grounded ? 0 : b.Vel.y - Gravity * dt; var p = b.Pos + flat * dt;
            for (int round = 0; round < 3; round++) foreach (var t in Blocks) if (InWay(t, b.Pos.y)) p = Push(t, p); foreach (var t in Extra) if (InWay(t, b.Pos.y)) p = Push(t, p);
            if (!Fits(p)) { p = Fits(before, .1f) ? before : b.Safe; flat = Vector3.zero; if (p == b.Safe && p != before) { b.Pos = b.Safe; b.On = null; b.Grounded = true; b.Vel = Vector3.zero; return; } }
            // the real way made decides the speed, so that nobody keeps pushing against a wall
            b.Snap = Vector3.MoveTowards(b.Snap, Vector3.zero, dt * 2); var jolt = p - before - flat * dt; jolt.y = 0; if (jolt.magnitude > .08f) b.Snap -= jolt; var made = (p - before) / dt; made.y = 0; if (made.sqrMagnitude < flat.sqrMagnitude) flat = made; var under = Under(p, b.Pos.y); float floor = under?.Top ?? 0;
            if (b.Grounded) { if (floor < b.Pos.y - StepUp) { b.Grounded = false; b.On = null; b.Fall = b.Pos.y; vy = 0; } else { p.y = floor; b.On = under; } }
            if (!b.Grounded) { p.y = b.Pos.y + vy * dt; b.Fall = Mathf.Max(b.Fall, p.y); if (vy <= 0 && p.y <= floor) { p.y = floor; float h = b.Fall - floor; vy = 0; b.Grounded = true; b.On = under; b.Dip = Mathf.Clamp(h * .16f, .03f, .2f); flat *= .75f; b.Pos = p; Landed?.Invoke(b, under, h); } else if (vy < 0) { /* sinking past an edge: beside it, not into it */ var was = p; foreach (var t in Blocks) if (InWay(t, p.y)) p = Push(t, p); foreach (var t in Extra) if (InWay(t, p.y)) p = Push(t, p); if (Fits(p)) b.Snap -= p - was; else { /* a gap too narrow for a body: back up on what it came from */ var (edge, up) = Edge(was, b.Fall); if (edge == null) { up = b.Safe; b.On = null; } else b.On = edge; b.Snap -= up - was; b.Snap.y = 0; b.Pos = up; b.Vel = Vector3.zero; b.Grounded = true; return; } } }
            b.Pos = p; b.Vel = new Vector3(flat.x, vy, flat.z); if (!b.Grounded) return; if (b.On == null) b.Safe = p; b.Walked += flat.magnitude * dt; if (b.Walked > (fast ? 1.15f : b.Low > .5f ? .7f : .8f)) { b.Walked = 0; Stepped?.Invoke(b, b.On); }
        }
    }
}
