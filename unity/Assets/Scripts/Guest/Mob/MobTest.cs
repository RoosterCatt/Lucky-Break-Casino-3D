using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Casino.Mob;
using UnityEngine;
using MobPlace = Casino.Mob.Place;
using MobStage = Casino.Mob.Stage;

namespace Lbc
{
    /// <summary>-robot "mob:honest-10" evenings of an ordinary player; "mob:cheat-8" wins far too much until something ends; "mob:save" in the middle of a hunt; "mob:quiet".</summary>
    public static partial class MobTest
    {
        public static int Bad; private static decimal _start, _booked, _purse; private static int _uneven; private static GuestMode G => (GuestMode)GameRoot.Mode;
        private static void Check(bool ok, string what) { if (!ok) { Bad++; Debug.LogError("SOAK MOB WRONG: " + what); } }
        private static void Booked(decimal a, decimal b, bool c) { _booked += b - a; if (GuestMob.On && !GuestMob.BooksEqual) _uneven++; }
        private static void Audit(string when) { decimal off = Session.Balance - Session.Debt - (_start + _booked + GuestMob.TestAdded + Purse.Total - _purse); Check(Math.Abs(off) < .000001m, when + ": wallet off by " + off); if (GuestMob.On) Check(GuestMob.BooksEqual && _uneven == 0, when + $": books differ, {_uneven} rounds, pocket {GuestMob.My.Pocket} wallet {Session.Balance}"); }
        public static IEnumerator Run(string what)
        {
            if (Session.Slot == null) Session.Choose(1); Bad = 0; _booked = 0; GuestMob.TestAdded = 0; _uneven = 0; int errors = GuestMob.Errors; var part = what.Split('-'); int n = part.Length > 1 ? int.Parse(part[1]) : 1; Session.RoundDone += Booked; Session.Slot.State.Remove("mob"); Session.Slot.State["mob_told"] = "1"; if (Session.Balance < 5000) Session.Wallet.ApplyRound(0, 5000 - Session.Balance); GuestMob.TestOn = part[0] != "quiet"; GameRoot.Go("GuestMode"); _start = Session.Balance - Session.Debt; _purse = Purse.Total; yield return null; IEnumerator run = part[0] == "honest" ? Honest(n) : part[0] == "cheat" ? Cheat(n) : part[0] == "save" ? Save() : part[0] == "pages" ? Pages(n) : part[0] == "old" ? Old() : part[0] == "lucky" ? Lucky(n) : part[0] == "story" ? Story(n) : Quiet(); while (run.MoveNext()) yield return run.Current;
            if (GuestMob.On) Debug.Log("SOAK MOB orders: " + string.Join(", ", Enum.GetNames(typeof(OrderKind)).Select((k, i) => k + " " + GuestMob.Came[i]))); Audit("end of " + what); foreach (string l in MobClock.Report().Split('\n')) Debug.Log(l); Debug.Log(Crowd.Cost()); Check(GuestMob.Errors == errors, (GuestMob.Errors - errors) + " errors"); Session.RoundDone -= Booked; Station.Fast = false; GuestMob.Clock = 1; Time.captureDeltaTime = 1 / 30f; if (G.At != null) G.StandUp(); GuestMob.TestOn = false; Session.Slot.State.Remove("mob"); Session.Slot.Mob = "full"; GameRoot.Go("GuestMode"); Debug.Log($"SOAK MOB {what}: {Bad} wrong");
        }
        private static IEnumerator Until(Func<bool> done, float seconds) { for (float t = 0; t < seconds && !done(); t += Time.captureDeltaTime) yield return null; }

