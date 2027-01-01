using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Casino.Mob;
using UnityEngine;
using MobPlace = Casino.Mob.Place;
using MobStage = Casino.Mob.Stage;

namespace Lbc
{
    /// <summary>
    /// The mob against the guest. Casino.Mob.GuestGame decides everything; this class tells it what happens on the floor and shows what it wants.
    /// Without a mob ("Quiet house", or as a guest in a friend's casino) every hook returns at once and the game is what it was before.
    /// Later parts have their places here: the campaign and the crew (mob.StartStory), playing as the mob (FamilyGame, owner mode), cat and mouse (CatAndMouse).
    /// </summary>
    public static partial class GuestMob
    {
        private static GuestGame _mob; private static Task _packing; private static string _text; private static float _packT, _look, _count; private static SaveSlot _slot; private static bool _hooked, _must, _held, _wasSeated; private static decimal _open; private static readonly Dictionary<Deed, double> _again = new Dictionary<Deed, double>(); private static GuestMode _mode;
        /// <summary>For tests: the mob plays along only when a test asks for it, and Clock 0 lets the test move the time.</summary>
        public static bool TestOn; public static float Clock = 1;
        /// <summary>My number. State is kept for each number; the host owns the object.</summary>
        public static int Me => Mayhem.Local;
        public static bool On => _mob != null;
        /// <summary>The game of the library, to change something. Waits for the saving thread, which reads the same object. To read only, use _mob: then nobody waits.</summary>
        public static GuestGame Mob { get { var t = _packing; if (t != null) { _packing = null; try { t.Wait(); } catch (Exception e) { Debug.LogError("FAILED mob save: " + e); } } return _mob; } }
        public static MobPlayer My => _mob.Player(Me);
        public static MobPlace Where => On ? My.Place : MobPlace.Floor;
        public static bool Hunted => On && _mob.HuntFor(Me) != null;

        // ---- begin and end

        /// <summary>Behind the loading picture: every function of the mob is made ready. The first call of each stopped the picture for up to 13 ms, because Mono translates a function when it is first used.</summary>
        public static System.Collections.IEnumerator Warm()
        {
            const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly; var w = System.Diagnostics.Stopwatch.StartNew(); double busy = 0; int n = 0; var types = new List<Type>(typeof(GuestGame).Assembly.GetTypes().Where(t => t.Name != "CatAndMouse" && !t.Name.StartsWith("Family"))); types.Add(typeof(GuestMob)); types.AddRange(typeof(GuestMob).GetNestedTypes(all)); types.Add(typeof(Lbc.Guards)); types.AddRange(typeof(Lbc.Guards).GetNestedTypes(all));
            foreach (var t in types)
            {
                if (t.ContainsGenericParameters || t.IsInterface) continue; w.Restart(); try { foreach (var m in t.GetMethods(all)) if (!m.IsAbstract && !m.ContainsGenericParameters && m.GetMethodBody() != null) { m.MethodHandle.GetFunctionPointer(); n++; } System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(t.TypeHandle); } catch (Exception e) { Debug.LogWarning("Mob, not made ready: " + t.Name + ", " + e.Message); } _warmed += w.Elapsed.TotalMilliseconds; if ((busy += w.Elapsed.TotalMilliseconds) > 20) { busy = 0; yield return null; }
            }
            // one thread of our own for saving, started here and kept: a thread started in the middle of a walk holds the picture up (25 ms measured, more on a busy processor)
            if (_writer == null) { _writer = new System.Threading.Thread(() => { while (true) { _go.WaitOne(); while (_jobs.TryDequeue(out var j)) j(); } }) { IsBackground = true, Name = "mob save" }; _writer.Start(); }
            var first = Aside(() => GuestGame.New(Session.Rng, HouseTemper.Normal, false).Save()); while (!first.IsCompleted) yield return null; if (first.IsFaulted) Debug.LogWarning("Mob, saving not made ready: " + first.Exception.Message);
            if (GameRoot.Testing) Debug.Log($"SOAK COST mob: {n} functions made ready while loading, {_warmed:0} ms");
        }
        private static double _warmed;

