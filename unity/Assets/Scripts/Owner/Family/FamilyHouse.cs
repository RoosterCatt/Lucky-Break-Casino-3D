using System;
using System.Collections.Generic;
using System.Linq;
using Casino.Manager;
using Casino.Mob;

namespace Lbc
{
    /// <summary>What the family (Casino.Mob) needs from the house below it (Casino.Manager), and the days of both together. No Unity in here, so that it is tested without it.</summary>
    public sealed class FamilyHouse : IHouse
    {
        public readonly ManagerGame G; private readonly List<HouseTable> _tables = new List<HouseTable>();
        public FamilyHouse(ManagerGame g) { G = g; }
        public decimal Cash => G.Finance.Cash;
        public double Stars => G.Reputation;
        /// <summary>The family books everything under one heading, so the ordinary business is the rest.</summary>
        public decimal LastProfit => G.LastReport is DayReport r ? r.Profit - r.Money[EntryKind.Family] : 0;
        public decimal DayBets => G.LastReport is DayReport d ? d.Handle : 0;
        public IReadOnlyList<HouseTable> Tables { get { _tables.Clear(); foreach (var p in G.Plots) if (p.Owned && p.IsRunning) _tables.Add(new HouseTable { PlotId = p.Id, Game = (Game)(int)p.Kind, MaxBet = p.MaxBet }); return _tables; } }
        private bool _closed; /// <summary>Money since the last morning report by reason ("Tables" = won or lost against the visitors).</summary>
        public readonly Dictionary<string, decimal> Booked = new Dictionary<string, decimal>();
        public void Book(decimal amount, string reason) { if (amount == 0) return; if (_closed) { _closed = false; Booked.Clear(); } G.BookExtra(EntryKind.Family, amount); Booked[reason] = Booked.TryGetValue(reason, out var b) ? b + amount : amount; }
        public void MoveStars(double by) => G.ChangeReputation(by);
        public void MoveMood(string plotId, double by) { if (string.IsNullOrEmpty(plotId)) G.ChangeMood(MoodReason.Trouble, by); else G.ChangeMood(plotId, MoodReason.Trouble, by); }
        public void LimitTable(string plotId, double factor) => G.LimitForTonight(plotId, factor);
        public void ShowVisitor(Visitor v) => G.HoldSeat(v.PlotId, v.Id);
        public void HideVisitor(Visitor v) => G.FreeSeat(v.Id);

        /// <summary>Opens and closes the nights of the family after those of the house. minutes = what the house has moved since the last call. Returns the morning report when a night was closed, otherwise null.</summary>
        public string Follow(FamilyGame f, double minutes)
        {
            if (f.Ending != FamilyEnding.None) return null;
            if (G.Phase == GamePhase.Open) { if (!f.IsOpen) f.OpenNight(); if (minutes > 0) f.Tick(minutes); return null; }
            if (!f.IsOpen) return null; if (minutes > 0) f.Tick(minutes); string morning = f.CloseNight().Message; _closed = true; return morning;
        }
        /// <summary>Debts the owner has given to the family: settled the next morning. Who goes and what comes of it follows from the debt and the day, so a loaded house tells the same story.</summary>
        public static List<string> CollectDebts(ManagerGame g, FamilyGame f)
        {
            var told = new List<string>(); foreach (var d in g.Debts.Where(x => x.File.WithFamily).ToList())
            {
                var rng = new Casino.Core.SeededRng(d.File.Id * 7919 + g.Day); var best = f.People.OrderByDescending(p => p.Skill).FirstOrDefault(); double skill = best?.Skill ?? 1, luck = rng.NextDouble(); string who = best?.Name ?? "The family";
                if (luck < .45 + skill * .07) { g.SettleDebt(d.File.Id, d.Amount, true, who + " talked to " + d.Name + ". Everything is paid."); f.FromHouse(1, 1.5); }
                else if (luck < .85) { decimal part = Math.Ceiling(d.Amount * (decimal)(.3 + rng.NextDouble() * .4)); g.SettleDebt(d.File.Id, part, false, who + " brought " + part.ToString("$#,0") + " from " + d.Name + ". The rest takes longer."); f.FromHouse(0, 2); }
                else { g.SettleDebt(d.File.Id, 0, true, d.Name + " has left town. That money is gone."); f.FromHouse(-1, 3); }
                told.Add(d.File.Last);
            }
            return told;
        }
        /// <summary>After loading: the chairs of the visitors, whatever the save says.</summary>
        public void Seat(FamilyGame f) { foreach (var v in f.Visitors) if (v.Here) G.HoldSeat(v.PlotId, v.Id); else G.FreeSeat(v.Id); }
        /// <summary>The family is switched off: chairs and limits back as if nobody had been here.</summary>
        public void Clear(FamilyGame f) { foreach (var v in f.Visitors) if (v.Here) { G.FreeSeat(v.Id); G.LimitForTonight(v.PlotId, 1); } }
    }
}
