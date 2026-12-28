using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using Casino.Mob;
using Casino.Net;
using UnityEngine;
using MobPlace = Casino.Mob.Place;

namespace Lbc
{
    /// <summary>Shared money in the rare cases, with two or three players: artifacts\dbg\rel\q.sh gaps 14 -Net "host,gaps:three;join,gaps:three;late,gaps:three" (three, own, hold: two or three players; page: two;
    /// kill: "late,gaps:killjoin;host,gaps:killjoin;join,gaps:killjoin" and killhost, late opens the save of the dead one). What a player must have is written down here from what the test itself
    /// did (put in, bet, borrowed, bought, paid), not read from the books of the game.</summary>
    public static partial class NetTest
    {
        private static int _crew; private static decimal _must, _gone, _all; /* my wallet and boot as they must be; chips of mine that guards took; all the money of the team at the start */
        private static readonly Dictionary<string, HashSet<int>> _here = new Dictionary<string, HashSet<int>>(); private static readonly Dictionary<string, Dictionary<int, decimal>> _says = new Dictionary<string, Dictionary<int, decimal>>(); private static readonly HashSet<string> _past = new HashSet<string>();
        private static string Num(decimal d) => d.ToString(CultureInfo.InvariantCulture); private static decimal Num(string s) => decimal.Parse(s, NumberStyles.Number, CultureInfo.InvariantCulture); private static int Mine => Friends.Me.Id;
        private static decimal Rich => Session.Balance + (GuestMob.On ? GuestMob.My.Boot : 0);
        private static void Ear(int who, string t)
        {
            if (who == Mine || t.Length < 2 || t[0] != '@') return; var f = t.Split('|'); string word = f[0].Substring(1); if (!_here.TryGetValue(word, out var h)) _here[word] = h = new HashSet<int>(); bool known = !h.Add(who); if (f.Length > 1) { if (!_says.TryGetValue(word, out var d)) _says[word] = d = new Dictionary<int, decimal>(); d[who] = Num(f[1]); } if (known && _past.Contains(word) && f.Length < 3) Friends.Me.Chat("@" + word + "|" + (_says[word].TryGetValue(Mine, out var m) ? Num(m) : "0") + "|again");
        }
        /// <summary>Goes on when everybody has come to this place; a number can be brought along.</summary>
        private static IEnumerator All(string word, decimal n = 0, float most = 150)
        {
            if (!_says.TryGetValue(word, out var d)) _says[word] = d = new Dictionary<int, decimal>(); d[Mine] = n; int Came() => _here.TryGetValue(word, out var h) ? h.Count : 0; double t = Now + most, again = 0; do { if (Now > again && Friends.On && Friends.Me.State == ClientState.In) { again = Now + 2; Friends.Me.Chat("@" + word + "|" + Num(n)); } if (_polite) Reply_(); yield return null; } while (Now < t && Friends.On && Came() < _crew - 1); if (Came() < _crew - 1) Bad($"only {Came() + 1} of {_crew} came to: {word}"); _past.Add(word);
        }
        private static IEnumerator Turn(int who, string word, IEnumerator what) { if (Mine == who) yield return what; yield return All(word); }
        /// <summary>My wallet is what it must be, and all the money of everybody and the pot together is what was there at the start and what the rounds, shops and guards made of it.</summary>
        private static IEnumerator Even(string at)
        {
            yield return Rest(1.5f); Check(Rich == _must, $"{at}: I must own {_must}, I own {Rich} (wallet {Session.Balance}, car {Rich - Session.Balance}, carry {TeamPot.Hand}, my part {TeamPot.Mine})"); decimal mine = Rich - _made; yield return All(at + " sum", mine); if (!Friends.Hosting) { yield return All(at + " counted"); yield break; }
            var p = TeamPot.Desk.Pot; decimal sum = 0; double t = Now; do { sum = _says[at + " sum"].Values.Sum() + p.Worth + p.Bets.Sum(b => b.Claims.Sum(c => c.Stake)); yield return null; } while (sum != _all && Now < t + 5); Check(sum == _all, $"{at}: all the money of {_crew} players {sum}, must be {_all}; pot {p.Worth}, free {p.Free}, members {p.Members.Count}"); Check(p.Balanced && TeamPot.Desk.Wrong == 0, "the books of the pot are right"); yield return All(at + " counted");
        }
        private static decimal _made; /* what rounds, shops, loans and guards made for me or took from me, also of chips of the team */
        private static void Extern(decimal d, string why) { _must += d; _made += d; Note($"must own {d:+0.##;-0.##} more: {why}"); }

        private static IEnumerator Gaps(string what, bool host, int port)
        {
            GuestMob.TestOn = true; if (what.StartsWith("kill") && _role == "late") { yield return Reader(what); yield break; } _crew = what == "three" ? 3 : 2; decimal[] first = what == "three" ? new[] { 6000m, 5000m, 3333.33m } : new[] { 6000m, 6000m, 6000m }; int who = host ? 0 : _role == "join" ? 1 : 2; Session.Wallet.ApplyRound(0, 1); Purse.Give(Session.Wallet, first[who] - Session.Balance); _must = first[who]; _all = first.Take(_crew).Sum(); _made = 0;
            if (host) { string no = Friends.Open("Ruby", 5, "secret", port, IPAddress.Loopback); if (no != null) { Bad(no); yield break; } } else { yield return Rest(who * 5); Friends.Join("127.0.0.1", port, "secret", who == 1 ? "Vance" : "Mimi", who == 1 ? 0 : 3); } yield return Until(() => GuestMob.On, 60, "in the house"); if (!GuestMob.On) yield break; GuestMob.NoCard(); Friends.Me.Chatted += Ear; if (host) { Encounters.SetLevel(0); GuestMob.Clock = 6; } yield return Until(() => Friends.Me.Players.Count == _crew, 90, _crew + " players are here"); yield return Rest(2);
            Session.RoundDone += (a, b, c) => { _farRounds++; _made += b - a; if (!TeamPot.In) _must += b - a; }; yield return All("begin"); yield return Even("begin"); if (host) TeamPot.Switch(true); yield return Until(() => TeamPot.Page.On, 20, "it is on");
            switch (what) { case "three": yield return Three(host); break; case "own": yield return OwnOnly(host); break; case "hold": yield return Hold(host); break; case "lift": if (host) TeamPot.Switch(false); yield return Rest(2); yield return InLift(host); break; case "exit": yield return Exit_(host); break; case "page": yield return PageKeys(host); break; case "roll": yield return Roll(host); break; case string k when k.StartsWith("kill"): yield return Kill(host, k.StartsWith("killhost"), k.EndsWith("round"), k.EndsWith("busy")); yield break; default: Bad("no such part: " + what); break; }
            if (!host) { yield return Rest(2); decimal boot = GuestMob.On ? GuestMob.My.Boot : 0, had = Session.Balance; Friends.Stop(); GameRoot.Go("MenuMode"); yield return Rest(1); Check(Session.Balance == had + boot && Session.Balance == _must, $"home with {Session.Balance}, must be {_must}"); } else { yield return Until(() => Friends.Me.Players.Count == 1, 90, "the friends are gone"); Friends.Stop(); GameRoot.Go("MenuMode"); yield return Rest(1); decimal boot = Rich - Session.Balance; Check(Rich == _must || Session.Balance <= _must, $"home with {Session.Balance}, must be {_must} with the car"); }
        }

