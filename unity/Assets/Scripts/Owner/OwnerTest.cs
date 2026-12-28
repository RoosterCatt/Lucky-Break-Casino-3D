using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Manager;
using UnityEngine;

namespace Lbc
{
    public sealed partial class OwnerMode
    {
        /// <summary>Pictures: ph-home, ph-Shop ... (phone on foot), ph-pc, ph-pc-Money (computer), ph-up-Staff (from above), ph-offer, ph-debt, ph-report.</summary>
        private void PhoneDemo(string what)
        {
            if (what == "pace") { PhoneDemo("Home"); GameRoot.I.StartCoroutine(PhonePace()); return; }
            PhoneEnd(); FamilyEnd(); Unhook(); foreach (var m in _signs.Values) UnityEngine.Object.Destroy(m); _signs.Clear(); _tab = Tab.None; _pick = null; bool offer = what == "offer"; Begin(ManagerGame.New(_plan, new Casino.Core.SeededRng(5), Difficulty.Normal, !offer));
            foreach (string id in new[] { "blackjack-1", "roulette-1", "slot-1", "slot-2", "slot-3", "slot-4" }) _g.BuyGame(id); foreach (var role in new[] { StaffRole.Dealer, StaffRole.Dealer, StaffRole.Bartender, StaffRole.Clerk }) { var c = _g.Candidates.FirstOrDefault(x => x.Role == role); if (c != null) _g.Hire(c.Id); } _g.StartCampaign(CampaignKind.Flyers, 1, 2); if (what == "debt") _g.SetCreditPolicy(CreditPolicy.Generous, .1m); int last = what == "debt" ? 11 : 5;
            for (int d = 0; d <= last && !offer; d++) { _g.OpenDoors(); while (_g.Phase == GamePhase.Open && !(d == last && _g.Minute > 420 && (what != "debt" || _g.Guests.Any(q => q.Debt > 0) || _g.Minute > 900) && what != "report")) { if (_g.PendingDecision != null) _g.Decide(0); foreach (var q in _g.Guests.ToList()) if (!q.Arrived) _g.Arrived(q.Id); _g.Tick(.5); } if (d < last) _g.StartNextDay(); }
            if (_g.PendingDecision != null) _g.Decide(0); Refill(); GameRoot.Ui.ClearToasts(); _walk = true; _pos = new Vector3(0, 0, -17); _yaw = 0; _pitch = 4; Stage.ShowCeiling(true); _paused = true; if (offer) { _offer = true; return; } if (what == "report") return;
            if (what == "foot") { _pos = new Vector3(0, 0, World.Points.exit.Pos.z + 3.2f); return; } if (what == "desk") { _pos = DeskAt + new Vector3(-.3f, 0, -1.5f); _yaw = 8; _pitch = 18; return; } if (what == "counter") { _pos = new Vector3(5.6f, 0, 19.2f); _yaw = 0; return; }
            if (what == "debt") { var q = _g.Guests.FirstOrDefault(x => x.Debt > 0); if (q?.File == null) { Debug.LogError("SOAK no debtor for the picture"); return; } Figures(0); if (_figs.TryGetValue(q.Id, out var f)) { f.P.Stop(); f.P.Pose = Pose.Stand; f.P.T.SetPositionAndRotation(_pos + new Vector3(.2f, 0, 2.4f), Quaternion.Euler(0, 180, 0)); _pitch = 0; } Launch(App.Debts); _apps.Debtor = q.File.Id; OnDebtor(q.File, DebtAction.FriendlyWord, DebtResult.Promises, "Next week. On my mother. She is very old and very rich."); return; }
            if (what.StartsWith("up-")) { _walk = false; Stage.ShowCeiling(false); if (Enum.TryParse<Tab>(what.Substring(3), true, out var t)) _tab = t; return; } if (what.StartsWith("pc")) { _desktop = true; if (what.Length > 3 && Enum.TryParse<App>(what.Substring(3), true, out var b)) Launch(b); return; }
            _phone = true; _up = 1; if (Enum.TryParse<App>(what.TrimEnd('1', '2', '3'), true, out var a)) { Launch(a); if (char.IsDigit(what[what.Length - 1])) _apps.Sub(a, what[what.Length - 1] - '0'); }
        }
        /// <summary>In a real window (tools\peek.ps1 -Views "p=mode:OwnerMode:ph-pace" -Seconds 200): how long the pictures take on foot, with the phone, at the computer and at the end of a day, and who has the mouse.</summary>
        private IEnumerator PhonePace()
        {
            bool done = false; Application.wantsToQuit += () => done; yield return new WaitForSecondsRealtime(9); QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; if (_fam != null || _invite) { FamilyEnd(); _invite = false; } /* its cards would stop the house */ int wrong = 0; var all = new List<double>(); string slow = ""; _paused = false; _speed = 1;
            void Mouse(string when, bool free) { bool ok = PhoneFree == free; if (!ok) wrong++; Debug.Log($"PEEK PHONE mouse {when}: the game wants it {(PhoneFree ? "free" : "caught")}, {(ok ? "right" : "WRONG")}; Windows says {Cursor.lockState}, visible {Cursor.visible}, window in front {Application.isFocused}, minute {_g.Minute:0}, {_figs.Count} people" + (ok ? "" : $"; phone {_phone}, pc {_desktop}, offer {_offer}, card {_cardOpen}, file {_footFile}, desk {_desk}, question {_g.PendingDecision?.Text}, phase {_g.Phase}, invite {_invite}, family {FamilyCard}, tutorial {Asking}, picked {_pick}{_pickGuest}{_paint}")); }
            IEnumerator Watch(string name, float seconds, Action<float> each = null)
            {
                all.Clear(); slow = ""; double from = Time.realtimeSinceStartupAsDouble, last = from; while (last - from < seconds) { each?.Invoke((float)(last - from)); double own = OwnerTest.Work(); yield return null; double now = Time.realtimeSinceStartupAsDouble, ms = (now - last) * 1000; last = now; all.Add(ms); if (ms > 20 && slow.Length < 900) slow += $" [{ms:0} ms at {now - from:0.0} s, own work {OwnerTest.Work() - own:0}]"; }
                all.Sort(); Debug.Log($"PEEK PHONE {name} {UnityEngine.Screen.width}x{UnityEngine.Screen.height}: {all.Average():0.0} ms, 1 in 100 above {all[(int)(all.Count * .99f)]:0.0}, worst {all[all.Count - 1]:0.0}, {all.Count(x => x > 33.4)} of {all.Count} above 33.4;{slow}");
            }
            OwnerTest.Tune(); void Go(float t) { _pos = new Vector3(Mathf.Sin(t) * 2, 0, -17 + Mathf.PingPong(t * 3, 30)); _yaw = Mathf.Sin(t * .7f) * 70; }
            PhoneClose(); yield return Watch("on foot", 10, Go); Mouse("walking", false); _phone = true; _app = App.None; yield return Watch("on foot, phone up", 10, Go); Mouse("with the phone", true);
            foreach (var a in Apps.All) if (a.app != App.Family) { Launch(a.app); yield return Watch("phone, " + a.name, 1.2f); } PhoneClose(); yield return Watch("phone away", 1); Mouse("after the phone", false);
            _desktop = true; _app = App.None; yield return Watch("computer", 2); Mouse("at the computer", true); foreach (var a in Apps.All) if (a.app != App.Family) { Launch(a.app); yield return Watch("computer, " + a.name, 1); } PhoneClose(); yield return Watch("up from the computer", 1); Mouse("after the computer", false);
            _cardOpen = true; yield return Watch("card of a thing", .5f); Mouse("with a card open", true); _cardOpen = false; yield return Watch("card closed", .5f); Mouse("after the card", false); PauseMenu.Show(); yield return Watch("menu", 1); PauseMenu.Close(); yield return Watch("menu closed", .5f); Mouse("after the menu", false);
            ToggleWalk(); yield return Watch("from above", 3); Mouse("from above", true); ToggleWalk(); yield return Watch("on foot again", 3); Mouse("on foot again", false);
            for (int day = 1; day < 4; day++)
            {
                while (_g.Phase == GamePhase.Open && _g.Minute < 1050) { if (_g.PendingDecision != null) _g.Decide(0); foreach (var q in _g.Guests.ToList()) if (!q.Arrived) _g.Arrived(q.Id); _g.Tick(.5); } yield return null; yield return null; yield return null; _speed = 4; if (_g.Minute < 1080 && day == 2) _phone = true; bool ended = false; yield return Watch("end of day " + _g.Day, 12, t => { if (_g.PendingDecision != null) _g.Decide(0); if (_g.Phase == GamePhase.Closed && !ended) { ended = true; Debug.Log($"PEEK PHONE closed at {t:0.0} s"); } });
                Mouse("on the report", true); if (_g.Phase != GamePhase.Closed) break; Tell(_g.StartNextDay()); Save(); yield return Watch("next morning, saved", 2); Mouse("in the morning", _phone); OpenUp(); yield return Watch("doors open", 6); if (_g.PendingDecision == null) Mouse("doors open", false);
            }
            GameRoot.Go("GuestMode"); yield return null; yield return null; Debug.Log($"PEEK PHONE for comparison, a guest on foot: {Cursor.lockState}, visible {Cursor.visible}");
            Debug.Log($"PEEK PHONE finished, {wrong} wrong"); done = true; Application.Quit();
        }
        internal ManagerGame Game => _g; internal bool Stuck => _g != null && _g.PendingDecision != null; internal void TestApp(App a, bool pc) { _desktop = pc; Launch(a); } internal void TestSpeed() { _speed = 4; _paused = false; } internal void ToView(bool walk) { if (_walk != walk) ToggleWalk(); } internal bool Walking => _walk;
    }