        public static void Enter(GuestMode mode)
        {
            _mode = mode; _slot = Session.Slot; _mob = null; _text = null; if (!_hooked) { _hooked = true; Session.RoundDone += Round; Saves.Saving += Keep; Saves.Loaded += s => { if (s == _slot && GameRoot.Mode is GuestMode && _mode != null) { Stop(false); _loading = true; Begin(); _loading = false; } }; Saves.NoWayBack.Add(() => !On ? "" : Hunted ? "Not while you are being chased" : My.Talk != null ? "Not in the middle of a conversation" : ""); Mayhem.Done += (p, s, n) => { if (On && p == Me && !Lbc.Guards.OnTable()) Did(Deed.Noise, 2.5); /* a guard who comes for it gives a warning instead */ }; Mayhem.ChairPulled += (p, s) => { if (On && p == Me) Did(Deed.Noise); }; Encounters.Suspicious += Trouble; PauseMenu.BagLines.Add(() => On ? ("In the car", Session.Money(My.Boot)) : ("", "")); }
            Begin();
        }
        private static bool _loading; private static bool Allowed => _slot != null && _slot.Mob != "quiet" && (!GameRoot.Testing && !WatchTest.On || TestOn);
        private static void Begin()
        {
            _mob = null; if (Remote) { if (_slot != null && (!GameRoot.Testing && !WatchTest.On || TestOn)) FarBegin(); return; } if (GameRoot.Mode is GuestMode || !_loading) BootHome(); if (!Allowed) return; MobClock.Enter(); try { if (_slot.State.TryGetValue("mob", out var s) && s.Length > 0) _mob = GuestGame.Load(s); } catch (Exception e) { Debug.LogError("The mob starts fresh: " + e.Message); _slot.State["mob_broken"] = _slot.State["mob"]; }
            if (_mob == null) _mob = GuestGame.New(Session.Rng, HouseTemper.Normal, _slot.OneLife); _mob.SetTemper(_slot.Mob == "light" ? HouseTemper.Light : HouseTemper.Normal);
            if (_mob.Players.All(p => p.Number != Me)) { _mob.AddPlayer(Me, Session.Player.Name, Session.Balance); _mob.Go(Me, MobPlace.Floor); }
            OnlyMe(); _mob.UseFloors(HouseRules.Built); _owned = -1; _down = null; _openT = 0; if (!_loading) HouseRules.Changed(); _mob.StandsOn(Me, Floors.Now);
            if (!_slot.State.ContainsKey("mob_told")) _card = Card.Intro; else _card = Card.None; _news = _mob.News.Count == 0 ? 0 : _mob.News[_mob.News.Count - 1].Number; _order = _mob.Orders.Count == 0 ? 0 : _mob.Orders[_mob.Orders.Count - 1].Number; _graves = _mob.Graves.Count; _look = 0; _wasSeated = false; _again.Clear(); Limit = decimal.MaxValue; _shuffle = null; _offer = Offer.None; _word = null; ClearBar(); Watchers(); SuitsAway(); StoryBegin(); _mob.Tick(.0001); MobClock.Lap("begin"); Pack(true); Keys.Ready(Act.Hat, Act.Journal);
        }
        /// <summary>The setting was changed while playing.</summary>
        public static void Change(string how) { if (Session.Slot == null || !(GameRoot.Mode is GuestMode)) return; if (Remote) { Hud.Toast("The host decides about the house", Pal.Gold); return; } Session.Slot.Mob = how; if (On) { Pack(true); Session.Slot.State["mob"] = _text; } Stop(); Begin(); Session.Save(); }
        public static void Exit() { Stop(); _mode = null; }
        /// <summary>keep: write the state down first. Not after an older save was loaded: its own state is already there, and the money in the car would come twice.</summary>
        private static void Stop(bool keep = true) { if (_line != null) { StoryEnd(); FarEnd(); _must = false; Unwatch(); Free(); _mob = null; Limit = decimal.MaxValue; _shuffle = null; return; } if (_mob == null) return; Mob.Stand(Me); if (keep) { Pack(true); if (_slot != null) _slot.State["mob"] = _text; } _must = false; NobodyHears(); StoryEnd(); Unwatch(); Free(); _mob = null; Limit = decimal.MaxValue; _shuffle = null; }