        // ---- what everybody does

        /// <summary>Somebody talks to me: a question ends by itself, a talk at the table in the back room has to be answered. Longer than 40 seconds is a mistake.</summary>
        private static IEnumerator Free_(string at)
        {
            double t = Now; bool shot = false; while (TeamPot.Wait.StartsWith("Somebody") && Now < t + 90) { if (!shot && Now > t + 3) { shot = true; Lifts(at + ", held"); Note("held by: " + Encounters.TestHeld + ", guard asks " + GuestMob.GuardWaits); yield return Picture("held_" + at.Replace(' ', '_') + "_" + _role); } if (GuestMob.My.Talk != null) { decimal had = Session.Balance; yield return TalkAway(); Extern(Session.Balance - had, "a talk"); t = Now; } yield return null; }
            Check(Now - t < 40, $"{at}: free again after {Now - t:0.0} s");
        }
        private static IEnumerator Put_(decimal amount) { yield return Free_("before the pot"); yield return Until(() => TeamPot.Page.On && TeamPot.Wait == "" && !TeamPot.Leaving, 40, "I can put money in"); decimal had = Session.Balance; Check(TeamPot.Join(amount), $"put in {amount} of {had}"); _must -= amount; yield return Until(() => TeamPot.In && TeamPot.Hand > 0 && TeamPot.Settled, 10, "I carry chips"); }
        /// <summary>One number at the roulette table, the same bet for some rounds. What a round pays is worked out here: the bet on the first five numbers gives 7 times the bet or nothing.</summary>
        private static IEnumerator Spins(decimal stake, int rounds, Action onRoll = null)
        {
            var s = Table("roulette"); yield return Chair_(s); string id = s.Plot.id; int r0 = _farRounds; double next = 0; int shown = int.MaxValue; decimal staked = 0, back = 0; bool rolled = false; Action<decimal, decimal, bool> note = (a, b, c) => { staked += a; back += b; if (a != stake || b != 0 && b != stake * 7) Bad($"a round of {stake} was booked as {a} -> {b}"); }; Session.RoundDone += note; decimal chips = TeamPot.Hand, own = Session.Balance; bool team = TeamPot.In;
            for (double t = Now + 240; Now < t && _farRounds < r0 + rounds;) { var me = s.Net?.MySeat; if (Friends.Me.State == ClientState.In && (Guest.At != s || me == null)) { if (s.Rounds > shown) { /* the ball has fallen and the chips are paid on this screen; only the booking is still on its way: whoever waited to talk may begin */ Note($"got up after the ball, talk {GuestMob.My.Talk != null}, before the booking"); yield return Until(() => _farRounds >= r0 + rounds, 15, "the round is booked all the same"); break; } Bad($"lost the chair at {id}: I sit at {Guest.At?.Plot.id ?? "nothing"}, seat {me != null}, busy {s.Busy}, phase {s.Net?.State?.Phase}, rounds shown {s.Rounds} of {shown}, place {GuestMob.Where}, talk {GuestMob.My.Talk != null}, page {GuestMob.TestPage}, guard {GuestMob.GuardWaits}, hunted {GuestMob.Hunted}; got up by {GuestMode.UpBy}"); break; } if (Friends.Me.State == ClientState.In && s.Net.State != null && !s.Busy && s.Net.State.Phase <= TablePhase.Betting && me.Bets.Count == 0 && Now > next) { next = Now + 2; shown = s.Rounds; Friends.Me.Bet(id, 7, 0, stake); Friends.Me.ReadyUp(id); } if (!rolled && s.Busy && onRoll != null) { rolled = true; onRoll(); } yield return null; }
            Session.RoundDone -= note; Check(_farRounds == r0 + rounds, $"{_farRounds - r0} of {rounds} rounds of {stake}, {staked} -> {back}"); if (onRoll == null) Check(team ? Session.Balance == own : TeamPot.Hand == 0 && Session.Balance == own + back - staked, $"{(team ? "chips of the team" : "own money")}: hand {chips} -> {TeamPot.Hand}, wallet {own} -> {Session.Balance}"); yield return GetUp(); yield return Rest(1);
        }
        /// <summary>Whoever comes at the same moment as somebody else is sent away, as in the game, and tries again.</summary>
        private static IEnumerator Chair_(Station s) { yield return Rest(Mine * 1.5f); for (int i = 0; i < 8 && !(Guest.At == s && s.Net?.MySeat != null); i++) { Guest.StandBefore(s); yield return Rest(.5f); Guest.SitAt(s, 0); double t = Now + 5; while (Now < t && Guest.At == s && s.Net?.MySeat == null) yield return null; } Check(Guest.At == s && s.Net?.MySeat != null, "a chair at " + s.Plot.id); }
        private static IEnumerator Slots_(int rounds) { yield return Rest(Mine * 1.5f); decimal own = Session.Balance; yield return Alone("slot", rounds); if (TeamPot.In) Check(Session.Balance == own, "the slot machine did not touch my wallet"); }
        private static IEnumerator Out() { yield return Free_("before leaving"); yield return Until(() => TeamPot.Wait == "", 90, "I may leave"); decimal part = TeamPot.Mine, had = Session.Balance; Check(TeamPot.Leave(), "I leave the pot"); yield return Until(() => !TeamPot.In, 40, "I am out"); /* after ten seconds the free money is paid; what a friend still carries follows when the chips are back */ if (Session.Balance - had < part - .03m) { Note($"only {Session.Balance - had} of {part} yet"); yield return Until(() => Session.Balance - had >= part - .03m, 120, "the rest of my part"); } Paid_(part, had); }
        /// <summary>My part came: to the cent what the page said, with what others did in this moment nothing else can have changed it.</summary>
        private static void Paid_(decimal part, decimal had) { decimal got = Session.Balance - had; Check(Math.Abs(got - part) <= .03m, $"the page said {part}, I got {got}"); _must += got; }
        private static IEnumerator Catch(int who)
        {
            if (Friends.Hosting) { yield return Hunt_(who); GuestMob.Do(m => { m.Caught(who); return 0; }); yield return Until(() => TeamPot.Desk.Pot.HandOf(who) == 0, 20, "the chips are taken"); }
        }
        /* the same deed again and again counts less and less */ private static readonly Deed[] Wicked = { Deed.Theft, Deed.Fight, Deed.StaffDoor, Deed.CountingAloud, Deed.Questions, Deed.BadCompany };
        /// <summary>Somebody of the house talks to me before the hunt: an answer that costs nothing, or no deed counts and the hunt never comes.</summary>
        private static bool _polite; /* while I wait for the other one, I answer who talks to me: until then my chips stay where they are */ private static double _replyAt; private static void Reply_() { if (Now < _replyAt || GuestMob.My.Talk == null || GuestMob.Hunted || GuestMob.Where != MobPlace.Floor) return; _replyAt = Now + 1.5; int k = 0; foreach (var o in GuestMob.Mob.Answers(GuestMob.Me)) if (o.Tone.ToString() != "Pay") { k = o.Index; break; } Note("before the hunt somebody talks to me, I answer"); GuestMob.Do(m => m.Answer(GuestMob.Me, k)); }
        private static IEnumerator Hunt_(int who) { double since = Now; for (int i = 0; i < 900 && GuestMob.Mob.HuntFor(who) == null; i++) { if (GuestMob.Mob.Player(who).Talk == null) GuestMob.Do(m => { m.Do(who, Wicked[i % Wicked.Length], 1); return 0; }); else if (who == Mine) Reply_(); if (i % 60 == 20) { var p = GuestMob.Mob.Player(who).Person; double all = Sight.Together(GuestMob.Mob.Observers, p.X, p.Z, p.Light, p.Crowd, out var by); Note($"not hunted yet: at {p.X:0.0} {p.Z:0.0}, light {p.Light:0.00}, crowd {p.Crowd:0.00}, hidden {p.Hidden}, seen {all:0.000} by {by?.Name}, talk {GuestMob.Mob.Player(who).Talk != null}, place {GuestMob.Mob.Player(who).Place}, danger {GuestMob.Mob.Danger(who):0}, floor {GuestMob.Mob.Floors.FloorOf(who).Number}"); } yield return Rest(.15f); } Check(GuestMob.Mob.HuntFor(who) != null, $"player {who} is hunted after {Now - since:0} s"); }
        /// <summary>The caught one: chips gone, the talk may cost own money, then back to the floor.</summary>
        private static IEnumerator Taken(decimal carried)
        {
            decimal lost = TeamPot.Lost; yield return Until(() => { Reply_(); if (TeamPot.Hand > 0) carried = TeamPot.Hand; /* some may go back to the pot before */ return TeamPot.Hand == 0; }, 160, "they take my chips"); /* longer than Hunt_ may take */ Check(TeamPot.Lost - lost == carried, $"they took {TeamPot.Lost - lost}, I carried {carried}"); _made -= carried; yield return Until(() => GuestMob.My.Talk != null, 20, "somebody talks to me"); decimal had = Session.Balance; yield return TalkAway(); if (Session.Balance != had) { Check(Session.Balance < had, "the talk cost " + (had - Session.Balance)); Extern(Session.Balance - had, "the talk in the back room"); }
            for (int i = 0; i < 30 && GuestMob.Where != MobPlace.Floor; i++) { GuestMob.Do(m => m.Go(GuestMob.Me, MobPlace.Floor)); yield return Rest(2); if (GuestMob.My.Talk != null) yield return TalkAway(); }
        }
        /// <summary>Until I am hunted. A guard may be quicker and take what I carry: that is counted, and I come back into the hall.</summary>
        private static IEnumerator Wanted_()
        {
            for (double t = Now + 150; Now < t && !(GuestMob.Hunted && GuestMob.My.Talk == null);)
            {
                if (GuestMob.My.Talk != null) { decimal had = Session.Balance; yield return TalkAway(); Note("caught before that, in the talk they took " + (had - Session.Balance)); _made += Session.Balance - had; for (int i = 0; i < 30 && GuestMob.Where != MobPlace.Floor; i++) { GuestMob.Do(m => m.Go(GuestMob.Me, MobPlace.Floor)); yield return Rest(2); } } else yield return null;
            }
            Check(GuestMob.Hunted && GuestMob.My.Talk == null, "I am hunted");
        }
        private static IEnumerator TalkAway() { double next = 0; for (double t = Now + 120; Now < t && GuestMob.My.Talk != null;) { if (Now > next) { next = Now + 1.5; var l = GuestMob.Mob.Answers(GuestMob.Me); var pay = l.FirstOrDefault(o => o.Tone.ToString() == "Pay"); /* pays whenever that is an answer */ if (pay != null) Note("I answer: " + pay.Text); int k = l.Count == 0 ? 0 : (pay ?? l[0]).Index; GuestMob.Do(m => m.Answer(GuestMob.Me, k)); } yield return null; } yield return Rest(1.5f); }

