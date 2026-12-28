using Casino.Core;
using Casino.Manager;
using Casino.Mob;

namespace Casino.Manager.Tests;

/// <summary>What the owner of a trial house does about the family.</summary>
internal enum Care { NoFamily, None, Watchful }

/// <summary>One house run by a simple bot over many days, with or without the family. Used by the tests and by the balance runs.</summary>
internal sealed class FamilyTrial
{
    public ManagerGame G = null!; public FamilyGame? F; private Lbc.FamilyHouse _h = null!; private readonly Care _care; private readonly bool _repairs; private readonly SeededRng _rng; private readonly string[] _wish; private readonly FloorPlan _plan;
    public readonly SortedDictionary<string, decimal> By = new(); public int Nights; public int BrokeOn; public decimal Low = decimal.MaxValue, WorstNight, WorstVisitor, Bets; private readonly decimal _start;
    /// <summary>Cash and what was paid for games, so that a house that has just bought a table does not look poor.</summary>
    public decimal Worth => G.Finance.Cash - G.Finance.Loan - G.Finance.Total[EntryKind.GameBought] - G.Finance.Total[EntryKind.GameSold];
    public decimal Earned => Worth - _start;

    public FamilyTrial(FloorPlan plan, int seed, Care care, bool middle, bool light = false, bool repairs = true)
    {
        _repairs = repairs;
        _plan = plan; _care = care; _rng = new SeededRng(seed * 77 + 5); G = ManagerGame.New(plan, new SeededRng(seed));
        if (middle) { G.Finance.Cash = 160_000; G.ChangeReputation(3 - G.Reputation); }
        foreach (string id in middle ? new[] { "blackjack-1", "blackjack-2", "roulette-1", "baccarat-1", "craps-1", "slot-1", "slot-2", "slot-3", "slot-4", "slot-5", "slot-6" } : new[] { "blackjack-1", "roulette-1", "slot-1", "slot-2", "slot-3" }) if (!G.BuyGame(id).Ok) throw new InvalidOperationException(id);
        for (int i = 0; i < 2; i++) if (G.Candidates.FirstOrDefault(c => c.Role == StaffRole.Dealer) is { } d) if (!G.Hire(d.Id).Ok) break;
        _wish = middle ? new[] { "blackjack-3", "roulette-2", "slot-7", "slot-8" } : new[] { "blackjack-2", "baccarat-1", "craps-1" };
        _h = new Lbc.FamilyHouse(G); if (care != Care.NoFamily) F = FamilyGame.New(new SeededRng(seed + 100), _h, light); _start = Worth;
    }

    public void Run(int days) { for (int day = 0; day < days && G.Phase != GamePhase.Lost && (F is null || F.Ending == FamilyEnding.None); day++) Day(); }

