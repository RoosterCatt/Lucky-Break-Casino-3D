using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Casino.Mob;
using Casino.Net;
using UnityEngine;

namespace Lbc
{
    /// <summary>
    /// Shared money while playing with friends. The host has the pot (PotDesk), every player carries chips of it (PotHand) and plays with these; the own wallet
    /// is not touched until something is put in or comes back. Games ask Session.ToBet, and Session.Round books here. Works without the mob too.
    /// </summary>
    public static class TeamPot
    {
        private const int WPot = 40, TPot = 40; private const string Away = "pot_home";
        private static PotHand _hand; private static PotDesk _desk; private static NetClient _me; private static NetHost _host; private static SaveSlot _slot; private static bool _hooked, _again; private static float _saveT; private static decimal _saved; private static readonly Dictionary<int, int> _caught = new Dictionary<int, int>();
        /// <summary>I play from the pot.</summary>
        public static bool In => _hand != null && _hand.In; public static bool Active => _hand != null; public static bool Leaving => _hand != null && _hand.Leaving;
        /// <summary>The chips of the team that I carry.</summary>
        public static decimal Hand => _hand?.Hand ?? 0; public static int Level => _hand?.Level ?? 1; public static PotPage Page => _hand?.Page;
        /// <summary>What belongs to me in the pot, for the books of the floors.</summary>
        public static decimal Mine => In ? Page.Of(_me.Id)?.Part ?? 0 : 0;
        /// <summary>What I can still play with there: my part or the chips in my hand, also money that the host has not counted yet. For the loan of the house.</summary>
        public static decimal Left => _hand == null || !_hand.In ? 0 : Math.Max(Mine, _hand.Home);
        /// <summary>What I would carry at this level, by the same rule as PotHand.Step.</summary>
        internal static decimal Would(int level) { var row = In ? Page.Of(_me.Id) : null; if (row == null) return 0; decimal want = Math.Floor(level == 0 ? row.Part / 10 : level == 1 ? row.Part : level == 2 ? Math.Max(row.Part, Page.Worth / 2) : Page.Worth); return Math.Min(want, Hand + Page.Free); }
        /// <summary>For the tests: the host's own books.</summary>
        internal static PotDesk Desk => _desk;

        // ---- begin and end

        internal static void Begin(NetClient me, NetHost host)
        {
            _me = me; _host = host; _slot = Session.Slot; _hand = new PotHand(me.Id, Paid); _desk = host == null ? null : new PotDesk(); _caught.Clear(); _again = false; _saved = 0; _saveT = 0; if (!_hooked) { _hooked = true; Saves.Saving += Keep; Saves.NoWayBack.Add(() => In && Session.Slot == _slot ? "Leave the shared pot first" : ""); }
            if (host == null) { me.Told += Told; me.StateChanged += State; } else { host.Wished += Heard; host.Gone += Gone; host.Joined += Joined; }
        }
        private static void State(ClientState s) { if (s == ClientState.In) _again = true; }
        /// <summary>The game together is over: everybody goes home with the own part. Called when nothing is heard any more.</summary>
        internal static void End()
        {
            if (_hand == null) return; decimal home = Home; if (_host != null) { _host.Wished -= Heard; _host.Gone -= Gone; _host.Joined -= Joined; } else { _me.Told -= Told; _me.StateChanged -= State; }
            HouseRules.PotIs(0); var s = _slot; _hand = null; _desk = null; _me = null; _host = null; _slot = null; if (home > 0) s.State[Away] = home.ToString(CultureInfo.InvariantCulture); else s.State.Remove(Away); if (GameRoot.Testing) Debug.Log("POT home with " + home); Land(s); if (Session.Slot == s) Session.Save();
        }
        /// <summary>What is mine if everything ends now. It stands in every save, so that it is not lost when the computer goes off.</summary>
        private static decimal Home => _desk != null ? _desk.Rest(_me.Id) : _hand.Home;
        /// <summary>Whoever goes without leaving the pot takes home the chips in the hand and what is free; what the others carry of that part can not be asked back. "" = nothing would stay behind.</summary>
        internal static string Behind { get { if (!In) return ""; decimal d = Math.Floor(Mine - Home); return d < 1 || Mine <= 0 ? "" : "The others carry " + Session.Money(d) + " of your part. It is lost for you if you go now. Leave the shared pot first."; } }
        private static void Keep(SaveSlot s) { if (_hand == null || s != _slot) return; decimal d = _saved = Home; if (d > 0) s.State[Away] = d.ToString(CultureInfo.InvariantCulture); else s.State.Remove(Away); }
        /// <summary>A save whose player was in a pot is opened again: that part comes back into the wallet.</summary>
        internal static void Land(SaveSlot s)
        {
            if (s == null || !s.IsGuest || In && s == _slot || !s.State.TryGetValue(Away, out var t)) return; s.State.Remove(Away); if (!decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) || d <= 0) return;
            Purse.Give(s.P.Wallet, d); Moved += d; if (Session.Slot == s) Hud.Toast("Your part of the pot came home with you: " + Session.Money(d), Pal.Gold, 6);
        }