        // ---- 0. the house wants to talk while the ball rolls

        /// <summary>The friend stays seated until the ball has fallen and the chips are paid, gets up for the talk, and the round is booked all the same.</summary>
        private static IEnumerator Roll(bool host)
        {
            if (host) TeamPot.Switch(false); yield return Until(() => !TeamPot.Page.On, 20, "it is off");
            for (int k = 1; k <= 3; k++)
            {
                var s = Table("roulette"); if (!host) { yield return Free_("before the chair"); if (Session.Balance < 1000) { /* the talks of the house can take everything */ Purse.Move(3000, "test", false); Extern(3000, "new money for the robot"); } yield return Chair_(s); } yield return All("seat " + k); if (host) yield return Hunt_(2); else _polite = true; yield return All("hunted " + k, 0, 200); _polite = false; if (host) { yield return All("rolling " + k); GuestMob.Do(m => { m.Caught(2); return 0; }); yield return All("over " + k, 0, 200); continue; }
                string id = s.Plot.id; int rounds = _farRounds; if (Guest.At != s) { Note("the hunt was quicker, once more"); if (GuestMob.My.Talk != null) { decimal h = Session.Balance; yield return TalkAway(); Extern(Session.Balance - h, "a talk"); } for (int i = 0; i < 30 && GuestMob.Where != MobPlace.Floor; i++) { GuestMob.Do(m => m.Go(GuestMob.Me, MobPlace.Floor)); yield return Rest(2); } yield return Chair_(s); }
                yield return Until(() => s.Net.State != null && !s.Busy && s.Net.State.Phase <= TablePhase.Betting, 60, "bets are open"); int shown = s.Rounds; Friends.Me.Bet(id, 7, 0, 100); Friends.Me.ReadyUp(id); yield return Until(() => s.Busy, 60, "the ball rolls"); yield return All("rolling " + k); yield return Until(() => GuestMob.My.Talk != null, 10, "somebody wants to talk"); bool early = s.Rounds == shown; Note($"round {k}: the talk came {(early ? "while the ball rolled" : "after it")}, I sit {Guest.At == s}");
                if (early) Check(Guest.At == s, "I sit until the ball has fallen"); double t = Now; while (Guest.At == s && Now < t + 60) yield return null; Check(Guest.At == null && s.Rounds > shown, $"up after {Now - t:0.0} s, rounds shown {s.Rounds - shown}, booked already {_farRounds > rounds}"); yield return Until(() => _farRounds > rounds, 15, "the round is booked"); Check(_farRounds == rounds + 1, "booked once"); decimal had = Session.Balance; yield return TalkAway(); if (Session.Balance != had) Extern(Session.Balance - had, "the talk"); for (int i = 0; i < 30 && GuestMob.Where != MobPlace.Floor; i++) { GuestMob.Do(m => m.Go(GuestMob.Me, MobPlace.Floor)); yield return Rest(2); } yield return All("over " + k);
            }
            yield return Even("after the talks");
        }