    private void Day()
    {
        Cards(); if (F != null) { if (_care == Care.Watchful) Shop(); if (F.DaysToEnvelope == 0 && G.Finance.Cash > F.EnvelopeAsked) F.FillEnvelope(1, F.EnvelopeAsked - F.Envelope); }
        if (G.Phase == GamePhase.Closed) G.StartNextDay();
        foreach (var id in _wish) if (!G.Plot(id)!.Owned && G.Finance.Cash > 25000) G.BuyGame(id);
        while (G.Staff.Count(m => m.Role == StaffRole.Dealer) < G.Plots.Count(p => p.Owned && p.Kind != GameKind.Slot) + 1 && G.Candidates.FirstOrDefault(c => c.Role == StaffRole.Dealer) is { } d) if (!G.Hire(d.Id).Ok) break;
        foreach (var r in new[] { StaffRole.Bartender, StaffRole.Cleaner }) if (G.Staff.All(m => m.Role != r) && G.Candidates.FirstOrDefault(c => c.Role == r) is { } n) G.Hire(n.Id);
        if (_repairs) foreach (var p in G.Plots) if (p.Owned && p.Condition < 70 && G.Finance.Cash > 2000) G.RepairGame(p.Id);
        G.OpenDoors(); int steps = 0, guard = 0; decimal before = G.Finance.Total[EntryKind.Family];
        while (G.Phase == GamePhase.Open)
        {
            if (++guard > 100000) throw new InvalidOperationException($"stuck day {G.Day} minute {G.Minute} decision {G.PendingDecision?.Kind} {G.PendingDecision?.Options.Count} guests {G.Guests.Count}");
            if (G.PendingDecision is { } q) G.Decide(_rng.Next(0, q.Options.Count));
            double m = G.Minute; G.Tick(.5); if (F == null) continue;
            if (_h.Follow(F, G.Minute - m) != null) { Nights++; foreach (var b in _h.Booked) By[b.Key] = By.GetValueOrDefault(b.Key) + b.Value; } Cards();
            if (++steps % 40 == 0 && F.IsOpen) { foreach (var v in F.Visitors) WorstVisitor = Math.Max(WorstVisitor, v.Tonight); if (_care == Care.Watchful) Floor(); }
        }
        if (F != null) WorstNight = Math.Min(WorstNight, G.Finance.Total[EntryKind.Family] - before);
        Bets += G.LastReport!.Handle; Low = Math.Min(Low, G.Finance.Cash); if (BrokeOn == 0 && G.Finance.Cash < 0) BrokeOn = G.Reports.Count;
    }

    /// <summary>Two pairs of eyes from the start, the rest when there is money for it.</summary>
    private void Shop()
    {
        int Count(SoldierRole r) => F!.People.Count(p => p.Role == r); decimal cash = G.Finance.Cash; bool rich = cash > 60000;
        foreach (var c in F!.Candidates.ToList()) if (c.Skill >= 3 && (c.Role == SoldierRole.Scout && Count(c.Role) < (rich ? 2 : 1) || c.Role == SoldierRole.PitBoss && Count(c.Role) < 1 || rich && c.Role is SoldierRole.Guard or SoldierRole.Fixer && Count(c.Role) < 1)) F.Hire(1, c.Id);
        foreach (var gear in new[] { Gear.MoreCameras, Gear.FaceFiles, Gear.DoorPhotos, Gear.ShuffleMachines, Gear.MarkedChips, Gear.TableScale }) if (!F.Owns(gear) && cash > FamilyGame.Of(gear).Price + 60000) { F.Buy(1, gear); break; }
        foreach (var v in new[] { Venture.StreetParking, Venture.BackRoomGame, Venture.SecondFloor }) if (!F.Runs(v) && G.Finance.Cash > FamilyGame.Of(v).Price + 15000) F.Start(1, v);
        if (F.RaidWarning != 0) F.TidyUp(1); if (F.Heist != null) foreach (var p in F.People.Where(p => p.Role == SoldierRole.Guard)) F.GuardVault(1, p.Id, true);
    }

    /// <summary>Every twenty house minutes: send somebody after the one with most evidence, and act only on a good case.</summary>
    private void Floor()
    {
        foreach (var v in F!.Visitors.Where(v => v.Here).ToList())
        {
            double e = F.Evidence(v.Id); if (e >= 58) F.Do(1, v.Id, F.Law > 45 ? Measure.Police : v.Proven || e > 75 ? Measure.BackRoom : Measure.Bar); else if (e >= 30 && _rng.NextDouble() < .15) F.Do(1, v.Id, v.Game == Game.Blackjack ? Measure.Drinks : Measure.Trap);
        }
        if (F.Visitors.Where(v => v.Here).OrderByDescending(v => F.Evidence(v.Id)).FirstOrDefault() is { } hot && F.People.FirstOrDefault(p => p.Role == SoldierRole.Scout) is { } s && s.Watches != hot.Id) F.Watch(1, s.Id, hot.Id);
    }

    private void Cards() { while (F?.Card is { } c) if (c.Over) F.CloseCard(1); else { var o = F.CardOptions; F.AnswerCard(1, o[_rng.Next(0, o.Count)].Index); } }
}
