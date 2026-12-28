using System;
using Casino.Core;

namespace Casino.Net
{
    /// <summary>A shared table for one player alone, without a host and without messages: single player uses the same table and the same drawing as friends do.</summary>
    public sealed class OwnTable : ITableRoom
    {
        public const int Me = 1; private readonly SharedTable _t; private readonly IRng _rng; private readonly Account _money = new Account(); private double _now = 1;
        public TableState State { get; private set; } /// <summary>Something impossible happened, the stake went back.</summary>
        public event Action<Exception>? Failed;
        public OwnTable(SharedTable t, IRng rng) { _t = t; _rng = rng; t.Room = this; State = t.State(Me); }
        double ITableRoom.Now => _now; IRng ITableRoom.Rng => _rng; uint ITableRoom.Ms(double s) => (uint)(s * 1000); void ITableRoom.Failed(SharedTable t, Exception e) => Failed?.Invoke(e);

        /// <summary>The table goes on by so many seconds. money = all the player has, also what lies here.</summary>
        public void Pump(double dt, decimal money) { _now += dt; _money.Balance = money; _t.Pump(); News(); }
        public string? Sit(int seat, string name, decimal money) { _money.Balance = money; var no = _t.Sit(seat, Me, name, _money); News(); return no; }
        /// <summary>The player gets up; a running round is played to its end at once, so that the shoe goes on from there.</summary>
        public void GetUp() { var s = _t.Of(Me); if (s != null) _t.GetUp(s); for (int i = 0; i < 400 && _t.Phase != TablePhase.Waiting; i++) { _now += 30; _t.Pump(); } News(); }
        public string? Bet(int a, decimal amount) => Do(new TableAct { Op = TableOp.Bet, A = a, Amount = amount });
        public string? Act(int what) => Do(new TableAct { Op = TableOp.Act, A = what });
        public string? Ready(bool yes = true) => Do(new TableAct { Op = TableOp.Ready, A = yes ? 1 : 0 });
        private string? Do(TableAct a) { var s = _t.Of(Me); if (s == null) return "Not at the table"; a.Step = _t.Step; var no = _t.Act(s, a); News(); return no; }
        private void News() { if (!_t.Dirty) return; _t.Dirty = false; State = _t.State(Me); }
    }
}
