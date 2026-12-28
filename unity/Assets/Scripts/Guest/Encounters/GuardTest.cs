using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Mob;
using UnityEngine;

namespace Lbc
{
    public static partial class Guards
    {
        internal static void TestNew() { Drop(); _outside = false; _book = Casino.Mob.Security.New(Session.Rng); _signFor = -1; }
        internal static bool TestCome(Offence why) { Come(why, null); return _visit != null; }
        internal static int TestGripes => _gripes.Count; internal static bool TestOutside => _outside; internal static Person TestGuard => _visit?.G?.P; internal static void TestPass(double m) => _book.Tick(Me, m, !Barred);
        internal static Person TestAngry => _gripes.Count > 0 ? _gripes[_gripes.Count - 1].G.P : null; internal static string TestWay => _gripes.Count > 0 ? _gripes[_gripes.Count - 1].At + "" : ""; internal static void TestReport() { foreach (var x in _gripes) if (Guard(x.G.P.T.position) != null) x.What = AfterKick.Reports; }
        internal static bool TestSaves() { string s = _book.Save(); return Casino.Mob.Security.Load(s).Save() == s; } internal static void TestStop() { Drop(); }
        /// <summary>What can be seen of the scene just now, for pictures.</summary>
        internal static string TestPhase { get { var s = _scene; if (s == null) return _gripes.Count > 0 ? TestWay : _visit != null && _visit.Talks ? "Talks" : ""; if (FrontDoor.How > .95f) return "door"; if (s.Led) return s.A.P.Pull != null && s.B.P.Pull != null && s.C.P.Velocity.magnitude > .8f ? "led" : ""; if (s.C.P.Pose == Pose.Floor) return "floor"; foreach (var g in s.G) if (g.P.Pull == Struck) return "swing"; if (s.C.P.Pull == Guarding && s.Bats.Count > 0) return "guards"; if (s.C.P.Pull == Surrender) return "hands up"; foreach (var g in s.G) if (g.P.Pull == Raised) return "threat"; return s.Bats.Count > 0 ? "bats" : ""; } }
        internal static (Vector3 a, Vector3 b) TestPair { get { if (_scene != null && Here(_scene.C)) { var o = _scene.G.OrderBy(g => Far(g.P.T.position, _scene.C.P.T.position)).First(); foreach (var g in _scene.G) if (g.P.Pull == Struck || g.P.Pull == Raised) o = g; return (o.P.T.position, _scene.C.P.T.position); } if (_gripes.Count > 0) { var x = _gripes[_gripes.Count - 1]; return (x.G.P.T.position, Here(x.Guard) ? x.Guard.P.T.position : _mode.Place); } if (_visit != null) return (_visit.G.P.T.position, _mode.Place); return default; } }
        internal static void TestNearGuard() { foreach (var x in _gripes) if (x.At == Way.Walks && Here(x.Guard) && Far(x.G.P.T.position, x.Guard.P.T.position) > 4) { x.G.P.Stop(); x.G.Then = null; x.G.Asked = false; x.Again = 0; for (int i = 0; i < 12; i++) { var q = x.Guard.P.T.position + x.Guard.P.T.rotation * Quaternion.Euler(0, i * 30, 0) * Vector3.forward * 2.6f; if (World.Free(q)) { x.G.P.T.position = q; break; } } } }
        internal static void TestGoIn() { if (_outside && !Barred) { _outside = false; _mode.Put(World.Spawn.Pos, 0); } }
        internal static bool TestOwed => _owed;
    }

