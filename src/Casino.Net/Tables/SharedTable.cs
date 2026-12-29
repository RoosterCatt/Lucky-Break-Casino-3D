using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Core;

namespace Casino.Net
{
    /// <summary>The money of one player as the host knows it: what was reported on joining plus everything since.</summary>
    public sealed class Account
    {
        public decimal Balance { get; internal set; }
        /// <summary>Part of the balance that lies on tables.</summary>
        public decimal OnTables { get; internal set; }
        public decimal Free => Balance - OnTables;
        internal int Number; internal readonly List<Settlement> Ledger = new List<Settlement>(); internal Action<Settlement>? Booked;
        internal void Book(string table, int round, decimal staked, decimal returned)
        {
            OnTables -= staked; Balance += returned - staked; var s = new Settlement { Number = ++Number, Table = table, Round = round, Staked = staked, Returned = returned }; Ledger.Add(s); if (Ledger.Count > 400) Ledger.RemoveAt(0); Booked?.Invoke(s);
        }
    }

    /// <summary>What a table needs from the host.</summary>
    internal interface ITableRoom { double Now { get; } IRng Rng { get; } uint Ms(double seconds); void Failed(SharedTable t, Exception e); }

    /// <summary>
    /// A table several people play at. Runs only on the host. Seats, watching, betting time, turns, leaving and coming back are
    /// here; the games decide with Casino.Core what happens. Nothing here uses a thread or the system clock.
    /// </summary>
    public abstract class SharedTable
    {
        internal const int MostSpots = 120;
        internal sealed class Seat
        {
            public readonly int No; public Seat(int no) { No = no; }
            public int Player; public string Name = ""; public Account Account = null!; public bool Away, Leaving, Ready; public decimal Held, Staked, Returned;
            public readonly Dictionary<(int a, int b), decimal> Bets = new Dictionary<(int, int), decimal>(); public List<int> Numbers = new List<int>(); public int Did; public decimal DidAmount;
            public bool Taken => Player != 0;
            /// <summary>Nobody is there to decide: the table does it at once.</summary>
            public bool Alone => Away || Leaving;
        }

        public string Id { get; } public TableKind Kind { get; } public int Index { get; internal set; }
        public double BetTime = 25, TurnTime = 20, ResultTime = 5, AloneTime = 1;
        public TablePhase Phase { get; private set; } public int Step { get; private set; } = 1; public int Round { get; protected set; }
        /// <summary>The highest bet on one spot, 0 = no limit of its own.</summary>
        public decimal Limit;
        internal readonly Seat[] Seats; internal readonly HashSet<int> Watchers = new HashSet<int>();
        internal ITableRoom Room = null!; internal double Until; internal bool Dirty = true, SeatsDirty = true; protected IRng Rng => Room.Rng;
        protected SharedTable(string id, TableKind kind, int seats) { Id = id; Kind = kind; Seats = new Seat[seats]; for (int i = 0; i < seats; i++) Seats[i] = new Seat(i); }

        // ---- what the games fill in
        /// <summary>A wish of a seated player with the right step. Returns null or the reason for no.</summary>
        internal abstract string? Do(Seat s, TableAct a);
        /// <summary>The time of the phase is over, or everybody is ready.</summary>
        internal abstract void Next();
        /// <summary>Looks whether a phase can end early. Called every pump.</summary>
        internal abstract void Check();
        /// <summary>The player gets up. True when nothing of theirs is left on the table; false keeps the seat until the round is over.</summary>
        internal abstract bool TakeOff(Seat s);
        internal virtual void SatDown(Seat s) { } /// <summary>Why nobody can sit down on this free seat now, or null.</summary>
        internal virtual string? Barred(int seat) => null;
        internal abstract void Describe(TableState t, int viewer);
        /// <summary>Something impossible happened: all stakes go back.</summary>
        internal abstract void Clear();