        // ---- 1. three players

        private static IEnumerator Three(bool host)
        {
            int me = Mine; yield return Put_(me == 1 ? 4000 : me == 2 ? 2500.25m : 3333.33m); yield return All("in"); yield return Until(() => TeamPot.Page.Rows.Count == 3, 10, "three players on the page"); yield return Rest(3); Check(TeamPot.Page.Worth == 9833.58m, "the pot has " + TeamPot.Page.Worth); yield return Page("three_" + me); yield return NoPage(); yield return Even("three in");
            yield return All("chairs"); yield return Spins(me == 1 ? 200 : me == 2 ? 75.5m : 33, 2); yield return Slots_(4); yield return Even("three played");
            yield return Turn(3, "third left", Third()); yield return Even("third out");
            if (me == 3) { yield return Spins(40, 1); } else yield return Slots_(3); yield return Even("two in the pot, one outside");
            // the second one is caught while the others play on
            yield return All("catch"); decimal carried = 0; if (me == 2) { yield return Until(() => TeamPot.Hand > 0, 20, "I carry something"); GuestMob.NoCard(); } carried = TeamPot.Hand; yield return All("hunt", carried); decimal own = Session.Balance; if (host) yield return Catch(2); if (me == 2) yield return Taken(carried); else if (me == 3) yield return Slots_(3); yield return All("caught", 0, 240); if (me == 3) Check(TeamPot.Hand == 0, "I am not in the pot"); if (host) Check(Session.Balance == own, "nobody touched the host's own money"); yield return Even("second caught");
            // the third comes back into it, and loses the line in the middle of a round
            yield return Turn(3, "third again", Put_(me == 3 ? Math.Floor(Session.Balance / 2) : 1)); yield return Until(() => TeamPot.Hand > 50, 30, "everybody has chips again"); yield return All("line"); if (me == 3) { yield return Spins(50, 1, Cable); yield return Until(() => Friends.Me.State == ClientState.In, 25, "the line is back"); } else yield return Slots_(4); yield return Even("the line came back");
            // off, everybody is paid
            decimal part = TeamPot.Mine, had = Session.Balance; yield return All("before off"); if (host) { var r = TeamPot.Switch(false); Check(r.Ok, "switched off: " + r.Message); } yield return Until(() => !TeamPot.Page.On && !TeamPot.In, 40, "it is off and I am paid"); yield return Rest(1); Paid_(part, had); if (host) Check(TeamPot.Desk.Pot.Worth == 0, "nothing is left in the pot"); yield return Even("off"); yield return Spins(10, 1); yield return Even("own money again");
        }
        private static IEnumerator Third() { yield return Out(); Check(Session.ToBet == Session.Balance, "I play with my own money"); }

        // ---- 2. everything beside the games costs the own money

        private static IEnumerator OwnOnly(bool host)
        {
            yield return Put_(6000); yield return All("in"); yield return Rest(3); Check(Session.Balance == 0 && TeamPot.Hand == 6000, $"wallet {Session.Balance}, chips {TeamPot.Hand}"); yield return Even("own in"); void Pot(string at) => Check(TeamPot.Page.Worth == 12000 && TeamPot.Hand == 6000, $"{at}: the pot has {TeamPot.Page.Worth}, I carry {TeamPot.Hand}");
            // the cashier, with the keys of a player
            GuestMob.NoCard(); Guest.Put(World.Points.cage.Pos, 0); yield return Rest(1); yield return Press(KeyCode.E); yield return Picture("own_cashier_" + _role); yield return Press(KeyCode.B); Check(TeamPot.Mine >= 1 && Session.Wallet.CanBorrow && Session.Debt == 0 && Session.Balance == 0, $"no loan with {TeamPot.Mine} in the pot: wallet {Session.Balance}, debt {Session.Debt}"); yield return Press(KeyCode.Escape); Pot("no loan"); yield return Even("no loan");
            Purse.Give(Session.Wallet, 5000); Extern(5000, "a present of the test"); yield return Rest(2);
            // the car: in, out, clothes
            int me = GuestMob.Me; yield return To(MobPlace.Car); GuestMob.Do(m => m.ToBoot(me, 1500)); yield return Until(() => GuestMob.My.Boot == 1500, 8, "1,500 in the boot"); Check(Session.Balance == 3500, "wallet " + Session.Balance); GuestMob.Do(m => m.FromBoot(me, 300)); yield return Until(() => GuestMob.My.Boot == 1200, 8, "300 out of it"); Check(Session.Balance == 3800, "wallet " + Session.Balance); yield return Even("car");
            GuestMob.Do(m => m.ToBoot(me, 9000)); yield return Rest(2); Check(GuestMob.My.Boot == 1200, "more than my own money does not go into the boot"); var item = Disguises.All.First(i => i.Price > 0 && i.Price < 500); GuestMob.Do(m => m.Buy(me, item.Id)); yield return Until(() => GuestMob.My.Wardrobe.Contains(item.Id), 8, "bought " + item.Id); Extern(-item.Price, item.Id); yield return Rest(1); Pot("shop"); yield return Tap(KeyCode.O); Check(!PauseMenu.IsOpen, "at the car the page does not open"); yield return Picture("own_car_" + _role); yield return Even("clothes");
            // the story asks for money from the boot
            if (host) { if (!GuestMob.Mob.Story.On) GuestMob.StartStory(); GuestMob.Do(m => m.ChooseWay(me, 0)); } yield return Until(() => GuestMob.Mob.PaymentDue > 0, 10, "the story wants money: " + GuestMob.Mob.PaymentDue); GuestMob.NoCard(); decimal due = GuestMob.Mob.PaymentDue; yield return All("due"); yield return Turn(1, "host paid", PayBoot(150)); yield return Turn(2, "friend paid", PayBoot(100)); Check(GuestMob.Mob.PaymentDue == due - 250, $"the story asks for {GuestMob.Mob.PaymentDue} more, before {due}"); yield return To(MobPlace.Floor); Pot("story"); yield return Even("story");
            // a tip and an envelope for the pit boss, with the keys
            yield return Turn(1, "host tipped", Tip()); yield return Turn(2, "friend tipped", Tip()); Pot("tip"); yield return Even("tips");
            // somebody wants a bribe
            _farWho = 2; _farHeard.Clear(); if (host) Encounters.SetLevel(0); yield return All("encounter"); decimal had = Session.Balance; yield return Bribed(host); if (Session.Balance != had) Extern(Session.Balance - had, "the encounter"); if (!host) Check(Session.Balance < had, $"the bribe cost {had - Session.Balance}"); Pot("bribe"); yield return Even("bribe");
            // caught: chips and a talk that costs money, first the friend, then the host. Chips of the other one stay.
            _polite = true; for (int who = 2; who > 0; who--) { yield return All("catch " + who); yield return Until(() => TeamPot.Hand > 0, 30, "chips"); decimal carried = TeamPot.Hand; yield return All("carry " + who); if (host) { if (who == 1) { yield return Hunt_(1); GuestMob.Do(m => { m.Caught(1); return 0; }); } else yield return Catch(2); } if (Mine == who) yield return Taken(carried); yield return All("free " + who, 0, 240); yield return Even("caught " + who); } _polite = false;
            Check(TeamPot.Page.On, "the pot is still on"); yield return Rest(2); yield return Out(); yield return Even("own out");
        }
        private static IEnumerator To(MobPlace to) { for (int i = 0; i < 10 && GuestMob.Where != to; i++) { if (GuestMob.My.Talk != null) yield return TalkAway(); GuestMob.Do(m => m.Go(GuestMob.Me, GuestMob.Where == MobPlace.CarPark ? to : MobPlace.CarPark)); yield return Rest(1.5f); } Check(GuestMob.Where == to, "I am at: " + GuestMob.Where); }
        private static IEnumerator PayBoot(decimal d) { decimal boot = GuestMob.My.Boot; GuestMob.Do(m => m.PayStory(GuestMob.Me, d)); yield return Until(() => GuestMob.My.Boot == boot - d, 8, $"{d} from the boot"); Extern(-d, "the story"); yield return Rest(1.5f); }
        private static IEnumerator Tip()
        {
            GuestMob.NoCard(); yield return Until(() => GuestMob.TestWord(), 40, "beside a pit boss"); yield return Rest(1); decimal had = Session.Balance; yield return Picture("own_tip_" + _role); yield return Press(KeyCode.Alpha2); Check(Session.Balance == had - 10, $"the tip: {had} -> {Session.Balance}"); Extern(-10, "the tip"); yield return Rest(1); had = Session.Balance; for (int i = 0; i < 12 && Session.Balance == had; i++) { yield return Press(KeyCode.Alpha4); yield return Rest(1.5f); } Check(Session.Balance == had - 200 || Session.Balance == had /* given back, by chance */, $"the envelope: {had} -> {Session.Balance}"); if (Session.Balance != had) Extern(Session.Balance - had, "the envelope"); for (int i = 0; i < 40 && GuestMob.TestPage != "Floor"; i++) { if (GuestMob.My.Talk != null) { _replyAt = Math.Min(_replyAt, Now + 1.5); Reply_(); } else yield return Press(KeyCode.Escape); yield return Rest(.5f); } Check(GuestMob.TestPage == "Floor", "no page is open: " + GuestMob.TestPage); yield return Rest(1);
        }
        private static IEnumerator Bribed(bool host) { _farWho = 2; _farHeard.Clear(); Action<int, string> old = (who, t) => { if (who == Mine) return; var f = t.Split(' '); if (f.Length == 3 && f[0] == "num") _farNum[f[1]] = Num(f[2]); else if (t.StartsWith("re ")) _farHeard.Add(t.Substring(3)); else { _farHeard.Add(t); if (_farPassed.Contains(t)) Friends.Me.Chat("re " + t); } }; Friends.Me.Chatted += old; yield return StepTalk(host, "bribe"); Friends.Me.Chatted -= old; }