        // ---- saving: the text is written beside the game, a few times a minute; what moved money into the boot is written at once

        private static System.Threading.Thread _writer; private static readonly System.Threading.AutoResetEvent _go = new System.Threading.AutoResetEvent(false); private static readonly System.Collections.Concurrent.ConcurrentQueue<Action> _jobs = new System.Collections.Concurrent.ConcurrentQueue<Action>();
        /// <summary>Jobs for the saving thread, one after the other; none is lost and an error comes out where the task is waited for.</summary>
        private static Task Aside(Action what) { var done = new TaskCompletionSource<bool>(); _jobs.Enqueue(() => { try { what(); done.SetResult(true); } catch (Exception e) { done.SetException(e); } }); _go.Set(); return done.Task; }
        private static void Pack(bool now) { if (_line != null) return; if (now) { MobClock.Lap("rest"); _text = Mob.Save(); _must = false; MobClock.Lap("save now"); } else { var m = Mob; _packing = Aside(() => _text = m.Save()); } _packT = 0; }
        private static void Keep(SaveSlot s) { if (!On || s != _slot || _line != null) return; MobClock.Enter(); if (_must || _text == null || GameRoot.Quitting) Pack(true); s.State["mob"] = _text; StoryKeep(s); }

        // ---- money: the wallet leads. Rounds are booked by the wallet alone, everything else by Purse

        private static decimal Wallet => Math.Max(0, Purse.Balance);
        /// <summary>Lets the library do something and books what it did to the pocket, once.</summary>
        internal static T Do<T>(Func<GuestGame, T> what)
        {
            var m = Mob; decimal had = Wallet, boot = My.Boot; m.SetPocket(Me, had); PocketsIn(m); T r = what(m); if (_mob == null) return r; PocketsOut(m); decimal d = My.Pocket - had; bool car = My.Boot != boot; if (car) _must = true; /* wallet and car go into the same file */ if (d != 0) Purse.Move(d, "mob", _mode?.At != null); if (car && _must) Session.Save(); return r;
        }
        internal static Reply Say(Reply r) { if (r.Message.Length > 0) Hud.Toast(r.Message, r.Ok ? Pal.Cream : Pal.Gold, 5); return r; }
        /// <summary>For the tests: both books say the same.</summary>
        public static bool BooksEqual => !On || Remote || Mob.Player(Me).Pocket == Wallet;

        // ---- what the player does