    /// <summary>-robot "guards:kick-20", "guards:run", "guards:four" (four warnings), "guards:cheats-5" (every scene five times), "guards:life-300" (by themselves while somebody walks about); a second word "mob" puts the danger bar on. -shots "a=meet:guards.bats:12".</summary>
    internal static class GuardTest
    {
        public static int Bad; /// <summary>Pictures: everybody stands still in this moment.</summary>
        public static bool Hold; private static GuestMode G => (GuestMode)GameRoot.Mode; private static void Is(bool ok, string what) { if (!ok) { Bad++; Debug.LogError("SOAK GUARDS WRONG: " + what); } }
        private static void Answer(System.Random r, int which = -1) { if (Encounters.Asking && r.Next(12) == 0) Encounters.Act("reply", which < 0 ? r.Next(4) : which); else if (Encounters.Fighting && r.Next(9) == 0) Encounters.Act("fight", r.Next(3)); else if (Encounters.Pressing && r.Next(9) == 0) Encounters.Act("press"); }
        private static void Everybody(string when)
        {
            foreach (var g in Crowd.Everybody) { if (g.P.Pose == Pose.Floor && Guards.Playing == null && !Encounters.Running) Is(false, when + ": somebody sits on the floor"); if (g.P.Drive.HasValue || g.P.Pull != null) Is(false, when + ": " + g.P.Go.name + " is still led"); if (Crowd.JobOf(g) == "guard" && Kit.Find(g.P.Go, "bat") != null) Is(false, when + ": a guard kept the bat"); }
        }
        /// <summary>The search in small steps finds the same ways as the one at once, also with other searches in between.</summary>
        private static void Ways(System.Random r)
        {
            var slow = new World.Slow(); int same = 0, none = 0, most = 0; double at1 = 0, step = 0; for (int i = 0; i < 300; i++)
            {
                Vector3 a = Crowd.Spare(), b = Crowd.Spare(); var people = Enumerable.Range(0, 30).Select(_ => Crowd.Spare()).ToList(); double t = Guards.Ms; var one = World.Path(a, b, people); at1 = Math.Max(at1, Guards.Ms - t); slow.Begin(a, b, people); int n = 0; while (!slow.Done) { n++; t = Guards.Ms; slow.Step(1200); step = Math.Max(step, Guards.Ms - t); if (r.Next(3) == 0) World.Path(b, a); } most = Math.Max(most, n); if (one == null || slow.Way == null) { none++; if (one == null == (slow.Way == null)) same++; } else if (one.SequenceEqual(slow.Way)) same++;
            }
            Is(same == 300, "different ways: " + (300 - same)); Debug.Log($"SOAK GUARDS ways: {same} of 300 the same, {none} without a way; at once up to {at1:0.0} ms, in steps up to {step:0.0} ms, at most {most} steps");
        }
        private static readonly System.Random _r = new System.Random(9);
        /// <summary>Waits until nobody is held. An encounter that began by itself is played on with answers; whoever is held without one is a mistake.</summary>
        private static IEnumerator Settle(string when) { for (int i = 0; i < 3600 && Encounters.HeldCount > 0; i++) { if (i == 600) Debug.Log($"SOAK GUARDS {when}: 20 s and still held, encounter {Encounters.Running} {Encounters.Subject}: " + string.Join("; ", Crowd.Everybody.Where(g => g.Held).Select(g => $"{g.P.Go.name} {Crowd.JobOf(g)} {g.P.Pose} moving {g.P.Moving} asked {g.Asked} cast {Guards.InCast(g)} play {Encounters.InPlay(g.P)} mob {GuestMob.InCast(g)}"))); Answer(_r); yield return null; } Is(Encounters.HeldCount == 0, when + ": still held " + string.Join("; ", Crowd.Everybody.Where(g => g.Held).Select(g => $"{g.P.Go.name} {Crowd.JobOf(g)} {g.P.Pose} moving {g.P.Moving} in cast {Guards.InCast(g)} in play {Encounters.InPlay(g.P)} mob {GuestMob.InCast(g)}")) + $" running {Encounters.Running} {Encounters.Subject} holds {Encounters.Holds} now {Guards.Now} place {(GuestMob.On ? GuestMob.Where + "" : "-")}"); Everybody(when); }

