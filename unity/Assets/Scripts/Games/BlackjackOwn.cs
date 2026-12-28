using System;
using System.Collections.Generic;
using Casino.Net;
using UnityEngine;

namespace Lbc.Games
{
    /// <summary>
    /// The guests of the house at the blackjack table, and the table in single player: the same SharedBlackjack that friends play at, but in this program (OwnTable).
    /// So guests, shoe and drawing are the same alone and with friends.
    /// </summary>
    public sealed partial class Blackjack
    {
        private OwnTable _own; private SharedBlackjack _desk; private bool _demo, _company, _guests; private int _second = -1; private readonly Person[] _carried = new Person[8]; private readonly Dictionary<(int a, int b), decimal> _wish = new Dictionary<(int, int), decimal>();
        /// <summary>A table decides (the host's or the own one). Only the pictures of Demo still play by themselves.</summary>
        private bool Shared_ => Net != null || !_demo; private TableState State => Net != null ? Net.State : _own?.State;
        private SeatState MySeat { get { if (Net != null) return Net.MySeat; if (_own != null) foreach (var s in _own.State.Seats) if (s.Player == OwnTable.Me && !s.Leaving) return s; return null; } }
        private void Send(int what) { if (Net != null) Friends.Me.Act(Plot.id, what); else _own.Act(what); }
        private void Ready() { if (Net != null) Friends.Me.ReadyUp(Plot.id); else _own.Ready(); }
        private void Faster(TableState s) { if (_guests && s.Phase >= TablePhase.Insurance && s.Phase < TablePhase.Running) Send(SharedBlackjack.Hurry); }
        private static bool SitOut(Ui ui) => ui.Button(Mathf.Max(ui.W / 2 - 100, 730) + 214, ui.H - 96, 190, 66, "Sit out");

        /// <summary>The guest on this chair has cards in the running round.</summary>
        internal bool InHand(int seat) => Net != null ? Hosted.TryGetValue(Plot.id, out var t) && Friends.Host != null && t.Plays(seat) : _own != null && _desk.Plays(seat);

        private void OwnSit()
        {
            _demo = false; if (_desk == null) _desk = new SharedBlackjack(Plot.id, _rules, Mathf.Clamp(Chairs.Count, 1, 5)) { Patient = true, GuestTime = .4, DealTime = 0 /* the table waits while cards fly here */, CardTime = .01 };
            _own = new OwnTable(_desk, Session.Rng); _own.Failed += e => Debug.LogError("Blackjack " + Plot.id + ": " + e); _netRound = -1; _seenBets = true; _open = _go = _same = false; Tidy(); Crowd.Desk(this, _desk); string no = _own.Sit(PlayerSeat, "You", Session.ToBet); if (no != null) Debug.LogError("Blackjack " + Plot.id + ": " + no); Mode(_own.State, MySeat);
        }
        private void OwnLeave() { if (_own == null) return; _own.GetUp(); _own = null; for (int k = 0; k < 5; k++) _desk.Guest(k, 0); Lay(null); _go = _same = _company = _guests = false; if (_slots) { _slots = false; _second = -1; Arrange(); Paint(); } }

        public override void Tick(float dt, bool active)
        {
            if (Net != null || _own == null || !Seated) return; _desk.Limit = Floors.BetLimit(this); Crowd.Desk(this, _desk); if (Fast) { _desk.GuestTime = 0; _desk.ResultTime = .01; } else { _desk.GuestTime = .4; _desk.ResultTime = 3; }
            for (int n = Fast ? 12 : 1; n > 0; n--) { _own.Pump(Busy ? 0 : Fast ? .1 : dt, Session.ToBet); if (Busy || State.Phase != TablePhase.Turns || State.Choices.Count > 0) break; }
            NetTick(_own.State, MySeat); var mine = MySeat; if (Busy || mine == null || State.Phase > TablePhase.Betting) return;
            _wish.Clear(); foreach (var b in _bets.Spots) if (b.Amount > 0) _wish[Code(b)] = b.Amount; string no = null; for (int c = 0; c < 2; c++) { decimal has = 0; foreach (var b in mine.Bets) if (b.A == c) has = b.Amount; _wish.TryGetValue((c, 0), out decimal want); if (want != has) no = _own.Bet(c, want) ?? no; } if (no != null) { NetFix(MySeat, _own.State); Hud.Toast(no); }
        }

        /// <summary>A guest takes chips from beside the hands and lays them into the circle.</summary>
        private void PutDown(int seat, ChipStack chips)
        {
            var p = Crowd.Sitting(this, seat); if (p == null || !p.AtDesk || p.HandsBusy || Fast || !p.Go.activeInHierarchy) { Say("chip_place", .4f); return; } var to = Root.TransformPoint(At(seat, BetT)); _carried[seat] = p; p.LookAt(to, 1.4f); p.Carry(false, chips.Tr, p.OnDesk(.15f, .05f), to, null, .35f, .55f, .05f, null, () => { _carried[seat] = null; Say("chip_place", .4f); });
        }
    }
}