        // ---- 3. leaving and switching off at a bad moment

        private static IEnumerator Hold(bool host)
        {
            yield return Put_(host ? 5500 : 5000); yield return All("in"); yield return Rest(3); yield return Even("hold in"); string no; int me = Mine;
            // in the middle of a round
            yield return All("round"); if (!host) { yield return Spins(100, 1, () => { Check(!TeamPot.Leave() && TeamPot.In, "no leaving in a round: " + TeamPot.Wait); Friends.Me.Chat("@rolling|0"); }); } else { yield return Until(() => _here.ContainsKey("rolling"), 90, "the friend's ball rolls"); var r = TeamPot.Switch(false); Check(!r.Ok && TeamPot.Desk.On && !TeamPot.Desk.Closing, "no switching off in a round: " + r.Message); } yield return Even("round");
            // held by somebody who talks
            yield return All("talk"); if (!host) { bool tried = false; IEnumerator Watch() { for (double t = Now + 120; Now < t && !tried;) { if (Encounters.Holds) { tried = true; no = TeamPot.Wait; Check(!TeamPot.Leave() && TeamPot.In && no != "", "no leaving while somebody asks: " + no); } yield return null; } } GameRoot.I.StartCoroutine(Watch()); decimal had = Session.Balance; yield return Bribed(false); if (Session.Balance != had) Extern(Session.Balance - had, "the encounter"); Check(tried, "somebody held me"); } else yield return Bribed(true); yield return Even("talk");
            // hunted: the friend may not leave; the host switches off, the friend is caught, then everybody is paid
            foreach (int who in new[] { 2, 1 })
            {
                yield return All("hunt " + who); decimal lost0 = TeamPot.Lost; if (host) yield return Hunt_(who); if (me == who) yield return Wanted_(); if (me == who) { no = TeamPot.Wait; Check(no == "Not while they are after you" && !TeamPot.Leave() && !TeamPot.Join(1) && TeamPot.In, "hunted: " + no); yield return Page("hold_hunted_" + _role); yield return NoPage(); } _made -= TeamPot.Lost - lost0; decimal carried = TeamPot.Hand; yield return All("off " + who); if (host) Check(TeamPot.Switch(false).Ok, "the host switches off while player " + who + " is hunted"); yield return Until(() => TeamPot.Page.Closing || !TeamPot.Page.On, 10, "I see that it closes"); yield return Rest(5);
                Check(TeamPot.In && TeamPot.Hand == (me == who ? carried : 0), $"the pot waits for player {who}: I carry {TeamPot.Hand}"); yield return Page("hold_closing_" + who + "_" + _role); yield return NoPage(); decimal boss = Session.Balance; yield return All("waits " + who); if (host) GuestMob.Do(m => { m.Caught(who); return 0; }); if (me == who) { decimal lost = TeamPot.Lost; yield return Until(() => TeamPot.Hand == 0 && TeamPot.Lost > lost || !TeamPot.In, 30, "taken"); Check(TeamPot.Lost - lost == carried, $"they took {TeamPot.Lost - lost} of {carried}"); _made -= carried; }
                yield return Until(() => !TeamPot.Page.On && !TeamPot.In, 90, "it is off and I am paid"); yield return Rest(1); decimal got = Session.Balance - boss; Note("paid: " + got); if (me == who) { decimal b = Session.Balance; yield return Until(() => GuestMob.My.Talk != null, 10, "the talk"); yield return TalkAway(); for (int i = 0; i < 30 && GuestMob.Where != MobPlace.Floor; i++) { GuestMob.Do(m => m.Go(GuestMob.Me, MobPlace.Floor)); yield return Rest(2); if (GuestMob.My.Talk != null) yield return TalkAway(); } if (Session.Balance != b) { _made += Session.Balance - b; Note("the talk cost " + (b - Session.Balance)); } boss += Session.Balance - b; }
                if (Session.Balance < 1000) { Purse.Give(Session.Wallet, 1000); _made += 1000; /* the talk may cost everything */ } _must = Rich; /* the sum of all shows whether it is right */ yield return All("free " + who, 0, 200); yield return Even("off with player " + who + " hunted"); if (host) { TeamPot.Switch(true); } yield return Put_(Math.Floor(Session.Balance / 2)); yield return All("again " + who); yield return Rest(2);
            }
            // outside at the car: leaving, coming back, and the host switches off
            yield return All("car"); if (!host) { yield return To(MobPlace.Car); yield return Out(); yield return Put_(Math.Floor(Session.Balance / 2)); } yield return All("at the car", 0, 200); yield return Even("car"); decimal part = TeamPot.Mine, wallet = Session.Balance; yield return All("car off"); if (host) Check(TeamPot.Switch(false).Ok, "off while the friend is outside"); yield return Until(() => !TeamPot.Page.On && !TeamPot.In, 40, "paid outside"); yield return Rest(1); Paid_(part, wallet); if (!host) yield return To(MobPlace.Floor); yield return Even("off outside");
            yield return InLift(host);
        }
        private static void Lifts(string at) => Note($"{at}: floor {Floors.Now}, riding {Floors.Riding}, down \"{Floors.Rules.Why(1)}\", up \"{Floors.Rules.Why(2)}\", talk {GuestMob.My.Talk?.ScriptId}, hunted {GuestMob.Hunted}, guard {Guards.Busy}, encounter {Encounters.Holds}, book of the mob {string.Join(" ", GuestMob.Mob.Players.Select(p => p.Number + ":" + GuestMob.Mob.Floors.FloorOf(p.Number).Number + (Friends.Hosting ? "/" + Floors.FloorOfFriend(p.Number) : "")))}");
        private static IEnumerator InLift(bool host)
        {
            string no; decimal part, wallet;
            // in the lift and upstairs: a pot of 10,000 opens floor 2; it is gone while the friend rides
            Purse.Give(Session.Wallet, 8000 - Session.Balance); _must = 8000; yield return All("rich"); _all = 16000; _made = 0; if (host) TeamPot.Switch(true); yield return Put_(6000); yield return All("lift"); if (!host) { GameRoot.I.StartCoroutine(Lift(2)); yield return Until(() => Floors.Riding, 60, "the ride begins"); Friends.Me.Chat("@riding|0"); part = TeamPot.Mine; wallet = Session.Balance; } else { yield return Until(() => _here.ContainsKey("riding"), 90, "the friend rides"); part = TeamPot.Mine; wallet = Session.Balance; Check(TeamPot.Switch(false).Ok, "off while the friend is in the lift"); }
            yield return Until(() => !TeamPot.Page.On && !TeamPot.In, 60, "paid in the lift"); Paid_(part, wallet); if (!host) { yield return Until(() => !Floors.Riding, 60, "the ride is over"); yield return Rest(3); Note($"I stand on floor {Floors.Now}, floor 2 is {(Floors.Earned(2) ? "open" : "closed")}"); yield return Picture("hold_upstairs"); yield return Free_("upstairs"); if (Floors.Now == 2) yield return Lift(1); Check(Floors.Now == 1, "I came down again"); } yield return All("down", 0, 200); yield return Even("off in the lift");
            // leaving in the lift
            if (host) TeamPot.Switch(true); yield return Put_(6000); yield return All("lift 2"); if (!host) { GameRoot.I.StartCoroutine(Lift(2)); yield return Until(() => Floors.Riding, 60, "the ride begins"); no = TeamPot.Wait; bool left = TeamPot.Leave(); Note($"leaving in the lift: {left} {no}"); if (left) { part = TeamPot.Mine; wallet = Session.Balance; yield return Until(() => !TeamPot.In, 40, "I am out"); Paid_(part, wallet); } yield return Until(() => !Floors.Riding, 60, "the ride is over"); for (double t = Now + 60; Now < t && Floors.Now == 2;) { yield return Rest(3); Lifts("upstairs"); if (Floors.Rules.Why(1) == "") yield return Lift(1); else yield return Free_("upstairs again"); } Check(Floors.Now == 1, "I came down again"); } else { yield return Rest(12); Lifts("host"); } yield return All("down 2", 0, 200); yield return Even("left in the lift"); if (TeamPot.In) yield return Out(); yield return Even("hold out");
        }