        public static IEnumerator Run(string what)
        {
            Bad = 0; var part = what.Split('-'); int n = part.Length > 1 && int.TryParse(part[1], out int v) ? v : 5; bool mob = what.EndsWith("mob"); if (Session.Slot == null) Session.Choose(1); if (Session.Balance < 3000) Session.Wallet.ApplyRound(0, 3000);
            if (mob) { Session.Slot.State.Remove("mob"); Session.Slot.State["mob_told"] = "1"; GuestMob.TestOn = true; Session.Slot.Mob = "full"; GameRoot.Go("MenuMode"); yield return null; } else if (GuestMob.On) { GuestMob.TestOn = false; GameRoot.Go("MenuMode"); yield return null; } if (!(GameRoot.Mode is GuestMode)) GameRoot.Go("GuestMode"); for (int i = 0; i < 90; i++) yield return null;
            Time.captureDeltaTime = 1 / 30f; Encounters.SetLevel(2); Guards.TestNew(); Guards.Reactions = Guards.Reports = Guards.Talks = Guards.Shown = 0; Guards.Cost(); var r = new System.Random(5);
            switch (part[0]) { case "kick": yield return Kick(n, r); break; case "run": yield return RunPast(r); break; case "four": yield return Four(r); break; case "cheats": yield return Cheats(n, r, part.Length > 2 && part[2] != "mob" ? part[2] : null); break; case "ways": Ways(r); break; case "busy": yield return Busy(n, r); break; case "table": yield return Table(r); break; case "life": yield return Life(n, r); break; }
            Is(Guards.TestSaves(), "saving"); Guards.TestStop(); yield return Settle("at the end"); if (mob) Is(GuestMob.On && GuestMob.BooksEqual, "the mob's books"); Debug.Log(Guards.Cost()); Debug.Log($"SOAK GUARDS {what}: {Guards.Reactions} angry, {Guards.Reports} reports, {Guards.Talks} talks, {Guards.Shown} shown out, {Bad} failures"); Guards.Auto = false; GuestMob.TestOn = false;
        }
        /// <summary>For pictures: a cheat scene or the talk of a guard on the second floor; what runs already goes on.</summary>
        internal static void Upstairs(string what)
        {
            if (Floors.Now != 2) { Session.Wallet.ApplyRound(0, 20000); Floors.Jump(2); } if (what == "guard") { if (Guards.Now == "") { G.PlaceAt(Crowd.Spare(), 0); Guards.TestCome(Offence.Running); } return; }
            for (int i = 0; i < 40 && Guards.Playing == null; i++) { G.PlaceAt(Crowd.Spare(), _r.Next(360)); Guards.Begin(what); } if (Guards.Playing == null) Debug.LogError("FAILED picture: no scene " + what);
        }
        internal static float[] Beside()
        {
            var at = Guards.SceneAt; if (at == Vector3.zero) return null; for (int k = 0; k < 24; k++) { float a = k * 137 % 360; var c = at + Quaternion.Euler(0, a, 0) * Vector3.forward * (k < 12 ? 3.4f : 2.4f); bool free = true; for (float d = 0; d < 1 && free; d += .1f) { var p = Vector3.Lerp(c, at, d); free = World.ZoneAt(p) != null && (d > .8f || World.Free(p)); } if (free) return new[] { c.x, 1.7f, c.z, a + 180, 8, 60 }; } return null;
        }
        private static IEnumerator Kick(int n, System.Random r)
        {
            int kicked = 0, scenes = 0, silent = 0; var words = new HashSet<string>(); foreach (var s in GameRoot.Stations.Where(x => x.Plot.kind == "slot").OrderBy(x => r.Next()).Concat(GameRoot.Stations.Where(x => x.Plot.kind == "slot")).ToList())
            {
                if (kicked >= n) break; if (Guards.Barred) Guards.TestNew(); var by = Crowd.Everybody.FirstOrDefault(g => g.Seat?.At == s && g.There && g.JobNo == 0 && !g.Held && g.P.Pose == Pose.Sit && !g.P.Moving); if (by == null || s.Shut > 0) continue; int was = Guards.Reactions, gest = by.P.GestureCount; G.StandUp(); yield return null; G.SitAt(s); kicked++;
                bool ok = Guards.Reactions == was + 1 && by.P.GestureCount > gest; if (!ok) { silent++; Is(false, $"kick {kicked}: no reaction"); } words.Add(Encounters.LastLine); float t = 0; bool quarrel = false; int before = Guards.Reports; while (t < 100 && (Guards.TestGripes > 0 || Encounters.Running || Guards.Now != "")) { t += 1 / 30f; if (Encounters.Running && Encounters.Subject.StartsWith("stool")) { if (t < 9) { if (!quarrel) scenes++; quarrel = true; } } Answer(r); yield return null; } Is(t < 100, $"kick {kicked} never ended: {Guards.TestGripes} angry, {Guards.TestWay}, {Guards.Now}, running {Encounters.Running}");
            }
            G.StandUp(); Is(kicked == n, "only " + kicked + " kicks"); Debug.Log($"SOAK GUARDS kicked {kicked}, reacted {kicked - silent}, {words.Count} different first lines, {Guards.Reports} reports to a guard, {scenes} quarrels seen, {Guards.Quarrels} of {Guards.Wanted} wanted ones began");
        }
        private static IEnumerator RunPast(System.Random r)
        {
            int came = 0; for (int k = 0; k < 5; k++)
            { // up and down in front of a guard
                G.StandUp(); Guards.TestNew(); yield return Settle("before running"); var guard = Crowd.Everybody.Where(g => Crowd.JobOf(g) == "guard").Skip(k % 4).First(); var f = guard.P.T.forward; G.PlaceAt(guard.P.T.position + f * 3, guard.P.T.eulerAngles.y); double was = GuestMob.On ? GuestMob.Mob.Danger(GuestMob.Me) : 0; int talks = Guards.Talks; float t = 0; Ui.RobotHeld.Clear(); Ui.RobotHeld.Add(KeyCode.W); Ui.RobotHeld.Add(KeyCode.LeftShift);
                while (Guards.Now == "" && t < 25) { t += 1 / 30f; if ((int)(t * 30) % 20 == 0) G.Turn(Far(guard) > 6 ? Mathf.DeltaAngle(G.Yaw, Quaternion.LookRotation(guard.P.T.position + f * 2 - G.Place).eulerAngles.y) : 50); if (GuestMob.On) was = Math.Min(was, GuestMob.Mob.Danger(GuestMob.Me)); yield return null; } Ui.RobotHeld.Clear(); bool c = Guards.Now.StartsWith("Running"); if (c) came++; double running = GuestMob.On ? GuestMob.Mob.Danger(GuestMob.Me) : 0; t = 0;
                while (Guards.Now != "" && t < 90) { t += 1 / 30f; Answer(r, 0); yield return null; } if (c) { Is(Guards.Talks == talks + 1 && Guards.Mine_.Warnings == (Guards.LastTold == "none" ? 0 : 1) /* he may take the money */, $"run {k}: talks {Guards.Talks - talks}, warnings {Guards.Mine_.Warnings}"); if (GuestMob.On) { Debug.Log($"SOAK GUARDS bar {was:0.0}, after running {running:0.0}, after the talk {GuestMob.Mob.Danger(GuestMob.Me):0.0}"); Is(running <= was + 1, "the bar rose from running alone"); } }
            }
            Is(came >= 4, $"a guard came only {came} of 5 times"); Debug.Log($"SOAK GUARDS ran past a guard 5 times, he came {came} times");
        }
        /// <summary>A guest reports the player while two guards have a cheat between them: the report waits, but it is not lost.</summary>
        private static IEnumerator Busy(int n, System.Random r)
        {
            int came = 0; for (int k = 0; k < n; k++)
            {
                Guards.TestNew(); yield return Settle("before busy " + k); G.StandUp(); int guards = Crowd.Everybody.Count(g => Crowd.JobOf(g) == "guard"); if (k == 0) Debug.Log("SOAK GUARDS guards on the floor: " + guards); bool ok = false; for (int i = 0; i < 90 && !ok; i++) { ok = Guards.Begin(k % 2 == 0 ? "bats" : "walked"); for (int j = 0; j < 20; j++) yield return null; } Is(ok, "no scene for busy " + k); if (!ok) continue;
                Station s = null; Crowd.Member by = null; foreach (var x in GameRoot.Stations.Where(x => x.Plot.kind == "slot" && x.Shut <= 0).OrderBy(x => r.Next())) { by = Crowd.Everybody.FirstOrDefault(g => g.Seat?.At == x && g.There && g.JobNo == 0 && !g.Held && g.P.Pose == Pose.Sit && !g.P.Moving); if (by != null) { s = x; break; } }
                if (by == null) { Is(false, "nobody to push off"); continue; } int talks = Guards.Talks, reports = Guards.Reports; G.SitAt(s); Guards.TestReport(); if (k % 2 == 1) Guards.TestCome(Offence.Running); /* a third guard is on his way as well */ yield return null; G.StandUp(); float t = 0, told = 0; string way = ""; while (t < 260 && Guards.Reports == reports) { t += 1 / 30f; if (Guards.TestWay != "") way = Guards.TestWay; Answer(r); yield return null; } told = t; int before = k % 2 == 1 ? 1 : 0; while (t < 400 && Guards.Talks < talks + 1 + before) { t += 1 / 30f; Answer(r); yield return null; }
                bool here = Guards.Reports == reports + 1 && Guards.Talks >= talks + 1 + before; if (here) came++; else foreach (var g in Crowd.Everybody.Where(g => Crowd.JobOf(g) == "guard")) Debug.Log($"SOAK GUARDS guard held {g.Held} moving {g.P.Moving} walking {g.P.Walking} asked {g.Asked} play {Encounters.InPlay(g.P)}"); Is(here, $"busy {k}: reports {Guards.Reports - reports}, talks {Guards.Talks - talks}, last {way}, owed {Guards.TestOwed}, now {Guards.Now}"); Debug.Log($"SOAK GUARDS busy {k}: told after {told:0} s, talk after {t:0} s"); for (int i = 0; i < 6000 && (Guards.Playing != null || Guards.Now != ""); i++) { Answer(r); yield return null; }
            }
            Debug.Log($"SOAK GUARDS reports during a scene: {came} of {n} ended with the talk");
        }
        /// <summary>Up on a table twice: once with a guard who comes for it, once while one is already on his way.</summary>
        private static IEnumerator Table(System.Random r)
        {
            var tables = GameRoot.Stations.Where(x => x.Plot.kind == "blackjack" || x.Plot.kind == "roulette").Take(2).ToList(); for (int k = 0; k < 2; k++)
            {
                Guards.TestNew(); yield return Settle("before table " + k); if (k == 1) Is(Guards.TestCome(Offence.Running), "no guard before the table"); double was = GuestMob.On ? GuestMob.Mob.Danger(GuestMob.Me) : 0; G.StandOn(tables[k]); yield return null; double after = GuestMob.On ? GuestMob.Mob.Danger(GuestMob.Me) : 0; Is(k == 1 || Guards.Now.StartsWith("Table"), "no guard for the table: " + Guards.Now); if (GuestMob.On) { if (k == 0) Is(Math.Abs(after - was) < .05, $"the noise counts as well: {was:0.0} {after:0.0}"); else Debug.Log($"SOAK GUARDS a table while a guard comes for something else: the noise moves the bar by {after - was:0.0}"); }
                float t = 0; double low = after; while (Guards.Now != "" && t < 100) { t += 1 / 30f; Answer(r); if (GuestMob.On && Guards.Mine_.Warnings == 0) low = GuestMob.Mob.Danger(GuestMob.Me); yield return null; } Is(Guards.Mine_.Warnings == 1, $"table {k}: {Guards.Mine_.Warnings} warnings"); if (GuestMob.On) Debug.Log($"SOAK GUARDS table {k}: bar {was:0.0}, after the jump {after:0.0}, before the warning {low:0.0}, after it {GuestMob.Mob.Danger(GuestMob.Me):0.0}");
            }
        }
        private static float Far(Crowd.Member g) => (g.P.T.position - G.Place).magnitude;
        private static IEnumerator Four(System.Random r)
        {
            G.StandUp(); G.PlaceAt(World.Spawn.Pos + Vector3.forward * 4, 0); double bar = GuestMob.On ? GuestMob.Mob.Danger(GuestMob.Me) : 0; var rises = new List<double>(); for (int k = 1; k <= 4; k++)
            {
                yield return Settle("before warning " + k); Is(Guards.TestCome(k % 2 == 0 ? Offence.Running : Offence.Report), "no guard for " + k); float t = 0; bool said = false; while (Guards.Now != "" && t < 100) { t += 1 / 30f; if (Encounters.Asking && !said) { said = true; for (int i = 0; i < 40; i++) yield return null; Encounters.Act("reply", 1); /* k 1..3 a lie, 4 a joke */ } yield return null; }
                Is(k < 4 ? Guards.Mine_.Warnings == k : Guards.Barred, $"warning {k}: {Guards.Mine_.Warnings}, barred {Guards.Barred}"); if (GuestMob.On) { double now = GuestMob.Mob.Danger(GuestMob.Me); rises.Add(now - bar); bar = now; }
            }
            for (int i = 0; i < 60; i++) yield return null; Is(GuestMob.On ? GuestMob.Where == Casino.Mob.Place.CarPark : Guards.TestOutside, "not outside"); if (GuestMob.On) Is(!GuestMob.Enter(Casino.Mob.Place.Floor), "in again at once"); double left = Guards.Mine_.Barred; for (int i = 0; i < 150; i++) yield return null; Is(Guards.Mine_.Barred < left - .05, $"time outside stands still, {left} {Guards.Mine_.Barred}"); Guards.TestPass(2);
            if (GuestMob.On) { Is(GuestMob.Enter(Casino.Mob.Place.Floor), "not in again after the time"); G.Put(World.Spawn.Pos, 0); } else { yield return null; yield return null; var b = GameRoot.Ui.Seen.FirstOrDefault(x => x.label == "Go in"); Is(b.label != null, "no way in"); Ui.RobotMouse = b.at; yield return null; Ui.RobotClick = true; yield return null; Ui.RobotClick = false; yield return null; Is(!Guards.TestOutside, "still outside"); }
            for (int i = 0; i < 30; i++) yield return null; if (rises.Count > 0) Debug.Log("SOAK GUARDS the bar rose by " + string.Join(", ", rises.Select(x => x.ToString("0.0"))));
        }
        private static IEnumerator Cheats(int n, System.Random r, string only)
        {
            foreach (string kind in Guards.Kinds.Where(k => only == null || k == only)) { float all = 0; int done = 0, floor = 0, led = 0, bats = 0; for (int k = 0; k < n; k++)
            {
                bool ok = false; for (int i = 0; i < 60 && !ok; i++) { var at = World.Spawn.Pos; for (int j = 0; j < 40; j++) { at = Crowd.Spare(); if (World.ZoneAt(at)?.id == (k % 2 == 0 ? "pit" : "slots")) break; } G.PlaceAt(at, r.Next(360)); ok = Guards.Begin(kind); if (!ok) for (int j = 0; j < 20; j++) yield return null; } Is(ok, kind + " could not start"); if (!ok) continue; int played = Guards.Played, people = Crowd.Everybody.Count(g => !g.Extra); float t = 0; bool f = false, l = false, b = false;
                while (Guards.Playing != null && t < 200) { t += 1 / 30f; f |= Guards.ScenePose == Pose.Floor; l |= Guards.SceneLed; b |= Guards.SceneHasBats; Answer(r); yield return null; } all += t; if (Guards.Played == played + 1) done++; if (f) floor++; if (l) led++; if (b) bats++; yield return Settle($"{kind} {k}"); if (kind != "watched") { for (int i = 0; i < 1300 && Crowd.Everybody.Count(g => !g.Extra) < people; i++) yield return null; Is(Crowd.Everybody.Count(g => !g.Extra) >= people, $"{kind}: nobody came for the one who left, {people} then {Crowd.Everybody.Count}"); }
            }
            Debug.Log($"SOAK GUARDS scene {kind}: {done} of {n} to the end, {all / n:0} s each, led out {led}, bats {bats}, on the floor {floor}"); Is(done == n, $"{kind}: only {done} of {n}, {Guards.CutWhy}"); Is(led == (kind == "watched" ? 0 : n) && bats == (kind == "bats" || kind == "cutoff" ? n : 0) && floor == (kind == "bats" ? n : 0), kind + ": not all of it was seen"); }
        }
        private static IEnumerator Life(int seconds, System.Random r)
        {
            Guards.Auto = true; int was = Guards.Played, cut = Guards.Cut; string now = null; var starts = new List<string>(); int on = 0; Ui.RobotHeld.Clear(); for (float t = 0; t < seconds; t += 1 / 30f)
            {
                int i = (int)(t * 30); if (i % 40 == 0) { Ui.RobotHeld.Clear(); Ui.RobotHeld.Add(new[] { KeyCode.W, KeyCode.W, KeyCode.A, KeyCode.D }[r.Next(4)]); if (r.Next(3) == 0) Ui.RobotHeld.Add(KeyCode.LeftShift); G.Turn(r.Next(-70, 70)); } if (i % 900 == 899) { var s = GameRoot.Stations.Where(x => x.Plot.kind == "slot" && x.Shut <= 0).OrderBy(x => r.Next()).First(); G.StandUp(); G.SitAt(s); } if (i % 900 == 300) G.StandUp(); if (Guards.Barred) Guards.TestPass(3); Guards.TestGoIn(); Answer(r); bool busy = Encounters.Running, talk = Guards.Now != "" || Guards.TestGripes > 0; yield return null; if (Guards.Playing != null && now == null) { starts.Add($"{t:0} {Guards.Playing}"); if (busy || talk) on++; } now = Guards.Playing;
            }
            Ui.RobotHeld.Clear(); G.StandUp(); Debug.Log($"SOAK GUARDS {seconds} s by themselves: {Guards.Played - was} cheats caught, cut short {Guards.Cut - cut}{Guards.CutWhy}; begun at {string.Join(", ", starts)}"); Is(Guards.Cut == cut, "scenes cut short"); Is(on == 0, on + " began on top of something else"); Is(starts.Count >= seconds / 800 && starts.Count <= seconds / 330 + 1, $"{starts.Count} scenes in {seconds} s"); for (int i = 0; i < 6000 && (Guards.Playing != null || Guards.Now != "" || Encounters.Running); i++) { Answer(r); yield return null; }
        }