        private static void Round(decimal staked, decimal returned, bool special)
        {
            if (!On || staked == 0 && returned == 0) return; MobClock.Enter(); var s = _mode?.At; if (s == null) { Mob.SetPocket(Me, Wallet); return; } var g = GameOf(s.Plot.kind); if (_sat != s.Plot.id) SitDown(s); decimal net = returned - staked;
            Mob.SetPocket(Me, Math.Max(0, Session.Balance - net)); Mob.Round(Me, new RoundSeen { Game = g, PlotId = s.Plot.id, Stake = staked, Returned = returned, OpeningBet = g == Game.Craps ? 0 : Math.Min(staked, _open), Count = g == Game.Blackjack ? _true : null, Odds = g == Game.Roulette ? _odds : null }); _odds = null; Mob.SetPocket(Me, Wallet); _most = Math.Max(_most, _open > 0 ? _open : staked); _open = 0; MobClock.Lap("round");
        }
        internal static Game GameOf(string kind) => kind switch { "blackjack" => Game.Blackjack, "ultimate" => Game.Ultimate, "baccarat" => Game.Baccarat, "craps" => Game.Craps, "moneywheel" => Game.MoneyWheel, "poker" => Game.Poker, "keno" => Game.Keno, "bingo" => Game.Bingo, "scoundrel" => Game.Scoundrel, "pazaak" => Game.Pazaak, "slot" => Game.Slot, "race" => Game.Race, "threecard" => Game.ThreeCard, "sicbo" => Game.SicBo, "paigow" => Game.PaiGow, "war" => Game.War, "faro" => Game.Faro, _ => Game.Roulette };
        private static string _sat = ""; private static decimal _most; private static double? _true;
        private static void SitDown(Station s) { _sat = s.Plot.id; _most = 0; _open = 0; Mob.Sit(Me, _sat, GameOf(s.Plot.kind), s is Games.Blackjack ? _true = Games.Blackjack.TrueNow(s) : _true = null); }
        /// <summary>A blackjack hand begins: the bet, the true count before the first card, and whether the counting helper is on.</summary>
        public static void Opening(decimal bet, double count, bool helper) { if (!On) return; _open = bet; _true = count; if (helper) Did(Deed.CountingAloud, 1, 4); }
        /// <summary>A guard has given a warning: the bar moves.</summary>
        internal static void Warned(double points, int number, bool last) { if (On) Do(m => { m.Warned(Me, points, number, last); return 0; }); }
        private static Odds? _odds;
        /// <summary>The bets of this spin, as they are. The house works out how far luck can go with them: five lucky numbers are a wild bet, not a clever one, and with the average of the game an honest player of numbers was pressed.</summary>
        public static List<Casino.Core.Roulette.RouletteBet> Wheel(List<Casino.Core.Roulette.RouletteBet> bets)
        {
            if (!On || bets.Count == 0) return bets; double n = Casino.Core.Roulette.RouletteWheel.PocketCount, sum = 0, square = 0, top = 0; for (int i = 0; i < n; i++) { var s = Casino.Core.Roulette.RouletteTable.Settle(bets, i); if (s.TotalStaked <= 0) return bets; double x = (double)(s.Net / s.TotalStaked); sum += x; square += x * x; top = Math.Max(top, x); } double mean = sum / n; _odds = new Odds(-mean, Math.Sqrt(Math.Max(.0001, square / n - mean * mean)), Math.Max(.01, top)); return bets;
        }
        /// <summary>Something the house may care about, not more often than every so many minutes.</summary>
        public static void Did(Deed d, double strength = 1, double every = .1) { if (!On) return; var m = _mob; if (_again.TryGetValue(d, out var t) && m.Minute >= t - every && m.Minute < t) return; _again[d] = m.Minute + every; int by = _didBy == 0 ? Me : _didBy; Do(g => { g.Do(by, d, strength); return 0; }); }
        private static void Trouble(Meet.Ev e) { if (!On) return; switch (e.Arg) { case "fight": Did(Deed.Fight); break; case "theft": case "cheat": case "trick": case "fence": Did(Deed.Theft, e.Arg == "theft" ? 1 : .6); break; case "questions": Did(Deed.Questions); break; case "bribe": Did(Deed.BribeRefused, .5); break; case "blackmail": case "threat": case "rude": case "bold": Did(Deed.Noise, .7); break; case "lie": Did(Deed.CaughtLying, .4); break; case "family": case "system": case "recognised": case "famous": Did(Deed.BadCompany, .6); break; case "honest": Did(Deed.GoodStory); break; } }

        // ---- every frame