        /// <summary>The host carries nearly all of the pot. A friend who wants to go to the main menu is told what would stay behind; leaving the pot first brings all of it.</summary>
        private static IEnumerator Exit_(bool host)
        {
            yield return Put_(host ? 4000 : 5000); yield return All("in"); if (!host) TeamPot.Carry(0); yield return Until(() => TeamPot.Page.Of(2)?.Carries == 500, 20, "the friend carries a tenth"); if (host) TeamPot.Carry(3); yield return Until(() => TeamPot.Page.Of(1)?.Carries == 8500, 20, "the host carries the rest"); yield return Rest(2); yield return All("carried");
            if (!host) { Check(TeamPot.Behind.Contains("$4,500"), "the game says: " + TeamPot.Behind); yield return Tap(KeyCode.Escape); Check(PauseMenu.IsOpen, "the menu is open"); yield return Rest(.5f); yield return Choose("Main menu"); yield return Rest(.7f); Check(GameRoot.Mode is GuestMode && Friends.On && TeamPot.In, "still here"); yield return Picture("exit_warning"); PauseMenu.Close(); decimal had = Session.Balance; Check(TeamPot.Leave(), "I leave the pot first"); yield return Until(() => !TeamPot.In, 30, "out"); Check(Session.Balance == had + 5000, "all of it is back: " + (Session.Balance - had)); Check(TeamPot.Behind == "", "nothing would stay behind now"); _must += 5000; }
            yield return All("out", 0, 60); yield return Even("exit"); if (host) { TeamPot.Switch(false); yield return Until(() => !TeamPot.In, 30, "paid"); _must += 4000; } yield return All("off", 0, 60); yield return Even("exit end");
        }

        // ---- 5. the page with the keyboard alone, and with the mouse