    /// <summary>-robot "owner2:600": a new house played for so many seconds with the phone, the computer and the view from above; saved and loaded on the way; every button pressed; the money of the book must be the money in the safe.</summary>
    public static class OwnerTest
    {
        public static int Bad;
        private static void Check(bool ok, string what) { if (ok) return; Bad++; Debug.LogError("SOAK OWNER2 " + what); }
        /// <summary>The lines in which two saved houses differ, "" when they are the same.</summary>
        private static string Differ(string a, string b)
        {
            if (a == b) return ""; var x = a.Split(new[] { "\",\"" }, StringSplitOptions.None); var y = b.Split(new[] { "\",\"" }, StringSplitOptions.None); var inX = new HashSet<string>(x); var inY = new HashSet<string>(y); var gone = x.Where(l => !inY.Contains(l)).ToList(); var fresh = y.Where(l => !inX.Contains(l)).ToList();
            return gone.Count + " lines gone: " + string.Join(" | ", gone.Take(3)) + "; " + fresh.Count + " new: " + string.Join(" | ", fresh.Take(3));
        }
        [System.Runtime.InteropServices.DllImport("kernel32")] private static extern IntPtr GetCurrentThread();
        [System.Runtime.InteropServices.DllImport("kernel32")] private static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles);
        /// <summary>Work of this thread alone: a picture that took long without work of ours was held up by another program or the graphics card.</summary>
        internal static double Work() { ulong c = (ulong)System.Diagnostics.Stopwatch.GetTimestamp(); if (Keys.Windows) QueryThreadCycleTime(GetCurrentThread(), out c); return c / _perMs; }
        private static double _perMs = 1; internal static void Tune() { _perMs = 1; var w = System.Diagnostics.Stopwatch.StartNew(); double c = Work(); while (w.ElapsedMilliseconds < 60) { } _perMs = (Work() - c) / w.Elapsed.TotalMilliseconds; }
        public static IEnumerator Run(string arg)
        {
            Bad = 0; OwnerMode.OfferInTests = true; OwnerMode.FamilyInTests = true; Tune(); int failures = 0; string last = ""; Application.LogCallback hear = (m, s, t) => { if (t == LogType.Exception) failures++; }; Application.logMessageReceived += hear; var r = new System.Random(GameRoot.Seed); var used = new HashSet<string>(); int clicks = 0, loads = 0, checks = 0, days = 0; string slow = ""; double worst = 0, rush = 0, sum = 0; int n = 0;
            Saves.House = Saves.NewHouse("Robot", "Normal", "quiet"); GameRoot.Go("OwnerMode"); var o = (OwnerMode)GameRoot.Mode; yield return null; yield return null; Check(o.Walking, "a new house must start on foot"); Check(o.Game.SecondVersion, "a new house must have the new rules"); decimal start = o.Game.Finance.Cash; var g = o.Game; int day = g.Day;
            foreach (string id in new[] { "blackjack-1", "roulette-1", "slot-1", "slot-2", "slot-3" }) g.BuyGame(id); foreach (var role in new[] { StaffRole.Dealer, StaffRole.Dealer, StaffRole.Clerk }) { var c = g.Candidates.FirstOrDefault(x => x.Role == role); if (c != null) g.Hire(c.Id); }
            int frames = (int)(float.Parse(arg) * 30); for (int i = 0; i < frames; i++)
            {
                if (GameRoot.Mode != o) { GameRoot.Go("OwnerMode"); yield return null; continue; } g = o.Game; if (g == null) { yield return null; continue; }
                Ui.RobotClick = false; Ui.RobotKey = KeyCode.None; if (i % 240 == 0) { o.TestSpeed(); o.TestApp((App)(1 + r.Next(10)), r.Next(3) == 0); } if (i % 900 == 450) o.ToView(!o.Walking);
                if (i % 3 == 0) { var seen = GameRoot.Ui.Seen.Where(b => b.label != "Menu" && b.label != "Main menu" && !b.label.StartsWith("Quit") && !b.label.StartsWith("Fire") && b.label != "Start again" && b.label != "Pause").ToList(); if (seen.Count > 0) { var fresh = seen.Where(b => !used.Contains(b.label)).ToList(); var pick = fresh.Count > 0 && r.Next(2) == 0 ? fresh[r.Next(fresh.Count)] : seen[r.Next(seen.Count)]; Ui.RobotMouse = pick.at; used.Add(pick.label); last = pick.label; } if (r.Next(60) == 0) Ui.RobotKey = new[] { KeyCode.Tab, KeyCode.E, KeyCode.G, KeyCode.Escape }[r.Next(4)]; } else if (i % 3 == 1) { Ui.RobotClick = true; clicks++; }
                if (i % 900 == 890) { for (int k = 0; k < 4000 && g.Phase == GamePhase.Open; k++) { if (g.PendingDecision != null) g.Decide(0); foreach (var q in g.Guests.ToList()) if (!q.Arrived) g.Arrived(q.Id); g.Tick(.5); } }
                if (PauseMenu.IsOpen) PauseMenu.Close(); double t = Time.realtimeSinceStartupAsDouble, own = Work(); int gc = GC.CollectionCount(0), dayWas = g.Day; var phase = g.Phase; string state = o.TutorialState; yield return null; own = Work() - own; double ms = (Time.realtimeSinceStartupAsDouble - t) * 1000; sum += ms; n++; if (i > 60) { bool rushed = i % 900 == 890; if (rushed) rush = Math.Max(rush, ms); else if (ms > worst) worst = ms; if (ms > 33 && slow.Length < 6000) slow += $"\nSOAK OWNER2 slow{(rushed ? " after the test rushed through a day" : "")}: {ms:0} ms, own work {own:0} ms, picture {i} ({i % 900}), {state} -> {o.TutorialState}, {phase} -> {o.Game?.Phase}, day {dayWas} -> {o.Game?.Day}, last button {last}, collected {GC.CollectionCount(0) - gc};"; } g = o.Game; if (g == null) continue;
                if (g.Day != day) { day = g.Day; days++; var rep = g.LastReport; if (rep != null) { checks++; Check(rep.SafeBefore + rep.Money.HouseLines.Sum(l => l.Amount) + rep.Money.OtherLines.Sum(l => l.Amount) == Math.Round(rep.CashAfter, MidpointRounding.AwayFromZero), "the report of day " + rep.Day + " does not add up"); } }
                if (i % 2700 == 2600) { loads++; string before = g.Save(); decimal cash = g.Finance.Cash; Saves.Auto(Saves.House); GameRoot.Go("MenuMode"); yield return null; Saves.House = Saves.Houses.First(h => h.Name == "Robot"); GameRoot.Go("OwnerMode"); string now = Differ(before, o.Game.Save()); Check(now == "", "a loaded house differs: " + now); yield return null; Debug.Log("SOAK OWNER2 load " + loads + ", the same house one picture later (" + o.Game.Phase + "): safe " + cash + " -> " + o.Game.Finance.Cash + ", " + Differ(before, o.Game.Save())); }
            }
            Ui.RobotClick = false; Ui.RobotKey = KeyCode.None; Bad += failures; Debug.Log($"SOAK OWNER2: {clicks} clicks on {used.Count} different buttons, {days} days, {checks} reports checked, {loads} times saved and loaded, level {o.Game?.Level}, cash {start} to {o.Game?.Finance.Cash}, picture {sum / Math.Max(1, n):0.0} ms, worst {worst:0}, after a rushed day {rush:0}, {Bad} failures. Above 33 ms:{(slow == "" ? " none" : slow)}");
            // an old house: No keeps it, Yes keeps a copy
            foreach (bool yes in new[] { false, true }) { var h = Saves.NewHouse(yes ? "Old yes" : "Old no", "Normal", "quiet"); h.State["house"] = ManagerGame.New(OwnerMode.Floor(), new Casino.Core.SeededRng(4)).Save(); int had = Saves.Houses.Count(); GameRoot.Go("MenuMode"); yield return null; Saves.House = h; GameRoot.Go("OwnerMode"); yield return null; yield return null; var b = GameRoot.Ui.Seen.FirstOrDefault(x => x.label.StartsWith(yes ? "Yes" : "No,")); Check(b.label != null, "the question to an old house is missing"); if (b.label == null) continue; Ui.RobotMouse = b.at; Ui.RobotClick = true; yield return null; Ui.RobotClick = false; yield return null; Check(o.Game.SecondVersion == yes, "the answer " + yes + " was not followed"); Check(Saves.Houses.Count() == had + (yes ? 1 : 0), "the copy of the old house is wrong"); GameRoot.Go("MenuMode"); yield return null; Saves.House = h; GameRoot.Go("OwnerMode"); yield return null; yield return null; Check(!GameRoot.Ui.Seen.Any(x => x.label.StartsWith("Yes, use")), "asked twice"); }
            GameRoot.Go("MenuMode"); yield return null; foreach (var h in Saves.Houses.Where(h => h.Name == "Robot" || h.Name.StartsWith("Old ")).ToList()) Saves.Delete(h); // a lost house would stop the next test
            Application.logMessageReceived -= hear; OwnerMode.OfferInTests = OwnerMode.FamilyInTests = false; Debug.Log("SOAK OWNER2 old houses checked, " + Bad + " failures in all");
        }
    }
}