        // ---- messages

        private static void Told(int code, byte[] d) { if (code != TPot || _hand == null) return; try { Hear(Encoding.UTF8.GetString(d)); } catch (Exception e) { Debug.LogError("FAILED pot message from the host: " + e); } }
        private static void Heard(int id, int code, byte[] d) { if (code != WPot || _desk == null) return; try { _desk.Player(id, false); _desk.Hear(id, Encoding.UTF8.GetString(d)); } catch (Exception e) { Debug.LogWarning("Strange pot message of a friend: " + e.Message); } }
        private static void Gone(int id, Refusal why) { if (_desk == null) return; if (GameRoot.Testing) Debug.Log("POT player " + id + " is gone"); _desk.Gone(id); _caught.Remove(id); }
        private static void Joined(int id) => _desk?.Player(id, false);
        private static void Hear(string text) { _hand.Hear(text); while (_hand.Words.Count > 0) Hud.Toast(_hand.Words.Dequeue(), Pal.Gold, 5); }
        private static void Paid(decimal amount) { Moved += amount; Purse.Move(amount, "pot", false); _saveT = 99; /* the save must not say any longer that it is still in the pot */ }
        /// <summary>For the tests: what went from the pot into my wallet less what I put in, and what the guards took.</summary>
        internal static decimal Moved, Lost;
        /// <summary>What I did goes to the host. The host's own messages do not travel.</summary>
        private static void Send(double dt) { if (_me.State != ClientState.In) return; if (_again) { _again = false; _hand.Again(); } if (_hand.Out(dt, Lying, Purse.Balance) is string m) { if (_desk != null) _desk.Hear(_me.Id, m); else _me.Wish(WPot, Encoding.UTF8.GetBytes(m)); } }
        private static void Answer(double dt) { if (_desk == null) return; foreach (var p in _host.Players) { string m = _desk.Out(p.Id, dt); if (m == null) continue; if (p.Id == _me.Id) Hear(m); else _host.Tell(p.Id, TPot, Encoding.UTF8.GetBytes(m)); } }

        // ---- every picture

        private static Station At => (GameRoot.Mode as GuestMode)?.At;
        /// <summary>My chips on any table now, whoever owns them.</summary>
        internal static decimal Lying { get { decimal d = _me.OnTables; var s = At; if (s != null) d = Math.Max(d, s.OnTable); foreach (var t in Friends.Tables) if (t.Waiting != 0) d = Math.Max(d, 1); return d; } }
        private static bool Still { get { var s = At; return (s == null || s.CanLeave && !s.Busy) && Lying == 0; } }
        /// <summary>Before my money is told to the host. While the picture runs, chips come and go as I want to carry them.</summary>
        internal static void Tick(float dt)
        {
            if (_hand == null) return; bool line = _me.State == ClientState.In, still = Still; decimal lost = _hand.Lost; _hand.Step(dt, still && line && GuestMob.Calm, still); Lost += _hand.Lost - lost;
            if (_desk != null) { foreach (var p in _host.Players) { _desk.Player(p.Id, p.Id == _me.Id); _desk.Away(p.Id, p.Away); int n = GuestMob.CaughtOf(p.Id); if (n < 0) continue; if (_caught.TryGetValue(p.Id, out int was) && n > was) _desk.Caught(p.Id); _caught[p.Id] = n; } }
            HouseRules.PotIs(_desk != null ? Worth : _hand.Page.On ? _hand.Page.Worth : 0); if (_hand.In) Send(dt); if (_desk != null) { _desk.Tick(dt); Answer(dt); if (_desk.Wrong != _wrong) { _wrong = _desk.Wrong; Debug.LogError("FAILED pot: " + _desk.WhatWrong); } }
            while (_hand.Words.Count > 0) Hud.Toast(_hand.Words.Dequeue(), Pal.Lose, 6); if ((_saveT += dt) > .5f && Home != _saved) { _saveT = 0; Session.Save(); }
        }
        private static int _wrong;
        /// <summary>After my money was told: the host may look at my wallet again only when it knows it.</summary>
        internal static void After() { if (_hand != null && !_hand.In) Send(Time.unscaledDeltaTime); }
        /// <summary>The last words before the end. False: somebody has not heard everything yet.</summary>
        internal static bool Last() { if (_hand == null) return true; Send(.05); Answer(.05); return _desk != null ? _desk.Quiet : !_hand.In || _hand.Settled; }