        // ---- pictures

        // "guards.<kind>" or "guards.<kind>@<moment>": in that moment (TestPhase) and <late> tenths later everybody stands still until the picture is taken, e.g. guards.bats@swing.2
        private static string _kind, _when; private static float _t, _late; private static bool _on, _placed;
        public static bool Stage(string id)
        {
            Hold = false; _kind = id.Substring(7); _when = null; _late = .3f; int cut = _kind.IndexOf('@'); if (cut > 0) { var w = _kind.Substring(cut + 1).Split('.'); _when = w[0]; if (w.Length > 1) _late = int.Parse(w[1]) / 10f; _kind = _kind.Substring(0, cut); } _t = 0; _on = true; _placed = false;
            if (_kind == "sign") { Session.Slot.State.Remove("mob"); Session.Slot.State["mob_told"] = "1"; GuestMob.TestOn = true; Session.Slot.Mob = "full"; GameRoot.Go("MenuMode"); GameRoot.Go("GuestMode"); }
            Encounters.SetLevel(2); Encounters.Engine.Break(0); Guards.TestNew(); G.StandUp(); Encounters.Force(null); if (_kind == "angry" || _kind == "report")
            { foreach (var s in GameRoot.Stations.Where(x => x.Plot.kind == "slot")) { var by = Crowd.Everybody.FirstOrDefault(g => g.Seat?.At == s && g.There && g.JobNo == 0 && !g.Held && g.P.Pose == Pose.Sit); if (by == null) continue; G.StandBefore(s); G.SitAt(s); G.StandUp(); if (_kind == "report") Guards.TestReport(); return true; } return false; }
            G.PlaceAt(World.Spawn.Pos + Vector3.forward * 6, 0); if (_kind == "talk" || _kind == "sign") { if (_kind == "sign") Guards.Told("plain"); return Guards.TestCome(_kind == "sign" ? Offence.Running : Offence.Report); }
            return Guards.Begin(_kind);
        }
        /// <summary>The camera keeps beside what happens.</summary>
        public static void Frame(float dt)
        {
            if (!_on) return; _t += dt; if (_kind == "report") Guards.TestNearGuard(); string now = Guards.TestPhase; if (_when != null && now == _when && !Hold && (_late -= dt) < 0) { Hold = true; _placed = false; }
            var (a, b) = Guards.TestPair; if (a == default) return; if (_when == "door") { var d = Crowd.DoorAt; G.PlaceAt(d + new Vector3(-1.5f, 0, 3.2f), 0); G.LookAt(d + new Vector3(0, 1.15f, -.8f)); return; } if (_kind == "talk" || _kind == "sign") { G.LookAt(a + Vector3.up * 1.4f); return; } var mid = (a + b) / 2; if (_kind == "angry") mid = b = a; if (Hold ? !_placed : (int)(_t * 30) % 45 == 1 || (G.Place - mid).magnitude > 6)
            { // from the side of the two, with nobody and nothing between
                _placed = true; var side = Vector3.Cross(Vector3.up, a == b ? Vector3.forward : (b - a).normalized); float best = -99; var at = G.Place; for (int i = 0; i < 32; i++) for (float far = 2.6f; far < 3.7f; far += .5f)
                { var d = Quaternion.Euler(0, i * 11.25f, 0) * Vector3.forward; var q = mid + d * far; if (!World.Free(q)) continue; float v = Mathf.Abs(Vector3.Dot(d, side)) - Mathf.Abs(far - 3) * .2f; for (float k = .2f; k < .85f; k += .1f) { var on = Vector3.Lerp(q, mid, k); if (!World.Free(on)) v -= .5f; } foreach (var p in Person.All) if (p.Go != null && (p.T.position - mid).magnitude > .9f) { float along = Vector3.Dot(p.T.position - q, -d); if (along > -.3f && along < far && (p.T.position - q + d * along).magnitude < .5f) v -= 1.5f; } if (v > best) { best = v; at = q; } } G.PlaceAt(at, 0);
            } G.LookAt(mid + Vector3.up * 1.05f);
        }
    }
}
