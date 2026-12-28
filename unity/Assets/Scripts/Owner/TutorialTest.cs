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
        /// <summary>Pictures: tut-question, tut-walk ... one for every task, tut-desk (computer), tut-upshop (panel from above).</summary>
        private void TutorialDemo(string what)
        {
            TutorialInTests = true; PhoneEnd(); FamilyEnd(); Unhook(); foreach (var m in _signs.Values) UnityEngine.Object.Destroy(m); _signs.Clear(); _tab = Tab.None; _pick = null; if (Saves.House != null) Saves.House.State.Remove(TutKey); Begin(ManagerGame.New(_plan, new Casino.Core.SeededRng(5), Difficulty.Normal, true)); _tab = Tab.None; _walk = true; Stage.ShowCeiling(true); _pos = new Vector3(0, 0, World.Points.exit.Pos.z + 3.2f); _yaw = 0; _pitch = 2; GameRoot.Ui.ClearToasts();
            if (what == "question") { _ask = true; return; } TutorialStart(); if (what == "walk") return; void To(Step s) => _lesson.At = s; void Up(App a, int sub = -1) { _phone = true; _up = 1; Launch(a); if (sub >= 0) _apps.Sub(a, sub); } string game = null; void Order() { game = _g.OrderGame(GameKind.Blackjack).Id; _g.OrderGood("plant-fern"); PlaceSync(); }
            void Stand() { Order(); var i = _plan.Plots.First(p => p.Kind == GameKind.Blackjack); _g.Place(game, i.X, i.Z, i.Yaw); PlaceSync(); } void Guests() { Stand(); _g.Hire(_g.Candidates.First(c => c.Role == StaffRole.Dealer).Id); _g.OpenDoors(); for (int i = 0; i < 240 && _g.Minute < 61; i++) _g.Tick(.5); }
            switch (what)
            {
                case "phone": To(Step.Phone); break; case "game": To(Step.Game); Up(App.None); break; case "game2": To(Step.Game); Up(App.Shop, 0); break; case "good": Order(); foreach (var x in _g.OwnGoods.ToList()) _g.Sell(x.Key); To(Step.Good); Up(App.Shop, 0); break; case "good2": Order(); foreach (var x in _g.OwnGoods.ToList()) _g.Sell(x.Key); To(Step.Good); Up(App.Shop, 1); break;
                case "fetch": Order(); To(Step.Place); break; case "fetch2": Order(); To(Step.Place); View(16.5f, 13, 90, 12); break; case "carry": Order(); To(Step.Place); View(8, 11, 200, 12); Carry(game); break; case "put": { Order(); To(Step.Place); var i = _plan.Plots.First(p => p.Kind == GameKind.Blackjack); View((float)i.X, -(float)i.Z - 4, 0, 24); Carry(game); _hold.Yaw = (float)i.Yaw; OpenIt(); break; }
                case "paint": Stand(); To(Step.Paint); Up(App.Shop, 2); break; case "dealer": Stand(); To(Step.Dealer); Up(App.Staff, 1); break; case "open": Stand(); To(Step.Open); break; case "open2": Stand(); To(Step.Open); Up(App.None); break;
                case "look": Guests(); To(Step.Look); break; case "lookread": Guests(); To(Step.Look); _pick = game; break; case "goals": Guests(); To(Step.Goals); break; case "goalsread": Guests(); To(Step.Goals); Up(App.Goals); break; case "above": Guests(); To(Step.Above); break; case "aboveread": Guests(); To(Step.Above); ToggleWalk(); break; case "tomorrow": Guests(); To(Step.Tomorrow); break;
                case "bill": case "end": Guests(); for (int i = 0; i < 4000 && _g.Phase == GamePhase.Open; i++) { if (_g.PendingDecision != null) _g.Decide(0); _g.Tick(.5); } _g.StartNextDay(); To(what == "end" ? Step.End : Step.Bill); if (what == "bill") Up(App.Bills); break;
                case "desk": To(Step.Game); _pos = DeskAt + new Vector3(0, 0, -1.2f); _desktop = true; Launch(App.Shop); _apps.Sub(App.Shop, 0); break; case "upshop": Order(); foreach (var x in _g.OwnGoods.ToList()) _g.Sell(x.Key); To(Step.Good); ToggleWalk(); _tab = Tab.House; _apps.Sub(App.Shop, 1); break;
            }
            GameRoot.Ui.ClearToasts();
        }

        // ---- the robot: it reads only what the tutorial shows (the task, the glowing button, the place in the room) and uses keys and mouse

        internal string TutAt => _lesson == null ? _ask ? "ask" : "none" : _lesson.At.ToString(); internal string TutNow => _lesson?.Now.ToString() ?? "none"; internal bool TutAsks => Asking;
        private IEnumerator Press(Act a) { Ui.RobotKey = Keys.Of(a).Now[0]; yield return null; Ui.RobotKey = KeyCode.None; yield return null; }
        private IEnumerator Tap2(Vector2 at) { Ui.RobotMouse = at; yield return null; Ui.RobotClick = true; yield return null; Ui.RobotClick = false; yield return null; }
        internal IEnumerator TapButton(string start) { for (int i = 0; i < 20; i++) { var b = GameRoot.Ui.Seen.FirstOrDefault(x => x.label.StartsWith(start)); if (b.label != null) { yield return Tap2(b.at); yield break; } yield return null; } TutorialTest.Fail("no button " + start); }
        private void Turn(Vector3 to, float high) { var d = to - _pos; d.y = 0; if (d.sqrMagnitude > .001f) _yaw = Mathf.MoveTowardsAngle(_yaw, Quaternion.LookRotation(d).eulerAngles.y, 14); _pitch = Mathf.Clamp(-Mathf.Atan2(high - 1.68f, d.magnitude) * Mathf.Rad2Deg, -70, 75); }
        /// <summary>One picture on the way; true when near enough.</summary>
        private bool Toward(Vector3 to, float near) { to.y = 0; if ((to - _pos).magnitude <= near) { Ui.RobotHeld.Clear(); return true; } var way = World.Path(_pos, to); var next = to; if (way != null) foreach (var p in way) if ((new Vector3(p.x, 0, p.z) - _pos).magnitude > .6f) { next = p; break; } Turn(next, 1.4f); Ui.RobotHeld.Add(Keys.Of(Act.Forward).Now[0]); return false; }
        /// <summary>Plays on until a step is reached. false = stuck.</summary>
        internal IEnumerator TutPlay(Func<bool> done, bool pc = false)
        {
            string was = ""; int same = 0, all = 0; while (!done() && _lesson != null)
            {
                string now = _lesson.At + "/" + _lesson.Now; if (now != was) { was = now; same = 0; TutorialTest.Note(now); } if (++same > 900 || ++all > 6000) { if (all > 6000) TutorialTest.Fail("goes round and round: " + TutorialTest.Last()); TutorialTest.Fail("stuck at " + now + ", phone " + _phone + " " + _app + ", at " + _pos + " to " + _lesson.To + ", want " + _lesson.Want + _lesson.WantN + _lesson.WantId + ", menu " + PauseMenu.IsOpen + ", busy " + Busy + ", dialog " + GameRoot.Ui.DialogOpen + ", phase " + _g.Phase + ", hold " + _hold?.Id + _hold?.Good + ", card " + _pick + _pickGuest + ", buttons " + string.Join("|", GameRoot.Ui.Seen.Select(b => b.label).Take(14))); yield break; } var l = _lesson; bool up = _phone || _desktop;
                if (FamilyCard) { Ui.RobotHeld.Clear(); yield return Cards(); continue; } if (_g.PendingDecision != null) { _g.Decide(0); yield return null; continue; } if (_invite) { yield return TapButton("No"); continue; }
                switch (l.Now)
                {
                    case Todo.Walk: _yaw += 2; Ui.RobotHeld.Add(Keys.Of(Act.Forward).Now[0]); yield return null; Ui.RobotHeld.Clear(); break;
                    case Todo.Phone: Ui.RobotHeld.Clear(); yield return Press(Act.Phone); break;
                    case Todo.Loan: case Todo.Game: case Todo.Good: case Todo.Paint: case Todo.Dealer: case Todo.Goals: case Todo.Bill: if (!up && _walk) { if (PlaceCardOpen || _hold != null) yield return Press(Act.Menu); yield return Press(Act.Phone); for (int i = 0; i < 12; i++) yield return null; } else if (Time.frameCount - l.ShineAt <= 1 && (!_phone || _up >= 1)) yield return Tap2(l.Shine); else yield return null; break;
                    case Todo.OnFoot: if (_phone) yield return Press(Act.Phone); yield return Press(Act.OnFoot); break;
                    case Todo.Fetch: if (up) { yield return Press(Act.Phone); break; } if (PlaceCardOpen) { yield return Press(Act.Menu); break; } if (_hold != null) { yield return Press(Act.Menu); break; } if (l.To is Vector3 crate && Toward(crate, 1.9f)) { Turn(crate, .35f + crate.y); if (_near != null && _crates.ContainsKey(_near) && _g.Plot(_near) != null) yield return Press(Act.Use); else if (same % 90 > 60) { _pitch -= 6; if (same % 90 > 75) _yaw += 5; } } yield return null; break;
                    case Todo.Carry: if (up) { yield return Press(Act.Phone); break; } if (l.To is Vector3 spot && Toward(spot, 3)) yield return Press(Act.Use); yield return null; break;
                    case Todo.Put: if (up) { yield return Press(Act.Phone); break; } if (l.To is Vector3 aim) { if (Toward(aim, 3)) { Turn(aim, 0); yield return null; if (_hold != null && _hold.Aimed && _hold.Fits) yield return Press(Act.Use); else if (same % 20 == 19) yield return Press(Act.PlaceTurn); } } yield return null; break;
                    case Todo.Open: if (up) yield return Tap2(l.Shine); else if (_build) yield return Press(Act.PlaceMode); else if (Busy) yield return Press(Act.Menu); else yield return Press(Act.Confirm); break;
                    case Todo.Look: if (up) { yield return Press(Act.Phone); break; } if (_hold != null) { yield return Press(Act.Menu); break; } if (!_walk) { if (_tab != Tab.None || _build) yield return Press(Act.Menu); else if (l.To is Vector3 below) { _focus = below; _dist = 14; yield return null; if (Screen(GameRoot.Ui, below + Vector3.up * (AnyGame() ? .7f : 1.1f), out var at)) yield return Tap2(at); } yield return null; break; } if (l.To is Vector3 g && Toward(g, 2.4f)) { Turn(g, .95f); if (_near != null || _nearGuest != 0) yield return Press(Act.Use); } yield return null; break;
                    case Todo.LookRead: Ui.RobotHeld.Clear(); yield return Press(Act.Menu); break; case Todo.GoalsRead: yield return Press(Act.Phone); break;
                    case Todo.Above: if (up) yield return Press(Act.Phone); if (PlaceCardOpen || _hold != null) yield return Press(Act.Menu); yield return Press(Act.OnFoot); break; case Todo.AboveRead: yield return Press(Act.OnFoot); break;
                    case Todo.BuildIt: { PlotInfo fit = null; foreach (var i in _plan.Plots) if (_g.CanBuildGame(_hold.Kind, i.X, i.Z, i.Yaw).Ok) { fit = i; break; } if (fit == null) { yield return Press(Act.Menu); break; } _hold.Yaw = Mathf.Repeat((float)fit.Yaw, 360); _focus = Pos(fit.X, fit.Z); _dist = 14; yield return null; if (Screen(GameRoot.Ui, Pos(fit.X, fit.Z), out var put)) yield return Tap2(put); break; } case Todo.Tomorrow: case Todo.End: yield return Press(Act.SkipStep); break;
                    default: yield return null; break;
                }
            }
            Ui.RobotHeld.Clear(); Ui.RobotKey = KeyCode.None; Ui.RobotClick = false;
        }
        internal IEnumerator TutNight() { if (_phone) yield return Press(Act.Phone); if (_g.Phase == GamePhase.Preparing) _g.OpenDoors(); for (int k = 0; k < 6000 && _g.Phase == GamePhase.Open; k++) { if (_g.PendingDecision != null) _g.Decide(0); foreach (var q in _g.Guests.ToList()) if (!q.Arrived) _g.Arrived(q.Id); _g.Tick(.5); } yield return null; yield return null; if (_g.Phase == GamePhase.Closed) Tell(_g.StartNextDay()); yield return null; yield return null; }
        /// <summary>Does anything an owner can do, in any order.</summary>
        internal void TutMess(System.Random r)
        {
            if (_g.PendingDecision != null) _g.Decide(0); var own = _g.Plots.Where(p => p.Owned).ToList(); switch (r.Next(12))
            {
                case 0: _g.OrderGame(new[] { GameKind.Slot, GameKind.Roulette, GameKind.Blackjack }[r.Next(3)]); break; case 1: _g.OrderGood("stool-red"); break; case 2: case 3: if (own.Count > 0) { HoldEnd(); CardClose(); _g.Sell(own[r.Next(own.Count)].Id); PlaceSync(); } break; case 4: if (_g.Candidates.Count > 0) _g.Hire(_g.Candidates[r.Next(_g.Candidates.Count)].Id); break; case 5: if (_g.Staff.Count > 0) _g.Fire(_g.Staff[0].Id); break;
                case 6: ToggleWalk(); break; case 7: _phone = !_phone; break; case 8: _g.OpenDoors(); break; case 9: if (_walk && StoredGame() is string id && _g.HasArrived(_g.Plot(id))) { PhoneClose(); Carry(id); if (r.Next(2) == 0) OpenIt(); } break; case 10: foreach (var i in _plan.Plots) if (StoredGame() is string s && _g.CanPlace(s, i.X, i.Z, i.Yaw).Ok) { HoldEnd(); _g.Place(s, i.X, i.Z, i.Yaw); PlaceSync(); break; } break; default: if (_lesson != null && r.Next(3) == 0) Next(_lesson); break;
            }
        }
        internal void TutPoor() { for (int i = 0; i < 400 && _g.Finance.Cash >= 3500; i++) { var a = _g.OrderGame(_g.CanBuyGame(GameKind.Roulette).Ok ? GameKind.Roulette : _g.CanBuyGame(GameKind.Blackjack).Ok ? GameKind.Blackjack : GameKind.Slot); if (!a.Ok) break; _g.Sell(a.Id); } PlaceSync(); }
        internal IEnumerator TutCards() => Cards(); internal bool TutFamily => _fam != null; internal bool TutCardOpen => FamilyCard; internal double TutMinute => _g.Minute; internal string TutText => _lesson?.Text;
    }

    /// <summary>-robot "tutorial:1": the whole tutorial by keys and mouse; the same with saving and loading at every step; everything in the wrong order; without money; No, skip, end, start again, the switch in the settings and an old house.</summary>
    public static class TutorialTest
    {
        public static int Bad; private static readonly List<string> Way = new List<string>(); internal static void Note(string s) => Way.Add(s); internal static string Last() => string.Join(" ", Way.Skip(Way.Count - 14)); internal static void Fail(string s) { Bad++; Debug.LogError("SOAK TUTORIAL " + s); } private static void Check(bool ok, string s) { if (!ok) Fail(s); }
        private static OwnerMode O => (OwnerMode)GameRoot.Mode; private static string Kept => Saves.House.State.TryGetValue("tutorial", out var s) ? s : "";
        private static IEnumerator House(string name, bool old = false) { if (GameRoot.Mode is OwnerMode) { GameRoot.Go("MenuMode"); yield return null; } Way.Clear(); var h = Saves.NewHouse(name, "Normal", _mob); if (old) h.State["house"] = ManagerGame.New(OwnerMode.Floor(), new Casino.Core.SeededRng(4)).Save(); Saves.House = h; GameRoot.Go("OwnerMode"); yield return null; yield return null; yield return null; if (_mob != "quiet") { for (int i = 0; i < 5; i++) yield return null; yield return O.TutCards(); Check(old || O.TutFamily, "the family is not in the house"); } }
        private static IEnumerator Again() { string n = Saves.House.Name; Saves.Auto(Saves.House); GameRoot.Go("MenuMode"); yield return null; Saves.House = Saves.Houses.First(h => h.Name == n); GameRoot.Go("OwnerMode"); yield return null; yield return null; }
        private static string _mob = "quiet"; // "tutorial:full": in a house with the mob, as a new house is by itself
        public static IEnumerator Run(string arg)
        {
            _mob = arg == "full" || arg == "light" ? arg : "quiet"; OwnerMode.FamilyInTests = _mob != "quiet"; FamilyTest.Bad = 0; Bad = 0; int errors = 0; Application.LogCallback hear = (m, s, t) => { if (t == LogType.Exception) errors++; }; Application.logMessageReceived += hear; OwnerMode.TutorialInTests = true; Options.AskTutorial = true; OwnerTest.Tune();
            if (arg != "mess")
            {
            // 1 the whole way
            yield return House("Tut one"); Check(O.TutAsks, "no question in a new house"); yield return O.TapButton("Yes"); Check(O.TutAt == "Walk", "Yes does not start it: " + O.TutAt); decimal cash = O.Game.Finance.Cash; int from = Time.frameCount; double worst = 0; bool run = true; GameRoot.I.StartCoroutine(Watch(() => run, x => worst = Math.Max(worst, x)));
            yield return O.TutPlay(() => O.TutAt == "Goals"); double minute = O.TutMinute; for (int i = 0; i < 9000 && O.TutMinute < 60; i++) yield return null; minute = O.TutMinute; for (int i = 0; i < 900; i++) yield return null; Check(O.TutMinute == minute && minute < 62, "the clock runs while somebody reads: " + minute + " -> " + O.TutMinute); yield return O.TutPlay(() => O.TutAt == "Bill"); run = false; int frames = Time.frameCount - from;
            Check(O.Game.Phase == GamePhase.Open && O.Game.Plots.Any(p => p.Owned && !p.Stored) && O.Game.Staff.Any(m => m.Role == StaffRole.Dealer) && O.Game.OwnGoods.Count == 1, "the house is not what the tutorial teaches"); Check(!Way.Any(w => w.StartsWith("Bill/Bill")), "a bill on the first day"); Debug.Log($"SOAK TUTORIAL whole way in {frames / 30} s of play without reading, cash {cash} -> {O.Game.Finance.Cash}, goals paid {O.Game.Goals.Where(q => q.Done).Sum(q => q.Reward)}, longest picture {worst:0} ms of own work\nSOAK TUTORIAL way: {string.Join(" ", Way)}");
            double free = O.TutMinute; for (int i = 0; i < 90; i++) yield return null; Check(O.TutMinute > free, "the clock still waits after the first day's part"); yield return O.TutNight(); Way.Clear(); yield return O.TutPlay(() => false); Check(Kept == "done" && O.TutAt == "none", "not finished: " + O.TutAt + " " + Kept); Debug.Log("SOAK TUTORIAL next morning: " + string.Join(" ", Way)); yield return Again(); Check(!O.TutAsks && O.TutAt == "none", "asked again after the end");
            // 2 saved and loaded at every step
            yield return House("Tut two"); yield return O.TapButton("Yes"); int loads = 0; string at = O.TutAt; while (O.TutAt != "none" && Bad < 5) { if (O.TutAt == "Bill" && O.Game.Day == 1) yield return O.TutNight(); string now = O.TutAt; yield return Again(); loads++; Check(O.TutAt == now, "after loading " + O.TutAt + " instead of " + now); string here = O.TutAt; yield return O.TutPlay(() => O.TutAt != here); } Check(Kept == "done", "with loading not finished"); Debug.Log("SOAK TUTORIAL saved and loaded " + loads + " times");
            }
            // 3 the wrong order
            for (int n = 0; n < 12; n++) { var r = new System.Random(GameRoot.Seed * 100 + n); yield return House("Tut mess"); yield return O.TapButton("Yes"); for (int k = 0; k < 40 && O.TutAt != "none"; k++) { O.TutMess(r); for (int i = r.Next(8); i >= 0; i--) yield return null; if (r.Next(6) == 0) { int stop = Time.frameCount + r.Next(200); yield return O.TutPlay(() => Time.frameCount > stop); } } string mid = O.TutAt; Debug.Log("SOAK TUTORIAL mess " + n + " until " + mid + "/" + O.TutNow + ", picture " + Time.frameCount); yield return O.TutPlay(() => O.TutAt == "Bill"); if (O.TutAt == "Bill") { for (int d = 0; d < 3 && O.TutAt == "Bill"; d++) { yield return O.TutNight(); yield return O.TutPlay(() => O.TutAt == "Bill" && O.TutNow == "None"); } } bool asleep = O.TutAt == "Bill" && O.TutNow == "None" && O.Game.Day == 1 && !O.Game.Plots.Any(p => p.Owned && !p.Stored); /* no game stands, so no day and no bill: the last step waits unseen */ Check(O.TutAt == "none" || asleep, "wrong order " + n + ": ends at " + O.TutAt + "/" + O.TutNow + ", mess until " + mid); foreach (var h in Saves.Houses.Where(h => h.Name == "Tut mess" && h != Saves.House).ToList()) Saves.Delete(h); }
            // 4 no money
            yield return House("Tut poor"); O.TutPoor(); yield return O.TapButton("Yes"); yield return O.TutPlay(() => O.TutAt == "Good"); Check(O.TutAt == "Good" && Way.Any(w => w.EndsWith("Loan")), "no way out without money: " + string.Join(" ", Way)); Debug.Log("SOAK TUTORIAL poor: " + string.Join(" ", Way));
            // 5 no, later, skip, end, the switch, an old house
            yield return House("Tut no"); yield return O.TapButton("No"); Check(Kept == "no" && O.TutAt == "none", "No is not kept"); yield return Again(); Check(!O.TutAsks, "asked again after No"); PauseMenu.Show(); yield return null; yield return null; yield return O.TapButton("Start the tutorial"); Check(O.TutAt == "Walk" && !PauseMenu.IsOpen, "the menu does not start it"); int skips = 0; while (O.TutAt != "none" && O.TutAt != "Bill" && skips < 20) { Ui.RobotKey = Keys.Of(Act.SkipStep).Now[0]; yield return null; Ui.RobotKey = KeyCode.None; yield return null; skips++; } Check(O.TutAt == "Bill", "skipping stops at " + O.TutAt + " after " + skips); PauseMenu.Show(); yield return null; yield return null; yield return O.TapButton("End the tutorial"); Check(O.TutAt == "none" && Kept == "done", "the menu does not end it");
            yield return House("Tut end"); yield return O.TapButton("Yes"); Ui.RobotKey = Keys.Of(Act.Phone).Now[0]; yield return null; Ui.RobotKey = KeyCode.None; for (int i = 0; i < 10; i++) yield return null; yield return O.TapButton("End the tutorial"); Check(O.TutAt == "none", "the button does not end it"); Options.AskTutorial = false; yield return House("Tut never"); Check(!O.TutAsks, "asked though switched off"); Options.AskTutorial = true; yield return House("Tut old", true); Check(!O.TutAsks && O.TutorialLine == null, "an old house is asked");
            GameRoot.Go("MenuMode"); yield return null; foreach (var h in Saves.Houses.Where(h => h.Name.StartsWith("Tut ")).ToList()) Saves.Delete(h); OwnerMode.TutorialInTests = OwnerMode.FamilyInTests = false; Application.logMessageReceived -= hear; Bad += errors + FamilyTest.Bad; Debug.Log($"SOAK TUTORIAL finished, {errors} exceptions, {Bad} failures");
        }
        private static IEnumerator Watch(Func<bool> on, Action<double> worst) { for (int i = 0; i < 30; i++) yield return null; while (on()) { double t = OwnerTest.Work(); yield return null; worst(OwnerTest.Work() - t); } }
    }
}
