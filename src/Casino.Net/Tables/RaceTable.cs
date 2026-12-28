using System.Collections.Generic;
using System.Linq;
using Casino.Extra;

namespace Casino.Net
{
    /// <summary>The horse race machine. A 0 = B wins (0 to 5); A 1 = the first two in any order, B = Race.PairNumber (0 to 14). Numbers = the six horses as they come in, then the number of the run. History = winner * 6 + second.</summary>
    public sealed class SharedRace : BetTable
    {
        private RaceResult? _race; private readonly List<int> _history = new List<int>(); public double RunTime = 25;
        public SharedRace(string id, int seats = 6) : base(id, TableKind.Race, seats) { }
        /// <summary>The bet for a place on the board, or null if there is none.</summary>
        public static RaceBet? BetOf(int a, int b) => a == 0 && b >= 0 && b < Race.Horses ? new RaceBet(b) : a == 1 && b >= 0 && b < Race.Pairs ? Race.PairOf(b) : (RaceBet?)null;
        /// <summary>The race in a state, or null.</summary>
        public static RaceResult? ResultOf(TableState s) => s.Numbers.Count == Race.Horses + 1 ? new RaceResult(s.Numbers.Take(Race.Horses).ToList(), s.Numbers[Race.Horses]) : null;

        internal override string? Allowed(Seat s, TableAct a) => a.Amount < 1 ? "At least $1" : BetOf(a.A, a.B) == null ? "No such bet" : null;
        internal override double Run() { _race = Race.Draw(Rng); return RunTime; }
        internal override void Pay()
        {
            var r = _race!; _history.Add(r.Winner * Race.Horses + r.RunnerUp); if (_history.Count > 20) _history.RemoveAt(0);
            foreach (var s in Seats) if (s.Bets.Count > 0) Book(s, s.Bets.Values.Sum(), s.Bets.Sum(b => Race.Returned(BetOf(b.Key.a, b.Key.b)!.Value, r, b.Value)));
        }
        internal override void Tidy() { base.Tidy(); _race = null; }
        internal override void Clear() => _race = null;
        internal override void Describe(TableState t, int viewer) { if (_race != null) { t.Numbers.AddRange(_race.Order); t.Numbers.Add(_race.Seed); } t.History.AddRange(_history); }
    }
}