        private static IEnumerator Honest(int evenings)
        {
            GuestMob.Clock = 0; Station.Fast = true; Time.captureDeltaTime = .1f; string[] tables = { "roulette-1", "blackjack-1", "baccarat-1", "craps-1", "slot-1", "ultimate-1" }; var most = new List<string>(); int high = 0, rounds = 0; var watch = new System.Diagnostics.Stopwatch(); watch.Start();
            for (int e = 0; e < evenings; e++)
            {
                var top = MobStage.Nobody; double peak = 0; decimal began = Session.Balance, staked = 0; Action<decimal, decimal, bool> add = (a, b, c) => staked += a; Session.RoundDone += add; for (int k = 0; k < 4; k++)
                {
                    var s = GameRoot.Stations.FirstOrDefault(x => x.Plot.id == tables[(e + k) % tables.Length]) ?? GameRoot.Stations.First(x => x.Plot.kind == tables[(e + k) % tables.Length].Split('-')[0]); G.StandUp(); G.SitAt(s); for (int r = 0; r < 45 && GuestMob.Where == MobPlace.Floor; r++)
                    {
                        if (Session.Balance < 200 && s.CanLeave) { Session.Wallet.ApplyRound(0, 3000); _start += 3000; GuestMob.Mob.SetPocket(GuestMob.Me, Session.Balance); } int was = s.Rounds; for (int i = 0; i < 900 && s.Rounds == was; i++) { if (!s.Busy) s.AutoPlay(); yield return null; if (GuestMob.My.Talk != null && s.CanLeave) break; } rounds++; GuestMob.Pass(1); var st = GuestMob.Mob.StageOf(GuestMob.Me); if (st > top) top = st; peak = Math.Max(peak, GuestMob.Mob.Danger(GuestMob.Me)); for (int i = 0; i < 400 && !s.CanLeave; i++) { if (!s.Busy) s.AutoPlay(); yield return null; } while (GuestMob.My.Talk != null) { GuestMob.TestAnswer(true); yield return null; }
                    }
                    Audit("evening " + (e + 1)); if (GuestMob.Where != MobPlace.Floor) break;
                }
                Session.RoundDone -= add; most.Add($"{top} {peak:0} (staked {staked:0}, {(Session.Balance - began):+0;-0})"); if (top >= MobStage.Watched) high++; G.StandUp(); GuestMob.TestHome(); Audit("home " + (e + 1)); yield return null;
            }
            Debug.Log($"SOAK MOB HONEST {evenings} evenings, {rounds} rounds, {watch.Elapsed.TotalSeconds:0} s: stage 3 or more in {high}; " + string.Join("; ", most));
        }