        private static IEnumerator Tap(KeyCode k) { Ui.Robot = true; Ui.RobotMouse = new Vector2(-999, -999); Ui.RobotKey = k; yield return null; Ui.RobotKey = KeyCode.None; yield return null; yield return null; }
        private static readonly KeyCode[] Arrows = { KeyCode.DownArrow, KeyCode.DownArrow, KeyCode.UpArrow, KeyCode.RightArrow, KeyCode.LeftArrow };
        /// <summary>The arrow keys come to every button that can be pressed.</summary>
        private static IEnumerator Reach(string at) { var been = new HashSet<string>(); List<string> all; for (int i = 0; i < 700 && (i < 5 || GameRoot.Ui.Seen.Any(b => !b.label.StartsWith("spot ") && !been.Contains(b.label))); i++) { yield return Tap(Arrows[R.Next(Arrows.Length)]); if (GameRoot.Ui.Focus is Vector2 f) foreach (var b in GameRoot.Ui.Seen) if ((b.at - f).sqrMagnitude < 4) been.Add(b.label); } all = GameRoot.Ui.Seen.Select(b => b.label).Where(l => !l.StartsWith("spot ")).ToList(); /* the table behind the page */ var no = all.Where(l => !been.Contains(l)).ToList(); Check(all.Count > 0 && no.Count == 0, $"{at}: the arrows reach {string.Join(", ", all)}" + (no.Count > 0 ? "; NOT " + string.Join(", ", no) : "")); }
        /// <summary>To this button with the arrows, then Enter.</summary>
        private static IEnumerator Choose(string label) { bool On() => GameRoot.Ui.Focus is Vector2 f && GameRoot.Ui.Seen.Any(b => (GameRoot.Ui.Seen.Any(a => a.label == label) ? b.label == label : b.label.StartsWith(label)) && (b.at - f).sqrMagnitude < 4); int n = 0; for (; n < 250 && !On(); n++) yield return Tap(Arrows[R.Next(3)]); Check(On(), "the arrows came to: " + label); yield return Tap(KeyCode.Return); }
        private static IEnumerator Mouse(string label) { Ui.Robot = true; yield return null; yield return null; Check(Press(label), "the mouse finds: " + label); yield return Click(); Ui.RobotMouse = new Vector2(-999, -999); yield return null; }
        private static IEnumerator Opened_(string picture) { yield return Tap(KeyCode.O); yield return null; Check(PauseMenu.IsOpen, "O opens the page"); yield return Rest(.6f); yield return Picture(picture + "_" + _role); }
        private static IEnumerator Closed_(KeyCode k) { yield return Tap(k); Check(!PauseMenu.IsOpen, k + " closes the page"); yield return Rest(.3f); }
        private static IEnumerator PageKeys(bool host)
        {
            TeamPot.Switch(false); yield return Until(() => !TeamPot.Page.On, 10, "off again"); yield return Rest(1); yield return All("off"); yield return Opened_("page_1off"); yield return Reach("off"); if (host) { yield return Choose("Switch shared money on"); Check(TeamPot.Desk.On, "Enter switched it on"); yield return Picture("page_1on_host"); } else yield return Until(() => TeamPot.Page.On, 40, "it is on"); yield return Closed_(KeyCode.Escape); yield return All("on", 0, 200);
            yield return Opened_("page_2put"); yield return Reach("not in the pot"); if (host) { yield return Tap(KeyCode.Alpha2); yield return Tap(KeyCode.Alpha1); } else { yield return Mouse("Half"); yield return Mouse("Put in $"); } yield return Until(() => TeamPot.In && TeamPot.Hand > 0, 10, "half is in"); Check(Session.Balance == 3000, "half: wallet " + Session.Balance); _must = 3000; yield return All("half"); yield return Rest(1); yield return Picture("page_3in_" + _role); decimal was = PotUi.Wanted; for (int i = 0; i < 400 && PotUi.Wanted == was; i++) yield return Tap(Arrows[R.Next(3)] == KeyCode.UpArrow ? KeyCode.UpArrow : R.Next(3) == 0 ? KeyCode.RightArrow : KeyCode.DownArrow); decimal up = PotUi.Wanted; yield return Tap(KeyCode.RightArrow); yield return Tap(KeyCode.LeftArrow); yield return Tap(KeyCode.LeftArrow); Check(up > was && PotUi.Wanted < up, $"the arrows move the slider: {was}, {up}, {PotUi.Wanted}"); yield return Reach("in the pot");
            foreach (int k in new[] { 0, 3, 2, 1 }) { yield return Tap(KeyCode.Alpha1 + k); Check(TeamPot.Level == k, "key " + (k + 1) + " chooses how much I carry"); yield return Rest(2.5f); Note($"level {k}: I carry {TeamPot.Hand} of {TeamPot.Page.Worth}"); } yield return Choose("A little"); Check(TeamPot.Level == 0, "Enter as well"); yield return Mouse("Only what is mine"); Check(TeamPot.Level == 1, "the mouse as well"); yield return Rest(2);
            yield return Choose("All"); yield return Mouse("Put in $"); yield return Rest(2); Check(Session.Balance == 0 && TeamPot.Mine == 6000, $"all in: wallet {Session.Balance}, part {TeamPot.Mine}"); _must = 0; yield return All("all in", 0, 200); yield return Rest(1); yield return Picture("page_4all_" + _role); yield return Reach("everything in the pot"); yield return Closed_(KeyCode.O); yield return Even("page");
            // with a bet on the table
            var s = Table("roulette"); yield return Chair_(s); yield return Until(() => s.Net.State.Phase <= TablePhase.Betting && !s.Busy, 60, "bets are open"); Friends.Me.Bet(s.Plot.id, 7, 0, 20); yield return Until(() => (s.Net.MySeat?.Stake ?? 0) == 20, 6, "my bet lies"); yield return Opened_("page_5bet"); yield return Reach("with a bet"); Check(!GameRoot.Ui.Seen.Any(b => b.label == "Leave the pot"), "no leaving now"); yield return Closed_(KeyCode.Escape); Friends.Me.ClearBets(s.Plot.id); yield return GetUp(); yield return All("up", 0, 200);
            // the friend leaves while the host is hunted and keeps the chips
            if (host) yield return Hunt_(1); yield return All("hunted"); if (!host) { yield return Opened_("page_6stay"); decimal part = TeamPot.Mine; yield return Choose("Leave the pot"); yield return Rest(1); Check(TeamPot.Leaving, "on the way out"); yield return Picture("page_7leaving_join"); yield return Until(() => !TeamPot.In, 60, "out, although the host still carries chips"); Check(Session.Balance > 0 && Session.Balance <= part, $"I got {Session.Balance} of {part}, the rest follows"); yield return Picture("page_8out_join"); yield return Closed_(KeyCode.Escape); } else { yield return Opened_("page_6hunted"); yield return Closed_(KeyCode.Escape); } yield return All("left", 0, 200);
            if (host) { GuestMob.Do(m => { m.Caught(1); return 0; }); yield return Until(() => TeamPot.Hand == 0, 20, "taken"); yield return Rest(2); yield return TalkAway(); for (int i = 0; i < 30 && GuestMob.Where != MobPlace.Floor; i++) { GuestMob.Do(m => m.Go(GuestMob.Me, MobPlace.Floor)); yield return Rest(2); } } yield return All("end", 0, 200); if (!host) Note("after all I have " + Session.Balance); yield return Opened_("page_9end"); yield return Closed_(KeyCode.Escape);
            // eight players with long names and much money
            _must = Rich + TeamPot.Mine; var hand = typeof(TeamPot).GetField("_hand", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null); string rows = ""; for (int i = 1; i < 9; i++) rows += $";{i}|{(i % 2 == 0 ? "Wilhelmina van Dam" : "MMMMMMMMMMMMMMMMMM")}|{1234567.89m * i}|12.5|{12345678.25m * i}|{987654.5m * i}|{(i == 3 ? 1 : 0)}"; hand.GetType().GetMethod("Hear").Invoke(hand, new object[] { "999999;9999;0;0;0;1000;0;123456789.75" + rows }); yield return Opened_("page_eight"); yield return Closed_(KeyCode.Escape);
        }

