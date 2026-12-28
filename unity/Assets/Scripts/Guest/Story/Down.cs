using System;
using System.Collections.Generic;
using Casino.Mob;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>Floors and the mob: what the player owns, the eyes of each floor, and a guard who brings somebody down.</summary>
    public static partial class GuestMob
    {
        internal static void Owns(decimal own, decimal best) { if (_mob == null || !_mob.FloorsOn) return; if (best > _mob.Floors.Highest) Mob.Floors.Take(best); if (own != _owned) { _owned = own; Mob.OwnMoney(Me, own); } }
        private static decimal _owned = -1; private static float _ownT;
        internal static Reply CanRide(int floor) { if (My.Talk != null) return Reply.No("Somebody is talking to you"); return _mob.CanRide(Me, floor); }
        /// <summary>The library hears of a ride. After a load, or when it would not have allowed it, the place where the player stands counts.</summary>
        internal static void Arrived(int floor)
        {
            if (!On || !_mob.FloorsOn) return; int was = _mob.Floors.FloorOf(Me).Number; if (was == floor) return; if (floor == 1 && _down != null) { Say(Do(m => m.BroughtDown(Me))); Session.Save(); } else if (!Floors.Riding || !Do(m => m.Ride(Me, floor)).Ok) Mob.StandsOn(Me, floor); Orders(); _openT = 0;
        }
        /// <summary>The people of this floor are in their places: new eyes, and whoever of the story belongs here.</summary>
        internal static void OnFloor() { if (!On) return; EndDown(); Watchers(); _wantKey = ""; _castT = 0; _goalT = 0; }

        /// <summary>Cameras under the ceiling of an upper floor, one for about eight metres, twice each because every second dome of the hall is dark.</summary>
        private static float[] Domes_()
        {
            if (Floors.Now == 1) return Domes; var l = new List<float>(); foreach (var z in Floors.Zones) { var a = z.Area; int nx = Mathf.Max(1, Mathf.RoundToInt(a.width / 9)), nz = Mathf.Max(1, Mathf.RoundToInt(a.height / 9)); for (int i = 0; i < nx; i++) for (int k = 0; k < nz; k++) for (int twice = 0; twice < 2; twice++) l.AddRange(new[] { a.xMin + a.width * (i + .5f) / nx, z.ceiling - .1f, a.yMin + a.height * (k + .5f) / nz }); } return l.ToArray();
        }
        private static Vector3 Here(float x, float z, int floor) => new Vector3(x - (floor - 1) * World.Apart, 0, z);

        // ---- the player left the house from upstairs (or was carried off): the hall is made ready behind the page

        private static void Away() { if (Floors.Now > 1 && Where != MobPlace.Floor && !Floors.Riding) { EndDown(); Floors.Slip(); } }

        // ---- brought down

        private sealed class Escort { public Crowd.Member G; public float T, Again; public int At; public List<Vector3> Way; public int Step; public Vector3? Pos; public Vector3 Last(Vector3 me) => Pos ?? me; }
        private static Escort _down; public static bool BroughtAlong => _down != null && _down.At >= 2; internal static string DownNow => _down == null ? "" : _down.At == 0 ? "comes" : _down.At == 1 ? "speaks" : _down.At == 2 ? "walks" : "rides";
        private static readonly string[] Along = { "\"The lift is this way. After you.\"", "\"Somebody downstairs misses you.\"", "\"A short walk. We will not talk about the weather.\"", "\"You look like fresh air would do you good. It is downstairs.\"" };
        private static void EndDown() { var d = _down; _down = null; if (d?.G != null && d.G.P.Go != null) { d.G.P.Arms = Arms.Front; Lbc.Guards.SetFree(d.G); } }
        private static void Bring() { if (_down == null && Floors.Now > 1 && !Floors.Riding && _mob.MustGoDown(Me)) _down = new Escort(); }
        private static Vector3 LiftFront => Floors.Now == 1 ? new Vector3(22.8f, 0, 13) : Floors.LiftAt(-1.3f);
        /// <summary>Every picture while a guard is about it. He comes, says why, walks to the lift with the player and sends him down. Without a guard, or when he finds no way, the player is sent all the same.</summary>
        private static void Down(Ui ui, float dt)
        {
            if (_down == null) { if ((_ownT -= dt) <= 0) { _ownT = 1; HouseRules.Changed(); Bring(); } return; } var d = _down; if (d.At >= 3) { if (Floors.Now == 1 && !Floors.Riding) EndDown(); return; } if (Floors.Riding || Floors.Now == 1 || Hunted || My.Talk != null || Where != MobPlace.Floor) { EndDown(); return; }
            if (PauseMenu.IsOpen) return; d.T += dt; d.Again -= dt; var me = _mode.Place; bool round = _mode.At != null && (_mode.At.Busy || !_mode.At.CanLeave); var p = d.G?.P.Go != null ? d.G.P : null;
            if (d.At == 0)
            {
                if (d.G == null) { d.G = Lbc.Guards.Free(me); if (d.G != null) { Crowd.Keep(d.G); d.G.P.Speed = 1.7f; p = d.G.P; } } float far = p == null ? 99 : Vector3.Distance(p.T.position, me); if (far > 2.1f && d.T < 35 || round) { if (p != null && d.Again <= 0 && !p.Moving) { d.Again = 1; Lbc.Guards.Walk(d.G, Crowd.Beside(me, _mode.At != null ? _mode.At.Root.eulerAngles.y + 120 : _mode.Yaw, 1.3f, d.G) ?? me); } return; }
                if (Encounters.Holds) return; if (_mode.At != null) _mode.StandUp(); if (_mode.PanelOpen || _card != Card.None) { _card = Card.None; _page = Leaf.None; } if (p != null) { if (p.Walking) p.Stop(); d.G.Then = null; Lbc.Guards.Look(p, me); p.Arms = Arms.Hip; p.Gesture(8); Encounters.Shout(p, Along[UnityEngine.Random.Range(0, Along.Length)], 1, 3.2f, true); if (far < 5) _mode.LookAt(p.HeadAt); } d.At = 1; d.T = 0; Sound.Play("button_back", null, .5f); return;
            }
            if (d.At == 1) { _mode.Set(d.Way == null ? (d.Way = new List<Vector3> { me })[0] : d.Way[0], _mode.Yaw); if (d.T < 3.2f) return; d.Way = World.Path(me, LiftFront) ?? new List<Vector3> { LiftFront }; d.Way.Add(Floors.LiftAt(1.5f)); d.At = 2; d.T = 0; if (p != null) p.Arms = Arms.Front; return; }
            // the walk: the player's feet follow the way, the eyes are free but drift to where it goes; the guard walks one step behind at the side
            if (d.Step < d.Way.Count && d.T < 60) { var to = d.Way[d.Step]; var a = to - d.Last(me); a.y = 0; float go = 1.45f * dt; Vector3 next; if (a.magnitude <= go) { next = to; d.Step++; } else next = d.Last(me) + a.normalized * go; d.Pos = next; float yaw = _mode.Yaw; if (a.sqrMagnitude > .01f) yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(a.x, a.z) * Mathf.Rad2Deg, 100 * dt); _mode.Set(next, yaw); if (p != null && d.Again <= 0 && a.sqrMagnitude > .04f) { d.Again = .35f; var dir = a.normalized; var side = next + new Vector3(dir.z, 0, -dir.x) * .75f + dir * .9f; p.Speed = 1.6f; if (d.Step < d.Way.Count - 1) Crowd.Nudge(d.G, World.Free(side) ? side : next - dir * .9f); } ui.Center("A guard takes you to the lift", ui.W / 2, 110, 26, Pal.Gold); return; }
            d.At = 3; _mode.Set(Floors.LiftAt(1.5f), Floors.LiftYaw); if (p != null) { p.Stop(); Lbc.Guards.Look(p, _mode.Place); Encounters.Shout(p, "\"Mind the step.\"", 1, 3, true); } Floors.Go(1);
        }
    }
}