        private static void Fill() { if (Session.Balance >= 2000) return; Session.Wallet.ApplyRound(0, 5000); _start += 5000; GuestMob.Mob.SetPocket(GuestMob.Me, Purse.Balance); }
        private static IEnumerator Win()
        {
            var s = GameRoot.Stations.First(x => x.Plot.kind == "roulette"); G.StandUp(); G.SitAt(s); for (int i = 0; i < 240 && !GuestMob.Hunted; i++) { /* luck and money alone may stop at 76, by design: then something rude has to help */ if (i >= 100 && i % 10 == 0) { if (i == 100) Debug.Log($"SOAK MOB WIN: bar {GuestMob.Mob.Danger(GuestMob.Me):0.0} after 100 rounds, {GuestMob.Mob.StageOf(GuestMob.Me)}"); GuestMob.Do(m => { m.Do(GuestMob.Me, Deed.Fight); return 0; }); } Fill(); Session.Round(100, i % 2 == 0 ? 3600 : 0); GuestMob.Pass(.4); yield return null; for (int k = 0; k < 60 && GuestMob.My.Talk != null; k++) { GuestMob.TestAnswer(false); yield return null; } if (GuestMob.Hunted) yield break; if (GuestMob.Where != MobPlace.Floor) { GuestMob.TestHome(); G.StandUp(); G.SitAt(s); } }
        }
        private static IEnumerator Cheat(int evenings)
        {
            int hunts = 0, caught = 0, free = 0, lost = 0; var ends = new List<string>(); GuestMob.Clock = 1; for (int e = 0; e < evenings; e++)
            {
                Encounters.SetLevel(0); var w = Win(); while (w.MoveNext()) yield return null; if (!GuestMob.Hunted) { ends.Add("no hunt (" + GuestMob.Where + ")"); GuestMob.TestHome(); continue; } hunts++; G.StandUp(); int graves = GuestMob.Mob.Graves.Count, was = GuestMob.My.TimesCaught, esc = GuestMob.My.Escapes; bool run = e % 2 == 1; float t = 0, near = 99; string how = "";
                if (!run) { G.StandBefore(GameRoot.Stations.First(x => x.Plot.kind == "roulette")); while (t < 150 && GuestMob.Hunted) { t += Time.captureDeltaTime; near = Mathf.Min(near, GuestMob.Nearest); yield return null; } }
                else
                {
                    var goal = GuestMob.Spots[e % 4 == 1 ? "laundry" : "side_door"]; var way = World.Path(G.Place, goal); Check(way != null, "no way to the exit"); int at = 0; while (way != null && at < way.Count && GuestMob.Hunted && t < 90) { t += Time.captureDeltaTime; var to = way[at] - G.Place; to.y = 0; if (to.magnitude < .3f) { at++; continue; } G.PutAt(G.Place + to.normalized * 2.4f * Time.captureDeltaTime, Quaternion.LookRotation(to).eulerAngles.y); near = Mathf.Min(near, GuestMob.Nearest); yield return null; } if (GuestMob.Hunted) GuestMob.Try(e % 4 == 1 ? "laundry" : "side_door");
                }
                yield return null; if (GuestMob.My.Talk != null || GuestMob.Mob.Graves.Count > graves) { caught++; how = "caught by " + (GuestMob.My.Talk?.Speaker ?? "?"); int turn = 0; while (GuestMob.My.Talk != null && turn++ < 60) { GuestMob.TestAnswer(false); if (turn % 4 == 0) Audit("talk"); yield return null; } Check(GuestMob.My.Talk == null, "the talk does not end"); how += " -> " + GuestMob.Where + (GuestMob.Mob.Graves.Count > graves ? ", BURIED" : ""); } else if (!GuestMob.Hunted) { if (GuestMob.Where == MobPlace.CarPark) free++; else lost++; how = "got away: " + GuestMob.Where; } else how = "still hunted";
                ends.Add($"{(run ? "ran" : "stood")} {t:0} s, nearest {near:0.0} m, {how}"); Audit("evening " + (e + 1)); if (GuestMob.Hunted) GuestMob.Pass(5); while (GuestMob.My.Talk != null) { GuestMob.TestAnswer(false); yield return null; } GuestMob.TestHome(); Audit("home"); for (int i = 0; i < 10; i++) yield return null;
            }
            Check(hunts > 0, "never hunted"); Debug.Log($"SOAK MOB CHEAT {evenings} evenings: {hunts} hunts, caught {caught}, got out {free}, lost them {lost}, headstones {GuestMob.Mob.Graves.Count}; " + string.Join(" | ", ends));
        }
        private static IEnumerator Save()
        {
            Encounters.SetLevel(0); GuestMob.Clock = 1; var w = Win(); while (w.MoveNext()) yield return null; Check(GuestMob.Hunted, "not hunted before saving"); G.StandUp(); for (int i = 0; i < 60; i++) yield return null; Check(GuestMob.Suits == 2, "suits before: " + GuestMob.Suits); double d = GuestMob.Mob.Danger(GuestMob.Me); decimal boot = GuestMob.My.Boot, money = Session.Balance; int eyes = GuestMob.Mob.Observers.Count; Check(Saves.WhyNoWayBack(Session.Slot).Contains("chased"), "loading is allowed in a hunt: " + Saves.WhyNoWayBack(Session.Slot)); GameRoot.Go("MenuMode"); yield return null; Check(!GuestMob.On, "still on in the menu"); SaveFile.Flush(); var f = SaveFile.Read(Session.Slot.PathOf("auto")); var back = new SaveSlot { Kind = "guest", Id = Session.Slot.Id }; back.Unpack(f); Check(back.State.TryGetValue("mob", out var text) && text == Session.Slot.State["mob"], "the file on the disk differs"); Session.Slot.State["mob"] = text ?? ""; GameRoot.Go("GuestMode"); for (int i = 0; i < 24; i++) yield return null;
            Check(GuestMob.Hunted, "the hunt is gone after loading"); Check(Math.Abs(GuestMob.Mob.Danger(GuestMob.Me) - d) < 4, $"danger {d:0.0} became {GuestMob.Mob.Danger(GuestMob.Me):0.0}"); Check(GuestMob.My.Boot == boot && Session.Balance == money, "money changed"); Check(GuestMob.Suits == 2, "suits after: " + GuestMob.Suits); Check(GuestMob.Mob.Observers.Count == eyes, $"eyes {eyes} became {GuestMob.Mob.Observers.Count}"); float t = 0; while (GuestMob.Hunted && t < 150) { t += Time.captureDeltaTime; yield return null; } Check(!GuestMob.Hunted, "the hunt never ends after loading"); Debug.Log($"SOAK MOB SAVE: hunt goes on after loading, {text?.Length / 1024} KB, ended after {t:0} s: {GuestMob.Where}"); while (GuestMob.My.Talk != null) { GuestMob.TestAnswer(false); yield return null; } GuestMob.TestHome();
        }
        private static IEnumerator Quiet() { Check(!GuestMob.On, "the mob is there"); for (int i = 0; i < 300; i++) yield return null; Check(!Session.Slot.State.ContainsKey("mob") && GuestMob.Limit == decimal.MaxValue && GameObject.Find("Mob") == null, "something of the mob is there"); }
    }