        // ---- phases
        internal double Left => Until - Room.Now;
        private protected void Enter(TablePhase p, double seconds, bool newStep = true) { Phase = p; if (newStep) Step++; Until = seconds > 0 ? Room.Now + seconds : 0; Dirty = true; }
        private protected void Shorten(double seconds) { if (Until == 0 || Left > seconds) { Until = Room.Now + seconds; Dirty = true; } }

        internal void Pump()
        {
            try { Check(); if (Until > 0 && Room.Now >= Until) { Until = 0; Next(); Dirty = true; } }
            catch (Exception e) { Void(e); }
        }
        private void Void(Exception e) { foreach (var s in Seats) Release(s, s.Held); Clear(); foreach (var s in Seats) { s.Bets.Clear(); s.Ready = false; } Enter(TablePhase.Waiting, 0); FreeSeats(); Room.Failed(this, e); }

        // ---- people
        internal Seat? Of(int player) { foreach (var s in Seats) if (s.Player == player && !s.Leaving) return s; return null; } // asked every frame: a loop makes no garbage
        /// <summary>Also who got up and went away while money of theirs is still in the round: they have to hear when it is settled.</summary>
        internal bool Sees(int player) { if (Watchers.Contains(player)) return true; foreach (var s in Seats) if (s.Player == player) return true; return false; }
        internal string? Sit(int no, int player, string name, Account account)
        {
            if (no < 0 || no >= Seats.Length) return "No such seat"; var s = Seats[no]; if (s.Taken) return "This seat is taken"; if (Barred(no) is { } why) return why;
            s.Player = player; s.Name = name; s.Account = account; s.Away = s.Leaving = s.Ready = false; s.Held = s.Staked = s.Returned = 0; s.Bets.Clear(); s.Numbers = new List<int>(); s.Did = 0; s.DidAmount = 0; Dirty = SeatsDirty = true; SatDown(s); return null;
        }
        internal void GetUp(Seat s) { s.Leaving = true; Dirty = SeatsDirty = true; if (TakeOff(s)) Free(s); }
        private protected void Free(Seat s) { if (s.Held != 0) Release(s, s.Held); s.Player = 0; s.Name = ""; s.Account = null!; s.Leaving = s.Away = s.Ready = false; s.Bets.Clear(); s.Numbers = new List<int>(); Dirty = SeatsDirty = true; }
        /// <summary>After a round: people who wanted to go are gone now.</summary>
        private protected void FreeSeats() { foreach (var s in Seats) if (s.Taken && s.Leaving && s.Held == 0) Free(s); }
        internal void SetAway(int player, bool away) { foreach (var s in Seats) if (s.Player == player && s.Away != away) { s.Away = away; Dirty = true; } }

        internal string? Act(Seat s, TableAct a)
        {
            if (a.Step != Step) return "Too late";
            try { var no = Do(s, a); if (no == null) Dirty = true; return no; } catch (Exception e) { Void(e); return "This round does not count"; } // every wish is checked before, so this is a mistake of ours: money back, table clean
        }

        // ---- money
        private protected bool Hold(Seat s, decimal more) { if (more < 0 || more > s.Account.Free) return false; s.Account.OnTables += more; s.Held += more; return true; }
        private protected void Release(Seat s, decimal less) { if (less == 0) return; s.Account.OnTables -= less; s.Held -= less; }
        /// <summary>Books a finished round. The stake must have been held before.</summary>
        private protected void Book(Seat s, decimal staked, decimal returned)
        {
            if (staked > s.Held) throw new InvalidOperationException("Stake was not held"); s.Held -= staked; s.Staked = staked; s.Returned = returned; s.Account.Book(Id, Round, staked, returned);
        }