        /// <summary>Before the mode does its part. True: the mob has the screen (a talk, another place), nothing else is drawn or played.</summary>
        public static bool Before(Ui ui, float dt)
        {
            if (!On) return false; MobClock.Frame(); bool busy = _mode.At != null && !_mode.At.CanLeave; try { Move(dt, busy); } catch (Exception e) { Broke(e); } MobClock.Lap("beat"); Away();
            if (_mob.Dark) ui.Rect(0, 0, ui.W, ui.H, new Color(0, 0, .02f, .9f)); bool mine = !busy && Screen(); if (mine && _mode.At != null) _mode.StandUp(); if (mine) { if (!_held) { _held = true; Hud.Quiet(); Free(true); } Hud.ShowMoney = !WholePage; string page = GameRoot.Testing ? "page " + TestPage : ""; Pages(ui, dt); MobClock.Lap(page); if (!On) { MobClock.Leave(); return true; } /* a button switched the mob off or left the casino */ if (!WholePage) Bar(ui, dt); MobClock.Lap("bar"); } else if (_held) { _held = false; _asked = ""; if (_mode.At == null) Free(false); } MobClock.Lap("rest"); MobClock.Leave(); return mine;
        }
        /// <summary>After the mode: the small bar, orders to answer, ways out.</summary>
        public static void After(Ui ui, float dt) { if (On && GameRoot.FreeCam == null) { MobClock.Enter(); FarUi(ui, dt); Bar(ui, dt); MobClock.Lap("bar"); Down(ui, dt); MobClock.Lap("down"); if (!WhisperUi(ui, dt) && _guard == null && (_down == null || _down.At < 1)) Floor(ui, dt); MobClock.Lap("floor"); } }
        private static void Free(bool mouse = false) { if (GameRoot.Testing) return; Cursor.lockState = mouse ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = mouse; }

        internal static int Errors; private static void Broke(Exception e) { Errors++; Debug.LogError("FAILED mob: " + e); }
        private const float Beat = .2f;
        private static void Move(float dt, bool busy)
        {
            Cameras(dt); MobClock.Lap("cameras"); var at = _mode.At; if (at != null && _sat != at.Plot.id) SitDown(at); else if (at == null && _sat != "") { _sat = ""; Limit = decimal.MaxValue; _shuffle = null; Do(m => { m.Stand(Me); return 0; }); } MobClock.Lap("sit"); if (at != null && _open == 0 && at.Risk > 0) _open = at.Risk;
            if (Remote) { FarBeat(dt, busy); return; }
            // running: a guard has to see it and comes over, see Guards.cs
            if ((_look -= dt) > 0 || _packing != null && !_packing.IsCompleted) return; if (_packing != null) _ = Mob; _look = Beat; Visitors(); var pos = _mode.Place; bool floor = Where == MobPlace.Floor; if (floor) { int near = 0; foreach (var p in Person.All) if (p.Go != null) { var q = p.T.position - pos; if (q.x * q.x + q.z * q.z < 9) near++; } _crowd = Mathf.Lerp(_crowd, Mathf.Clamp01((near - 1) / 9f), .3f); var zone = World.ZoneAt(pos); float light = Light(zone?.id is string at_ && at_.Length > 3 && at_[2] == '_' ? at_.Substring(3) : zone?.id) * Mathf.Min(1.1f, at != null ? 1 : _mode.Me.Seen); MobClock.Lap("crowd and light"); Mob.Move(Me, pos.x, pos.z, Mathf.Clamp01(light), _crowd); Watch(pos, busy); StoryEyes(); MobClock.Lap("watchers"); }
            if (Clock > 0 && (_visitors.Count > 0 || !PauseMenu.IsOpen && _card == Card.None)) Pass(Beat / 60 * Clock); if ((_packT += Beat) > 30 && !busy) Pack(false);
        }
        /// <summary>Minutes go by, then what the house wants is done.</summary>
        public static void Pass(double minutes) { Do(m => { m.Tick(minutes); return 0; }); MobClock.Lap("minutes"); Orders(); MobClock.Lap("orders"); }
        private static float _crowd; private static float Light(string zone) => zone switch { "foyer" => .95f, "pit" => .85f, "cage" => .85f, "poker" => .7f, "slots" => .65f, "lounge" => .6f, "corridor" => .6f, "bar" => .5f, "cantina" => .45f, "den" => .3f, _ => .7f };
    }
}
