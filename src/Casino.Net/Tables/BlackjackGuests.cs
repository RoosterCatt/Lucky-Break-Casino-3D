using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Core;
using Casino.Core.Blackjack;

namespace Casino.Net
{
    /// <summary>
    /// Guests of the house at the blackjack table: real hands from the same shoe, but no account and no money that counts. The game says who sits where
    /// (<see cref="Guest"/>); here they bet, decide by basic strategy with a few mistakes and get up between two rounds. State: Bot = a guest sits there, with Bets, Hands, Staked and Returned like a player.
    /// </summary>
    public sealed partial class SharedBlackjack
    {
        /// <summary>A = 9 at any time: the guests hurry until the end of this round.</summary>
        public const int Hurry = 9;
        /// <summary>Seconds a guest thinks about one decision, and how long the first two cards take for each hand on the screens before the first guest acts.</summary>
        public double GuestTime = .7, DealTime = .65;
        private sealed class Sitter { public decimal Unit; public double Slip, BetAt; public bool Goes; }
        private readonly Sitter?[] _house = new Sitter?[8]; private bool _quick;

        /// <summary>Who sits on this chair: the usual bet of the guest, 0 = nobody. May be called all the time; somebody new plays from the next round on, somebody who goes has the hand played to the end.</summary>
        public void Guest(int seat, decimal unit)
        {
            if (seat < 0 || seat >= Seats.Length) return; var g = _house[seat];
            if (unit <= 0) { if (g == null) return; if (Plays(seat)) g.Goes = true; else Away(seat); return; }
            if (g != null) { g.Goes = false; return; } if (Seats[seat].Taken || Open && Seats.Any(s => s.Taken && s.Bets.ContainsKey((1, 0)))) return; // the second circle of somebody would move
            _house[seat] = new Sitter { Unit = unit, Slip = .02 + .08 * Rng.NextDouble() }; Dirty = true;
        }
        /// <summary>For tests: what the table knows about this chair.</summary>
        public string Knows(int seat) => seat >= Seats.Length ? "" : (_house[seat] is { } g ? " plays" + (g.Goes ? ", goes" : "") : " -") + (Seats[seat].Taken ? " taken" : "") + (Seats[seat].Bets.ContainsKey((1, 0)) ? " two circles" : "");
        /// <summary>This guest has a hand in the running round.</summary>
        public bool Plays(int seat) => seat >= 0 && seat < Seats.Length && _house[seat] != null && _box.Contains(seat);
        /// <summary>The seat whose circle is the second one of this seat: the nearest where nobody sits (open), or where nobody else plays in the running round. -1 = none.</summary>
        public static int Second(IReadOnlyList<SeatState> seats, int me, bool open) => Near(seats.Count, me, k => open ? seats[k].Player == 0 && !seats[k].Bot : seats[k].Hands.Count == 0);
        private static int Near(int n, int me, Func<int, bool> free) { for (int d = 1; d < n; d++) { if (me + d < n && free(me + d)) return me + d; if (me - d >= 0 && free(me - d)) return me - d; } return -1; }

        private bool Any { get { foreach (var g in _house) if (g != null) return true; return false; } }
        private bool House(Seat s) => _house[s.No] != null;
        private void Away(int seat) { _house[seat] = null; Seats[seat].Bets.Clear(); Dirty = true; }
        internal override string? Barred(int seat) { if (Plays(seat)) return "A guest still plays here"; if (_house[seat] != null) Away(seat); return null; }
        private protected override bool HasBets(Seat s) => s.Bets.Count > 0 || s.Ready && Any; // ready without a bet: only the guests play this round

        /// <summary>While bets are open, one after the other puts chips down.</summary>
        private void GuestBets(bool now)
        {
            bool people = false; foreach (var s in Seats) people |= s.Taken; if (!people && !now) return;
            foreach (var s in Seats)
            {
                var g = _house[s.No]; if (g == null || s.Bets.Count > 0) continue; if (g.BetAt == 0) g.BetAt = Room.Now + GuestTime * (.6 + 3 * Rng.NextDouble()); if (!now && Room.Now < g.BetAt) continue;
                s.Bets[(0, 0)] = Math.Min(Limit > 0 ? Limit : MaxBet, g.Unit * (Rng.NextDouble() < .15 ? 2 : 1)); g.BetAt = 0; Dirty = true;
            }
        }
        /// <summary>After a round: who wanted to go is gone.</summary>
        private void GuestsGo() { _quick = false; for (int i = 0; i < Seats.Length; i++) if (_house[i] is { } g) { g.BetAt = 0; if (g.Goes) Away(i); } }
        private double Thinks(bool first) => _quick ? .05 : .01 + GuestTime * (.7 + .6 * Rng.NextDouble()) + (first ? DealTime * (_box.Count + 1) : 0);

        private BlackjackAction Decides(Sitter g)
        {
            var h = _game!.CurrentHand!; var may = _game.ActionOptions(); var best = Basic(h, BlackjackHand.BlackjackValue(_game.Dealer.Cards[0]), may, _rules.DealerHitsSoft17); if (Rng.NextDouble() >= g.Slip) return best;
            if (best == BlackjackAction.Double || best == BlackjackAction.Split || best == BlackjackAction.Surrender) return h.Total < 17 ? BlackjackAction.Hit : BlackjackAction.Stand; // does not dare
            return h.IsSoft || h.Total < 12 || h.Total > 16 ? best : best == BlackjackAction.Hit ? BlackjackAction.Stand : BlackjackAction.Hit; // a wrong feeling with 12 to 16
        }
        /// <summary>Basic strategy for several decks. up = the dealer's card, 11 = ace.</summary>
        public static BlackjackAction Basic(BlackjackHand h, int up, IReadOnlyList<BlackjackAction> may, bool hitsSoft17)
        {
            int t = h.Total; bool M(BlackjackAction a) => may.Contains(a); const BlackjackAction hit = BlackjackAction.Hit, stand = BlackjackAction.Stand;
            if (M(BlackjackAction.Surrender) && !h.IsSoft && (t == 16 && up >= 9 && BlackjackHand.BlackjackValue(h.Cards[0]) != 8 || t == 15 && up == 10)) return BlackjackAction.Surrender;
            if (M(BlackjackAction.Split)) { int v = BlackjackHand.BlackjackValue(h.Cards[0]); if (v == 11 || v == 8 || v == 9 && up != 7 && up < 10 || v == 7 && up <= 7 || v == 6 && up <= 6 || v == 4 && (up == 5 || up == 6) || v <= 3 && up <= 7) return BlackjackAction.Split; }
            bool twice = M(BlackjackAction.Double);
            if (h.IsSoft) { if (t >= 19) return stand; if (twice && up <= 6 && up >= (t >= 17 ? 3 : t >= 15 ? 4 : 5)) return BlackjackAction.Double; return t == 18 && up <= 8 ? stand : hit; }
            if (twice && (t == 11 && (up <= 10 || hitsSoft17) || t == 10 && up <= 9 || t == 9 && up >= 3 && up <= 6)) return BlackjackAction.Double;
            return t >= 17 || t >= 13 && up <= 6 || t == 12 && up >= 4 && up <= 6 ? stand : hit;
        }
    }
}
