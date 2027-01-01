using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    /// <summary>The door between the crowd and the encounters: who is there, holding somebody, sending somebody to a place, letting go.</summary>
    public static partial class Crowd
    {
        /// <summary>Time of the crowd: 0 all, 1 the people themselves, 2 of that keeping apart (Steer), 3 finding ways.</summary>
        private static readonly System.Diagnostics.Stopwatch[] Clocks = { new System.Diagnostics.Stopwatch(), new System.Diagnostics.Stopwatch(), new System.Diagnostics.Stopwatch(), new System.Diagnostics.Stopwatch() };
        private static readonly double[] _then = new double[4]; private static double _worst; private static string _worstWas = ""; private static int _steps, _over;
        public static void Tick(float dt, Vector3 player)
        {
            for (int i = 0; i < 4; i++) _then[i] = Clocks[i].Elapsed.TotalMilliseconds; Clocks[0].Start(); Step(dt, player); Clocks[0].Stop(); _steps++;
            double ms = Clocks[0].Elapsed.TotalMilliseconds - _then[0]; if (ms > 3) _over++; if (ms > _worst) { _worst = ms; _worstWas = $"people {Clocks[1].Elapsed.TotalMilliseconds - _then[1]:0.0}, ways {Clocks[3].Elapsed.TotalMilliseconds - _then[3]:0.0}, at picture {_steps}"; }
        }
        internal static string Cost() { double T(int i) => Clocks[i].Elapsed.TotalMilliseconds / Mathf.Max(1, _steps); string s = $"SOAK COST crowd {T(0):0.000} ms a frame: people {T(1):0.000} (of that keeping apart {T(2):0.000}), finding ways {T(3):0.000}, rest {T(0) - T(1) - T(3):0.000}; worst {_worst:0.0} ms ({_worstWas}), {_over} of {_steps} above 3 ms"; foreach (var c in Clocks) c.Reset(); _worst = 0; _steps = _over = 0; return s; }
        /// <summary>Nobody moves for a moment.</summary>
        internal static bool Freeze;
        /// <summary>Somebody had to get up because the player took the chair.</summary>
        internal static Action<Member> Kicked;
        internal static List<Member> Everybody => _all;
        internal static string JobOf(Member g) => ((Job)g.JobNo).ToString().ToLowerInvariant();
        internal static void Keep(Member g) { g.Held = true; if (g.P.Walking && g.Seat?.H > .1f && !g.There) Leave(g); if (g.P.Walking) { g.P.Stop(); g.Then = null; g.Asked = false; } }
        internal static void Release(Member g, bool away) { if (!g.Held) return; g.Held = false; bool sits = g.There && g.Seat != null; g.Wait = sits ? Rnd(15, 40) : .2f; if (g.JobNo == (int)Job.Guest) { if (away && !sits) g.Wait = 0; } else if (!g.There) g.Wait = .5f; }
        /// <summary>Sends a held person somewhere. False when there is no way.</summary>
        internal static bool Send(Member g, Vector3 to, Action then) { if (g.P.Moving && g.P.Pose != Pose.Walk) return false; if (g.Seat != null && g.P.Pose != Pose.Sit) { Leave(g); } else if (g.P.Pose == Pose.Sit) { (g.Seat?.At as Games.Slot)?.GuestGone(); if (g.Seat != null && g.Seat.By == g) g.Seat.By = null; g.Seat = null; g.There = false; } g.Then = null; return Go(g, to, then); }
        /// <summary>The next step of somebody close by, straight and without way finding.</summary>
        internal static void Nudge(Member g, Vector3 to) { to.y = 0; if (!World.Free(to) || g.P.Pose == Pose.Sit || g.P.Moving && !g.P.Walking) return; if (g.Seat != null) Leave(g); g.Goal = to; g.Stuck = 0; g.P.Walk(new List<Vector3> { to }); }
        internal static bool Sits(Member g) => g.P.Pose == Pose.Sit;
        /// <summary>A free spot to talk to the player: in front if possible.</summary>
        internal static Vector3? Beside(Vector3 player, float yaw, float reach, Member me) { Vector3? best = null; float most = -9; for (int i = 0; i < 16; i++) { var d = Quaternion.Euler(0, yaw + i * 22.5f, 0) * Vector3.forward; var q = player + d * reach; if (!World.Free(q) || Crowded(q, me.P, .5f)) continue; float s = Vector3.Dot(d, Quaternion.Euler(0, yaw, 0) * Vector3.forward) - (q - me.P.T.position).magnitude * .06f; if (s > most) { most = s; best = q; } } return best; }
        /// <summary>A named person comes in: out of the player's sight, but not far.</summary>
        internal static Member Bring(string model, int seed, string name, Color? top, Color? legs, Color? hair, Vector3 player)
        {
            var at = Floor(Floors.Door); float best = 1e9f; for (int i = 0; i < 30; i++) { var q = Free(player, 13); float d = (q - player).magnitude; if (d < 4.5f || Seen(q, 6)) d += 60; if (d < best) { best = d; at = q; } }
            var g = New(model, at, Rnd(0, 360), Job.Guest); g.P.Remove(); g.P = Person.Make(model, _root, at, Rnd(0, 360), seed, top, legs); g.P.Guide = Steer; g.P.Name = name; g.Seed = seed; if (hair.HasValue) { Kit.Tint(g.P.Go, "tint_hair", hair.Value); g.P.HairTo(hair.Value); } g.Extra = true; g.Held = true; return g;
        }
        /// <summary>Walks out of the house for good.</summary>
        internal static void Dismiss(Member g) { g.Held = false; if (g.P.Pose != Pose.Sit) Leave(g); g.Wait = 1; if (!Home(g)) g.Wait = 1; }
        internal static bool InQueue(Vector3 p) { bool line = false, near = false; foreach (var s in _spots) if (s.Kind == "queue" && s.By != null && s.By.There) { line = true; if (Flat(s.Pos - p) < 1.4f) near = true; } return line && near; }
        internal static Member First(string kind) { Member best = null; float d = 1e9f; foreach (var s in _spots) if (s.Kind == kind && s.By != null && s.By.There) { float q = (s.Pos - World.Points.cage.Clerk).sqrMagnitude; if (q < d) { d = q; best = s.By; } } return best; }
    }
}