        // ---- money

        /// <summary>A round is over. True: it was played with chips of the team, the own wallet has nothing to do with it.</summary>
        internal static bool Round(decimal staked, decimal returned)
        {
            if (!In) return false; if (!_hand.Round(staked, returned)) Debug.LogError($"FAILED pot: more lost than carried, {staked} for {returned}"); if (_desk != null) Send(0); return true;
        }
        /// <summary>The own money of a friend at the host, null = plays with it, then the account says it.</summary>
        internal static decimal? OwnOf(int player) => _desk?.OwnMoney(player);
        internal static decimal PartOf(int player) => _desk == null ? 0 : _desk.Pot.PartOf(player);
        internal static decimal Worth => _desk == null ? 0 : _desk.Pot.Worth;

        // ---- the page asks, or a robot

        /// <summary>Why I can not put money in, take it out or leave now; "" = I can.</summary>
        public static string Wait => _hand == null ? "Only while you play with friends" : _me.State != ClientState.In ? "Wait for the connection" : !Still ? "Finish your round first" : GuestMob.On && GuestMob.Hunted ? "Not while they are after you" : !GuestMob.Calm || Encounters.Holds ? "Somebody is talking to you" : ""; /* otherwise a pursued player would quickly bring the chips or the own money to safety */
        public static Reply Switch(bool on) { if (_desk == null) return Reply.No("Only the host can do that"); if (!Still) return Reply.No("Not while a bet is open. Finish the round first."); Send(0); return _desk.Switch(on, _host.Players.Any(p => (_host.AccountOf(p.Id)?.OnTables ?? 0) > 0)); }
        /// <summary>The most that can be put in: whole dollars, or everything.</summary>
        public static decimal Most => Math.Max(0, Purse.Balance);
        /// <summary>Puts money in. Nothing is enough for somebody with an empty wallet: that one plays along without a share.</summary>
        public static bool Join(decimal amount)
        {
            if (Wait != "" || amount < 0 || amount == 0 && In || amount > Most || !_hand.Join(Friends.NameOf(_me.Id), amount)) return false; if (_desk != null) Send(0); /* the pot has it before the wallet is saved without it */ amount = Math.Floor(amount * 100) / 100; Moved -= amount; Purse.Move(-amount, "pot", false); return true;
        }
        public static void Carry(int level) => _hand?.Carry(level);
        public static bool Leave() { if (Wait != "" || !In || Leaving) return false; _hand.Leave(); return true; }
        /// <summary>For the tests: the host has everything that I did.</summary>
        internal static bool Settled => _hand == null || _hand.Settled;
    }

    public static partial class GuestMob
    {
        /// <summary>The mirror of a friend needs it as well, or the lift there says that the floor is closed.</summary>
        internal static void PotIs(decimal worth) { if (_mob != null) _mob.Floors.Pot = worth; }
        /// <summary>Nobody is after me and nobody talks to me: chips may change hands. Otherwise a pursued player would quickly put everything back.</summary>
        internal static bool Calm => !On || !Hunted && My.Talk == null && _guard == null;
        /// <summary>How often this player has been caught, -1 = nobody counts now (quiet house, or the player is not in the story yet).</summary>
        internal static int CaughtOf(int player) { if (_mob == null || Remote) return -1; foreach (var p in _mob.Players) if (p.Number == player) return p.TimesCaught; return -1; }
        /// <summary>For the tests: a friend in a house without a mob, and back.</summary>
        internal static void TestQuiet(bool on) { Stop(); if (!on) Begin(); }
        /// <summary>For the tests: the first card has been read.</summary>
        internal static void NoCard() { _card = Card.None; if (_slot != null) _slot.State["mob_told"] = "1"; }
    }
}