        internal TableState State(int viewer)
        {
            var t = new TableState { Index = Index, Kind = Kind, Phase = Phase, Step = Step, Round = Round, Until = Until > 0 ? Math.Max(1, Room.Ms(Until)) : 0 };
            foreach (var s in Seats)
            {
                var x = new SeatState { Player = s.Player, Name = s.Name, Away = s.Away, Ready = s.Ready, Leaving = s.Leaving, Stake = s.Held, Did = s.Did, DidAmount = s.DidAmount };
                if (Phase == TablePhase.Result) { x.Staked = s.Staked; x.Returned = s.Returned; }
                foreach (var b in s.Bets) x.Bets.Add(new BetState { A = b.Key.a, B = b.Key.b, Amount = b.Value }); x.Numbers.AddRange(s.Numbers); t.Seats.Add(x);
            }
            Describe(t, viewer); return t;
        }
        internal TableInfo Info() => new TableInfo { Index = Index, Id = Id, Kind = Kind, Seats = Seats.Select(s => s.Player).ToList() };
    }

    /// <summary>Tables where everybody bets at the same time and one result counts for all.</summary>
    public abstract class BetTable : SharedTable
    {
        protected BetTable(string id, TableKind kind, int seats) : base(id, kind, seats) { }
        protected bool Open => Phase == TablePhase.Waiting || Phase == TablePhase.Betting;
        private protected virtual bool HasBets(Seat s) => s.Bets.Count > 0;

        /// <summary>Null if this bet exists and may be this high.</summary>
        internal abstract string? Allowed(Seat s, TableAct a);
        /// <summary>Bets are closed: work out the result and return how many seconds showing it takes.</summary>
        internal abstract double Run();
        /// <summary>The result is on the table: book every seat.</summary>
        internal abstract void Pay();
        /// <summary>Before the next betting time.</summary>
        internal virtual void Tidy() { foreach (var s in Seats) s.Bets.Clear(); }

        internal override string? Do(Seat s, TableAct a)
        {
            if (!Open) return "No more bets";
            switch (a.Op)
            {
                case TableOp.Bet: { if (Limit > 0 && a.Amount > Limit) return "The highest bet here is $" + Limit.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture); var no = Bet(s, a); if (no == null) s.Ready = false; return no; }
                case TableOp.Clear: TakeBack(s); s.Ready = false; return null;
                case TableOp.Ready: s.Ready = a.A == 1; return null;
                default: return "Not possible here";
            }
        }
        /// <summary>Sets a spot to an amount, 0 takes the bet away.</summary>
        internal virtual string? Bet(Seat s, TableAct a)
        {
            var key = (a.A, a.B); s.Bets.TryGetValue(key, out decimal was);
            if (a.Amount > 0) { var no = Allowed(s, a); if (no != null) return no; if (was == 0 && s.Bets.Count >= MostSpots) return "Too many bets"; }
            if (a.Amount > was) { if (!Hold(s, a.Amount - was)) return "Not enough money"; } else Release(s, was - a.Amount);
            if (a.Amount == 0) s.Bets.Remove(key); else s.Bets[key] = a.Amount; return null;
        }
        internal virtual void TakeBack(Seat s) { Release(s, s.Held); s.Bets.Clear(); }
        internal override bool TakeOff(Seat s) { if (!Open) return s.Held == 0 && Phase != TablePhase.Result; TakeBack(s); return s.Held == 0; }

        internal override void Check()
        {
            if (!Open) return; bool bets = false, all = true, any = false;
            foreach (var s in Seats) { if (!s.Taken) continue; bets |= HasBets(s); if (!s.Alone) { any = true; all &= s.Ready; } }
            if (!bets) { if (Phase == TablePhase.Betting) Enter(TablePhase.Waiting, 0, false); return; }
            if (Phase == TablePhase.Waiting) Enter(TablePhase.Betting, BetTime, false);
            if (all) Shorten(any ? .25 : 2);
        }
        internal override void Next()
        {
            switch (Phase)
            {
                case TablePhase.Betting: Round++; foreach (var s in Seats) { s.Ready = false; s.Staked = s.Returned = 0; } double show = Run(); Enter(TablePhase.Running, Math.Max(.01, show)); break;
                case TablePhase.Running: Pay(); Enter(TablePhase.Result, ResultTime); break;
                case TablePhase.Result: Tidy(); FreeSeats(); Enter(TablePhase.Waiting, 0); break;
            }
        }
    }
}
