using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lbc
{
    /// <summary>-robot "floors:all" or -peek "x=floors:all": rides up, plays a round at every table upstairs, rides down. "ride" only rides, twice.</summary>
    public static class FloorTest
    {
        private static bool _robot; // the next test finds the mouse as it was
        public static int Bad; private static void Check(bool ok, string what) { if (!ok) Bad++; Debug.Log((ok ? "PEEK floors ok: " : "PEEK floors WRONG: ") + what + (ok ? "" : " FAILED")); }
        /// <summary>"floors:limits": clicks with the highest chip until the betting place is full, on every floor.</summary>
        private static IEnumerator Limits(GuestMode g)
        {
            Session.Wallet.ApplyRound(0, 1300000); _robot = Ui.Robot; Ui.Robot = true; for (int floor = 1; floor <= HouseRules.Built; floor++)
            {
                if (floor != Floors.Now) { Floors.Jump(floor); yield return null; } foreach (string kind in new[] { "blackjack", "roulette", "baccarat", "craps", "ultimate", "threecard", "sicbo", "paigow", "war", "faro" })
                {
                    var s = GameRoot.Stations.FirstOrDefault(x => x.Plot.kind == kind && World.FloorOf(x.Root.position.x) == floor - 1); if (s == null) { Debug.Log("PEEK floors: no " + kind + " on floor " + floor); continue; } g.SitAt(s); for (int i = 0; i < 40; i++) yield return null; if (s is Games.Craps dice) { var (lies, why) = dice.TestLimit(); Check(lies == Floors.BetLimit(s) && why != null, $"{s.Plot.id}: lies {lies}, limit {Floors.BetLimit(s)}, message {why}"); yield return null; g.StandUp(); yield return null; continue; } var b = (Bets)s.GetType().GetField("_bets", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(s); decimal most = Floors.BetLimit(s); Chips.Selected = 500; GameRoot.Ui.ClearToasts(); int clicks = 0; Spot at = null; bool told = false;
                    for (int n = 0; n < 9 + (int)(most / 500) && !told; n++) { var seen = GameRoot.Ui.Seen.Where(x => x.label.StartsWith("spot ") && b[x.label.Substring(5)].Max == most).ToList(); if (seen.Count == 0) { yield return null; continue; } var to = seen.FirstOrDefault(x => at != null && x.label == "spot " + at.Id); if (to.label == null) to = seen[seen.Count / 2]; at = b[to.label.Substring(5)]; Ui.RobotMouse = to.at; yield return null; at = b.Hover ?? at; Ui.RobotClick = true; yield return null; Ui.RobotClick = false; clicks++; yield return null; told = GameRoot.Ui.Noted; }
                    Check(told && at != null && at.Amount == most, $"{s.Plot.id}: {clicks} clicks of $500 on {at?.Id}, lies {at?.Amount}, limit {most}, message {told}: {GameRoot.Ui.Notes}"); b.Clear(); yield return null; g.StandUp(); for (int i = 0; i < 5; i++) yield return null;
                }
            }
            Ui.Robot = _robot;
        }
        private static string Memory() { var m = new ulong[10]; m[0] = 80; Info(GetCurrentProcess(), m, 80); return $"working set {m[2] / 1048576} MB, private {m[9] / 1048576} MB, " + Engine(); }
        [System.Runtime.InteropServices.DllImport("kernel32")] private static extern System.IntPtr GetCurrentProcess(); [System.Runtime.InteropServices.DllImport("kernel32", EntryPoint = "K32GetProcessMemoryInfo")] private static extern bool Info(System.IntPtr p, [System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out] ulong[] m, int size);
        private static string Engine() => $"engine {UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / 1048576} MB, graphics {UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576} MB, program {System.GC.GetTotalMemory(false) / 1048576} MB";
        private static IEnumerator Press(KeyCode k) { Ui.RobotKey = k; yield return null; Ui.RobotKey = KeyCode.None; yield return null; yield return null; }
        /// <summary>"floors:panel": everything about the lift with the keys and the mouse of a player, the line for money, and the loan.</summary>
        private static IEnumerator Panel(GuestMode g)
        {
            _robot = Ui.Robot; Ui.Robot = true; Encounters.SetLevel(0); Session.Wallet.ApplyRound(0, 1300000); /* every floor is open */ yield return null; yield return null; decimal had = Session.Balance; yield return Press(KeyCode.BackQuote); Check(DevLine.Open, "the line opens"); DevLine.RobotText = "money 20000"; yield return null; yield return null; yield return Press(KeyCode.Return); Check(!DevLine.Open && Session.Balance == had + 20000, "/money 20000: " + Session.Money(had) + " -> " + Session.Money(Session.Balance));
            Check(!DevLine.Run("/money lots", out _) && !DevLine.Run("/monkey 5", out _) && !DevLine.Run("/money", out _) && DevLine.Run("/money $1,000", out _) && DevLine.Run("/add -1000", out _) && Session.Balance == had + 20000, "wrong orders do nothing"); Check(HouseRules.Built == 6 && Loan.Amount == 50000, "the loan with floor 6 open: " + Session.Money(Loan.Amount));
            if (Floors.Now != 1) { Floors.Jump(1); yield return null; } /* the test before may end upstairs */ var cabin = new Vector3(25.5f, 0, 13); g.PlaceAt(cabin, 90); for (int i = 0; i < 40; i++) yield return null; Check(Floors.Cabin(g.Feet), "stands in the lift"); Check(!Floors.Choosing, "no list yet");
            yield return Press(KeyCode.E); Check(Floors.Choosing, "E opens the list"); yield return Press(KeyCode.Escape); Check(!Floors.Choosing && !PauseMenu.IsOpen, "Escape shuts only the list"); yield return Press(KeyCode.E); yield return Press(KeyCode.Alpha1); Check(Floors.Choosing && !Floors.Riding, "the floor one stands on does nothing");
            foreach (var (how, to) in new[] { ("number", 2), ("E", 3), ("mouse", 1), ("E", 2), ("mouse", 3), ("E", 4), ("E", 5), ("E", 6), ("mouse", 5), ("mouse", 6), ("mouse", 4), ("number", 1) }) /* E takes the nearest floor, the higher one first */
            {
                int from = Floors.Now; float rest = Time.time; while (Time.time - rest < 1) yield return null; if (!Floors.Choosing) yield return Press(KeyCode.E); Check(Floors.Choosing, "the list is open on floor " + from);
                if (how == "number") yield return Press(KeyCode.Alpha0 + to); else if (how == "E") yield return Press(KeyCode.E); else { yield return null; var b = GameRoot.Ui.Seen.FirstOrDefault(x => x.label.StartsWith(to + "   ")); Check(b.label != null, "a button for floor " + to); Ui.RobotMouse = b.at; yield return null; Ui.RobotClick = true; yield return null; Ui.RobotClick = false; yield return null; }
                Check(Floors.Riding && !Floors.Choosing, "rides by " + how); float t0 = Time.time; while (Floors.Riding && Time.time - t0 < 90) yield return null; Check(Floors.Now == to && !Floors.Riding, $"arrived on floor {Floors.Now} by {how}, {Time.time - t0:0.0} s, loading {Floors.LoadTime:0.0} s");
            }
            Ui.Robot = _robot;
        }
        public static IEnumerator Run(string what)
        {
            if (what == "mob") { yield return GuestMob.Pace(); yield break; } Bad = 0; if (!(GameRoot.Mode is GuestMode)) GameRoot.Go("GuestMode"); var g = (GuestMode)GameRoot.Mode; g.StandUp(); yield return null; if (what == "limits") { yield return Limits(g); yield break; } if (what == "rides") { yield return Rides(g); yield break; } if (what == "watched") { yield return Seen(g); yield break; } if (what == "panel") { yield return Panel(g); yield break; } int sync = QualitySettings.vSyncCount; QualitySettings.vSyncCount = 0;
            Check(Session.Balance >= 10000 || !Floors.Rules.Open(2), "floor 2 is shut for somebody with " + Session.Money(Session.Balance)); Session.Wallet.ApplyRound(0, 20000); Check(Floors.Rules.Open(2), "floor 2 is open with " + Session.Money(Session.Balance)); Debug.Log("PEEK floors memory before: " + Memory());
            int zones = World.Zones.Count(z => z.Area.x > -75), tables = GameRoot.Stations.Count(s => World.FloorOf(s.Plot.Pos.x) == 0); /* of the hall: floor 2 may be there already */ if (what != "ride") Session.Wallet.ApplyRound(0, 1300000); for (int fl = 2; fl <= (what == "ride" ? 2 : HouseRules.Built); fl++) { yield return Ride(g, fl);
            Check(Floors.Now == fl && Floors.Cabin(g.Feet), "arrived upstairs at " + g.Feet); Debug.Log("PEEK floors memory upstairs: " + Memory()); var up = GameRoot.Stations.Where(s => World.FloorOf(s.Root.position.x) == fl - 1).ToList(); Check(up.Count > 5 && up.Count == World.Plots.Count(p => World.FloorOf(p.Pos.x) == fl - 1), up.Count + " games on floor " + fl);
            foreach (var s in up.Concat(GameRoot.Stations.Where(x => World.FloorOf(x.Root.position.x) == 0))) { var f = s.GetType().GetField("_bets", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); if (!(f?.GetValue(s) is Bets b)) continue; var most = Floors.BetLimit(s); var wrong = b.Spots.Where(x => x.Max != most && !x.Hidden).ToList(); Check(wrong.Count == 0, s.Plot.id + ": highest bet " + most + " at " + b.Spots.Count + " places"); }
            var spawn = Floors.Door; foreach (var s in up) { g.StandBefore(s); var way = World.Path(spawn, g.Feet); Check(way != null, "a way from the lift to " + s.Plot.id); }
            foreach (var s in World.Seats.Where(s => World.FloorOf(s.Pos.x) == fl - 1)) { bool any = false; for (int a = 0; a < 16 && !any; a++) { var p = s.Pos + Quaternion.Euler(0, a * 22.5f, 0) * Vector3.forward * .75f; any = World.Free(p) && World.Path(spawn, p) != null; } if (!any) Check(false, "nobody gets to the seat " + s.id); }
            if (what != "ride")
            {
                Station.Fast = true; Encounters.SetLevel(0); foreach (var s in up)
                {
                    decimal had = Session.Balance; int rounds = s.Rounds; g.SitAt(s); yield return null; int n = 0; for (; n < 6000 && (s.Rounds == rounds || !s.CanLeave); n++) { if (!s.Busy) s.AutoPlay(); yield return null; }
                    Check(s.Rounds > rounds && s.CanLeave, s.Plot.id + ": round played, " + Session.Money(had) + " -> " + Session.Money(Session.Balance)); g.StandUp(); yield return null;
                }
                Station.Fast = false;
            } }
            for (int i = 0; i < 90; i++) yield return null; yield return Ride(g, 1); Check(Floors.Now == 1 && Floors.Cabin(g.Feet) && g.Feet.x > 0, "back in the hall at " + g.Feet); if (what == "ride") { yield return Ride(g, 2); yield return Ride(g, 1); }
            GameRoot.Go("MenuMode"); Check(World.Zones.Length == zones && GameRoot.Stations.Count == tables && World.Plots.All(p => World.FloorOf(p.Pos.x) == 0), "after guest mode the house is as before"); yield return null; yield return null; Debug.Log("PEEK floors memory after: " + Memory()); GameRoot.Go("GuestMode"); QualitySettings.vSyncCount = sync;
        }
        private static string Things() { string N<T>() where T : Object { var l = Resources.FindObjectsOfTypeAll<T>(); return typeof(T).Name + " " + l.Length + " " + l.Sum(x => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(x)) / 1048576 + " MB"; } return string.Join(", ", N<Mesh>(), N<Texture2D>(), N<RenderTexture>(), N<Cubemap>(), N<Material>(), N<AudioClip>(), N<GameObject>()); }
        /// <summary>"floors:rides": every way between the floors, twice, with times and memory.</summary>
        private static IEnumerator Rides(GuestMode g)
        {
            int sync = QualitySettings.vSyncCount; QualitySettings.vSyncCount = 0; Session.Wallet.ApplyRound(0, 200000); Encounters.SetLevel(0); if (Floors.Now != 1) { Floors.Jump(1); yield return null; } Debug.Log("PEEK floors memory on 1: " + Memory());
            foreach (int to in new[] { 2, 4, 3, 5, 6, 1, 5, 2, 6, 3, 4, 6, 5, 3, 1, 6, 2, 5, 4, 1, 6, 1 }) { yield return Ride(g, to); var on = World.Zones.Select(z => World.FloorOf(z.Area.center.x) + 1).Distinct().OrderBy(x => x).ToList(); Check(Floors.Now == to && Floors.Cabin(g.Feet) && World.FloorOf(g.Feet.x) == to - 1 && on.Count <= 2, "stands on floor " + to + ", floors in memory " + string.Join(" ", on)); for (int i = 0; i < 60; i++) yield return null; Debug.Log("PEEK floors memory on " + to + ": " + Memory() + "; " + Things()); }
            QualitySettings.vSyncCount = sync;
        }
        /// <summary>The floor is earned, but the house watches: the lift says so. What the doorman advises, other clothes, must open it.</summary>
        private static IEnumerator Seen(GuestMode g)
        {
            Floors.Demo("lift-watched"); yield return null; yield return new WaitForSeconds(1); Check(Floors.Watched() && Floors.Rules.Why(2) == "", $"bar {GuestMob.StageWord}, the first ride is free: {Floors.Rules.Why(2)}"); yield return Ride(g, 2); yield return Ride(g, 1); Floors.Demo("lift-watched"); GuestMob.Mob.StandsOn(GuestMob.Me, 2); GuestMob.Mob.StandsOn(GuestMob.Me, 1); yield return new WaitForSeconds(1); int me = GuestMob.Me; string why = Floors.Rules.Why(2), word = GuestMob.StageWord;
            Check(Floors.Watched() && Floors.Rules.Open(2) && why == "Open, but not while your bar says " + word, $"bar {word}, the lift says: {why}"); g.Set(new Vector3(23.6f, 0, 13), 90); yield return null; yield return null; Check(g.Feet.x < 22.8f, "the rope holds me at " + g.Feet);
            GuestMob.Do(m => m.Go(me, Casino.Mob.Place.CarPark)); GuestMob.Do(m => m.Go(me, Casino.Mob.Place.Car)); foreach (var part in new[] { Casino.Mob.Part.Clothes, Casino.Mob.Part.Hair, Casino.Mob.Part.Glasses }) { var it = Casino.Mob.Disguises.All.First(d => d.Part == part && d.Price > 0); GuestMob.Do(m => m.Buy(me, it.Id)); var worn = GuestMob.My.Person.Look.Items.Select(x => x.Id).Where(x => Casino.Mob.Disguises.All.First(d => d.Id == x).Part != part).Append(it.Id).ToList(); var r = GuestMob.Do(m => m.Dress(me, worn)); Check(r.Ok, "put on " + it.Id + " " + r.Message); }
            GuestMob.Do(m => m.Go(me, Casino.Mob.Place.CarPark)); GuestMob.Do(m => m.Go(me, Casino.Mob.Place.Floor)); yield return new WaitForSecondsRealtime(.6f); /* the lift asks again after a quarter of a real second */
            Check(!Floors.Watched() && Floors.Rules.Why(2) == "", $"other clothes: bar {GuestMob.StageWord}, the lift says: {Floors.Rules.Why(2)}"); yield return Ride(g, 2); Check(Floors.Now == 2, "upstairs"); yield return Ride(g, 1);
        }
        internal static IEnumerator Ride(GuestMode g, int to)
        {
            // walks in on its own feet: the way must be free, the doors must open in time
            float yaw = Floors.Now == 1 ? 90 : 180; var far = Floors.Now == 1 ? new Vector3(21.2f, 0, 12.6f) : new Vector3(Floors.X, 0, -18); var goal = Floors.Now == 1 ? new Vector3(25.5f, 0, 13) : new Vector3(Floors.X, 0, -22.4f); g.PlaceAt(far, yaw); for (int i = 0; i < 30; i++) yield return null; var feet = new Mover { Player = 95 }; Move.Place(feet, far, yaw); /* legs of its own: the game brakes the player's in every picture, as no key is down */
            var front = Floors.Now == 1 ? new Vector3(23, 0, 13) : new Vector3(Floors.X, 0, -20); foreach (var aim in new[] { front, goal }) { float t = 0; while ((g.Feet - aim).sqrMagnitude > .02f && t < 12) { float dt = Mathf.Min(Time.deltaTime, .05f); t += dt; var d = aim - g.Feet; d.y = 0; feet.Pos = g.Feet; Move.Step(feet, new MoveWish { Yaw = Quaternion.LookRotation(d).eulerAngles.y, Go = new Vector2(0, 1) }, dt); g.Set(feet.Pos, yaw); yield return null; } }
            Check((g.Feet - goal).sqrMagnitude < .1f, "walked into the lift, stands at " + g.Feet + ((g.Feet - goal).sqrMagnitude < .1f ? "" : $", body {g.Me.Pos}, zone {World.ZoneAt(g.Me.Pos)?.id}, fits {Move.Fits(g.Me.Pos)}, table {g.At}, held {Encounters.Holds}, lift open {Floors.Rules.Why(Floors.Now == 1 ? 2 : Floors.Now)}, near {string.Join(" ", Crowd.Everybody.Where(q => q.P.Go != null && (q.P.T.position - g.Feet).sqrMagnitude < 2).Select(q => q.P.Go.name + (q.P.T.position - g.Feet).ToString("0.0")))}")); var all = new List<float>(); float slow = 0; int steps = 0; string which = ""; Floors.Go(to); float began = Time.realtimeSinceStartup, last = began; while (Floors.Riding && Time.realtimeSinceStartup - began < 60) { yield return null; float now = Time.realtimeSinceStartup, ms = (now - last) * 1000; last = now; all.Add(ms); if (ms > slow) { slow = ms; which = Floors.Steps.Count > steps ? Floors.Steps[Floors.Steps.Count - 1].what : "-"; } steps = Floors.Steps.Count; }
            all.Sort(); Check(!Floors.Riding, $"ride to floor {to}: {last - began:0.0} s, loading {Floors.LoadTime:0.0} s, {all.Count} pictures, worst {slow:0.0} ms at {which}, {all.Count(x => x > 33.4f)} above 33.4, {all.Count(x => x > 16.7f)} above 16.7"); Debug.Log("PEEK floors steps ms: " + string.Join(", ", Floors.Steps.GroupBy(s => s.what).Select(s => s.Key + " " + s.Max(x => x.ms).ToString("0.0") + (s.Count() > 1 ? " x" + s.Count() : ""))));
        }
    }
}