        // ---- 4. the game is closed hard

        private static string Sheet(string name) => Path.Combine(GameRoot.Arg("-out"), "kill_" + name + ".txt");
        private static void Tell_(string name, string text) { Directory.CreateDirectory(GameRoot.Arg("-out")); File.WriteAllText(Sheet(name) + ".part", text); if (File.Exists(Sheet(name))) File.Delete(Sheet(name)); File.Move(Sheet(name) + ".part", Sheet(name)); }
        private static void Die() { System.Diagnostics.Process.GetCurrentProcess().Kill(); }
        /// <summary>One of two in the pot is gone from one moment to the next: calm, in the middle of a round at a table for all, and in the moment after the other one has lost. See Reader.</summary>
        private static IEnumerator Kill(bool host, bool kingDies, bool round, bool busy)
        {
            bool dies = host == kingDies; yield return Put_(host ? 4000 : 3000); yield return All("in"); yield return Rest(2); yield return Slots_(5); yield return Even("kill"); if (dies) Check(Saves.Save(Session.Slot, "quick") == "", "a quick save in the pot"); yield return All("last"); decimal part = TeamPot.Mine, wallet = Session.Balance; yield return Rest(4);
            if (round && dies) { var s = Table("roulette"); yield return Chair_(s); yield return Until(() => s.Net.State.Phase <= TablePhase.Betting && !s.Busy, 60, "bets are open"); Friends.Me.Bet(s.Plot.id, 7, 0, 100); yield return Until(() => (s.Net.MySeat?.Stake ?? 0) == 100, 6, "my 100 lie on the table"); yield return Until(() => s.Net.State.Phase > TablePhase.Betting, 60, "the ball rolls"); yield return Rest(1); part = TeamPot.Mine; }
            if (busy) { yield return Rest(1); if (dies) { yield return Until(() => TeamPot.Mine != part, 60, "the other one plays"); yield return Rest(3 + (float)R.NextDouble() * 6); part = TeamPot.Mine; } else { yield return Slots_(12); part = TeamPot.Mine; } }
            if (dies) { Tell_("dead", string.Join("|", Session.Folder, Session.Slot.Id, Num(wallet), Num(part), Num(_made))); Note($"I am closed hard with wallet {wallet} and part {part}, chips on the table {TeamPot.Lying}"); if (!busy) yield return Rest(1); Die(); }
            if (!host) { yield return Until(() => !Friends.On, 120, "the friend gives up waiting for the host"); yield return Rest(1); Check(!TeamPot.Active && Math.Abs(Session.Balance - wallet - part) <= (round ? 110 : busy ? 60 : 10), $"home with my part {part}: {wallet} -> {Session.Balance}"); } else { yield return Until(() => Friends.Me.Players.Count == 1, 120, "the friend is given up"); yield return Rest(2); Check(TeamPot.Desk.Pot.Members.Count == 1 && TeamPot.Desk.Wrong == 0, "only I am in the pot"); decimal mine = TeamPot.Mine; Check(Math.Abs(mine - part) <= (round ? 110 : busy ? 60 : 10), $"my part is {mine}, before {part}"); Friends.Stop(); GameRoot.Go("MenuMode"); yield return Rest(1); Check(Session.Balance == wallet + mine, $"home with {Session.Balance}"); }
            Tell_("alive", Num(Session.Balance) + "|" + Num(_made));
        }
        /// <summary>A third program that is not in the game: opens the save of the dead one, as the player would.</summary>
        private static IEnumerator Reader(string what)
        {
            foreach (string n in new[] { "dead", "alive" }) if (File.Exists(Sheet(n))) File.Delete(Sheet(n)); yield return Until(() => File.Exists(Sheet("dead")), 400, "somebody dies"); if (!File.Exists(Sheet("dead"))) yield break; yield return Rest(5); var f = File.ReadAllText(Sheet("dead")).Split('|'); string copy = Path.Combine(Session.Folder, "of_the_dead"); foreach (string d in Directory.GetDirectories(f[0], "*", SearchOption.AllDirectories)) Directory.CreateDirectory(d.Replace(f[0], copy)); foreach (string x in Directory.GetFiles(f[0], "*", SearchOption.AllDirectories)) { Directory.CreateDirectory(Path.GetDirectoryName(x.Replace(f[0], copy))); File.Copy(x, x.Replace(f[0], copy)); }
            decimal must = Num(f[2]) + Num(f[3]), have = 0, off = what.EndsWith("round") ? 110 : what.EndsWith("busy") ? 60 : 10; /* what the other one carries more than the own part stays there */ int id = int.Parse(f[1]); for (int i = 1; i < 4; i++) { Session.Forget(); Session.Open(copy); var s = Saves.Guests.First(g => g.Id == id); have = s.P.Wallet.Balance; if (i == 1 && Math.Abs(have - must) <= off) must = have; /* and from now on exactly that */ Check(have == must && !s.State.ContainsKey("pot_home"), $"opened for the {i}. time: {have}, must be {must}"); Session.Choose(s); GameRoot.Go("GuestMode"); yield return Rest(2); Check(Session.Balance == must, "in the casino: " + Session.Balance); Session.Save(); GameRoot.Go("MenuMode"); SaveFile.Flush(); }
            GameRoot.Go("GuestMode"); yield return Rest(1); string no = Saves.Load(Session.Slot, "quick"); Check(no == "" && Math.Abs(Session.Balance - must) <= (off > 10 ? off : 0) /* it is from before the last round */, $"the quick save that was made in the pot: {Session.Balance} {no}"); yield return Until(() => File.Exists(Sheet("alive")), 200, "the other one has counted"); var a = File.ReadAllText(Sheet("alive")).Split('|'); decimal sum = must + Num(a[0]) - Num(a[1]) - Num(f[4]); /* the open bet of whoever closes the game is lost, as with own money */ Check(sum == 12000 || off == 110 && sum == 11900 || off == 60 && Math.Abs(sum - 12000) <= off, $"{what}: all the money of the team {sum}, must be 12000"); yield return Rest(1);
        }
    }

    public static partial class Encounters { internal static string TestHeld => $"question {_ask != null} ({_ask?.Count}, {_askLeft:0.0} of {_askLong:0.0} s left, scene {_scene}), fight {_fight}, press {_press}, sits {_at != null}, round {_me?.Round}"; }

    public static partial class GuestMob
    {
        /// <summary>For the tests: stands before a pit boss and says that a quiet word is wanted.</summary>
        internal static bool TestWord() { var w = _eyes.FirstOrDefault(x => x.O.Kind == EyeKind.PitBoss && x.P?.Go != null && World.FloorOf(x.P.T.position.x) == Lbc.Floors.Now - 1); if (w == null) return false; var at = w.P.T.position + w.P.T.forward * 1.3f; at.y = 0; _mode.PutAt(at, w.P.T.eulerAngles.y + 180); _word = w; _wordLine = ""; return true; }
    }
}