    public static partial class GuestMob
    {
        internal static void TestAnswer(bool polite) { var l = Mob.Answers(Me); if (l.Count == 0) { Broke(new Exception("no answers: " + My.Talk.ScriptId + "/" + My.Talk.NodeId)); return; } var a = polite ? l[0] : l[UnityEngine.Random.Range(0, l.Count)]; Do(m => m.Answer(Me, a.Index)); Orders(); }
        /// <summary>Ends the evening from anywhere and takes everything out of the boot.</summary>
        internal static void TestHome() { /* running off in the middle of a talk begins the next hunt */ for (int i = 0; i < 5 && Hunted; i++) { Pass(5); for (int k = 0; k < 60 && My.Talk != null; k++) TestAnswer(false); } if (Hunted) { Broke(new Exception("still hunted at home time")); } _card = Card.None; if (My.Talk != null) return; if (!My.Gone) { if (Where != MobPlace.CarPark) Do(m => m.Go(Me, MobPlace.CarPark)); Do(m => m.Go(Me, MobPlace.Car)); while (My.Talk != null) TestAnswer(true); if (!My.Gone) Do(m => m.DriveHome(Me)); } Next(); while (My.Talk != null) TestAnswer(true); _card = Card.None; Do(m => m.Go(Me, MobPlace.Car)); decimal b = Math.Floor(My.Boot); if (b > 0) Do(m => m.FromBoot(Me, b)); Do(m => m.Go(Me, MobPlace.CarPark)); Do(m => m.Go(Me, MobPlace.Floor)); while (My.Talk != null) TestAnswer(true); _look = 0; }
        /// <summary>For pictures: mode:GuestMode:mob-hunt and so on.</summary>
        public static void Demo(string what)
        {
            if (what == "off") { Change("quiet"); return; }
            if (Session.Balance < 5000) { Session.Wallet.ApplyRound(0, 5000); TestAdded += 5000; } Stop(); Session.Slot.State.Remove("mob"); Session.Slot.State["mob_told"] = "1"; if (what == "intro") Session.Slot.State.Remove("mob_told"); TestOn = true; Begin(); Encounters.SetLevel(0); var s = GameRoot.Stations.First(x => x.Plot.kind == "roulette"); void Win(MobStage to) { _mode.SitAt(s); _look = 0; Move(.01f, false); for (int i = 0; i < 90 && Mob.StageOf(Me) < to; i++) { if (Session.Balance < 1000) { Session.Wallet.ApplyRound(0, 5000); TestAdded += 5000; Mob.SetPocket(Me, Wallet); } Session.Round(100, i % 3 == 0 ? 3600 : 0); Pass(.4); if (My.Talk != null) TestAnswer(true); } }
            if (DemoActs(what) || DemoStory(what)) return; switch (what)
            {
                case "bar": Win(MobStage.Watched); break;
                case "dinner": Win(MobStage.Pressed); break;
                case "hunt": Win(MobStage.Hunted); _mode.StandUp(); _mode.PutAt(new Vector3(0, 0, -21.5f), 0); _look = 0; Move(.01f, false); Orders(); for (int i = 0; i < _suits.Count; i++) { _suits[i].M.P.Stop(); _suits[i].M.P.T.position = new Vector3(-1.1f + i * 1.9f, 0, -15.6f - i * .5f); } break;
                case "talk": Win(MobStage.Hunted); _mode.StandUp(); Do(m => { m.Caught(Me); return 0; }); Orders(); break;
                case "stone": Win(MobStage.Hunted); _mode.StandUp(); for (int n = 0; n < 400 && Mob.Graves.Count == 0; n++) { if (My.Talk != null) TestAnswer(false); else if (Hunted) { Do(m => { m.Caught(Me); return 0; }); Orders(); } else { TestHome(); Win(MobStage.Hunted); _mode.StandUp(); } } _card = Card.Stone; _stone = 6; break;
                case "word": _word = _eyes.First(w => w.O.Kind == EyeKind.PitBoss); _mode.PutAt(Crowd.Beside(_word.P.T.position, 0, 1.5f, _word.M) ?? _word.P.T.position, 0); _mode.LookAt(_word.P.HeadAt); break;
                case "journal": Win(MobStage.Pressed); _mode.StandUp(); _card = Card.Journal; break;
                case "car": case "wash": case "park": case "kitchen": Do(m => m.Go(Me, MobPlace.CarPark)); Do(m => m.Go(Me, MobPlace.Car)); foreach (var part in new[] { Part.Hat, Part.Beard, Part.Glasses, Part.Clothes }) { var it = Disguises.All.First(d => d.Part == part && d.Price > 0 && d.Id != "glasses_wire"); Do(m => m.Buy(Me, it.Id)); } Do(m => m.ToBoot(Me, 500)); var bag = My.Wardrobe.Where(i => i != "own_clothes").Take(3).ToList(); Do(m => m.Dress(Me, new List<string> { "own_clothes" }.Concat(bag.Take(0)).ToList())); if (what == "car") { Do(m => m.Dress(Me, new[] { Part.Hat, Part.Beard, Part.Glasses, Part.Clothes }.Select(p => My.Wardrobe.Last(i => Disguises.Item(i).Part == p)).ToList())); _part = Part.Hat; } else { Do(m => m.Pack(Me, bag)); Do(m => m.Go(Me, MobPlace.CarPark)); if (what != "park") { Do(m => m.Go(Me, MobPlace.Floor)); Do(m => m.Go(Me, what == "wash" ? MobPlace.Washroom : MobPlace.Kitchen)); _part = Part.Glasses; } } break;
            }
        }
    }
}
