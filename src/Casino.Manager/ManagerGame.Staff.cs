namespace Casino.Manager;

public sealed partial class ManagerGame
{
    // ---- People ----

    /// <summary>What a person of this skill asks for. Better houses are expected to pay more.</summary>
    internal decimal FairWage(StaffMember m) =>
        Catalog.StaffFor(m.Role).BaseWage * (0.8m + 0.12m * m.Skill) * (1 + 0.06m * (decimal)(_s.Stars - 1)) * CostFactor;

    private void NewCandidates()
    {
        _s.Candidates.Clear();
        foreach (var info in Catalog.Staff) AddCandidate(info.Role);
        for (int i = 0; i < 3; i++) AddCandidate(StaffRole.Dealer);
        AddCandidate((StaffRole)_rng.Next(1, Catalog.Staff.Count));
    }

    private void AddCandidate(StaffRole role)
    {
        double r = _rng.NextDouble();
        var m = new StaffMember
        {
            Id = _s.NextId++, Name = Names.Staff(_rng), Role = role, Look = _rng.Next(0, int.MaxValue), Mood = _rng.Range(60, 80),
            Skill = r < 0.35 ? 1 : r < 0.70 ? 2 : r < 0.92 ? 3 : 4,
        };
        if (_s.Second && role == StaffRole.Dealer && Level >= Levels.BetterDealers && m.Skill < 5) m.Skill++;
        m.Wage = Math.Round(FairWage(m) * (decimal)_rng.Range(0.95, 1.12) / 5) * 5;
        _s.Candidates.Add(m);
    }

    private bool HasOnDuty(StaffRole role)
    {
        foreach (var m in _s.Staff) if (m.Role == role && m.State == StaffState.Working) return true;
        return false;
    }

    /// <summary>All people of a role together; 1 is about one rested person of skill 2 or 3.</summary>
    private double ServiceSpeed(StaffRole role)
    {
        double sum = 0;
        foreach (var m in _s.Staff) if (m.Role == role && m.State == StaffState.Working) sum += Speed(m);
        return sum;
    }

    private static double Speed(StaffMember m) => (0.75 + 0.1 * m.Skill) * (m.Energy < 25 ? 0.8 : 1) * (m.Mood < 30 ? 0.85 : 1);

    private void StaffStartWork()
    {
        foreach (var m in _s.Staff) m.State = m.Role == StaffRole.Dealer ? StaffState.Idle : StaffState.Working;
        SomeStayHome();
        AssignDealers();
    }

    private void UpdateStaff()
    {
        double air = 1 - 0.08 * UpgradeLevel(UpgradeKind.Air);
        foreach (var m in _s.Staff)
        {
            switch (m.State)
            {
                case StaffState.Working:
                    m.Energy = Math.Max(0, m.Energy - (m.Role == StaffRole.Dealer ? 0.105 : 0.075) * air);
                    if (m.Energy < 20) m.Mood = Math.Max(0, m.Mood - 0.03);
                    break;
                case StaffState.Idle:
                    m.Energy = Math.Min(100, m.Energy + 0.2);
                    break;
                case StaffState.Break:
                    m.Energy = Math.Min(100, m.Energy + 0.7);
                    if (m.Energy >= 50) m.State = StaffState.Idle;
                    break;
            }
        }
        AssignDealers();
        Technicians();
    }

    /// <summary>Puts dealers to tables: fixed ones first, then the freshest free dealer to the table with the most appeal.
    /// Worn-out dealers go on a break and are replaced if somebody is free.</summary>
    private void AssignDealers()
    {
        if (_s.Phase != GamePhase.Open)
        {
            foreach (var p in _s.Plots) p.DealerId = 0;
            foreach (var m in _s.Staff) m.PlotId = null;
            return;
        }
        foreach (var m in _s.Staff)
        {
            if (m.Role != StaffRole.Dealer || m.State != StaffState.Working) continue;
            var at = m.PlotId is null ? null : Plot(m.PlotId);
            bool stay = at is { Owned: true, Broken: false, Stored: false } && (m.FixedPlotId is null || m.FixedPlotId == m.PlotId);
            bool rest = m.Energy < 12 || m.Energy < 30 && FreshestIdle() is { Energy: > 60 };
            if (stay && !rest) continue;
            m.State = rest ? StaffState.Break : StaffState.Idle;
            if (at is not null) at.DealerId = 0;
            m.PlotId = null;
        }
        foreach (var m in _s.Staff)
        {
            if (m is not { Role: StaffRole.Dealer, FixedPlotId: not null, State: StaffState.Idle }) continue;
            if (Plot(m.FixedPlotId) is not { Owned: true, Broken: false, Stored: false } p) continue;
            if (FindStaff(p.DealerId) is { } other) { other.State = StaffState.Idle; other.PlotId = null; }
            PutDealer(m, p);
        }
        while (true)
        {
            PlotState? empty = null;
            foreach (var p in _s.Plots)
                if (p is { Owned: true, Broken: false, Stored: false, DealerId: 0 } && Catalog.Game(p.Kind).NeedsDealer
                    && (empty is null || Catalog.Game(p.Kind).Appeal > Catalog.Game(empty.Kind).Appeal)) empty = p;
            if (empty is null || FreshestIdle() is not { } dealer) return;
            PutDealer(dealer, empty);
        }
    }

    private static void PutDealer(StaffMember m, PlotState p) { m.State = StaffState.Working; m.PlotId = p.Id; p.DealerId = m.Id; }

    private StaffMember? FreshestIdle()
    {
        StaffMember? best = null;
        foreach (var m in _s.Staff)
            if (m is { Role: StaffRole.Dealer, State: StaffState.Idle, FixedPlotId: null } && m.Energy > 25 && (best is null || m.Energy > best.Energy)) best = m;
        return best;
    }

    private void RefreshRunning(PlotState p)
    {
        bool needsDealer = Catalog.Game(p.Kind).NeedsDealer;
        p.ClosedReason = !p.Owned ? "For sale"
            : p.Stored ? HasArrived(p) ? "In its crate" : "On its way"
            : p.RepairMinutes > 0 ? "Being repaired"
            : p.Broken ? "Broken"
            : _s.Phase != GamePhase.Open ? "Doors closed"
            : p.StoppedBecause is { } why ? why
            : p.Dark ? "No power: unpaid bill"
            : needsDealer && p.DealerId == 0 ? "No dealer"
            : _s.BlackoutMinutes > 0 ? "No power" : "";
        p.IsRunning = p.ClosedReason.Length == 0;
        p.DealerSpeed = needsDealer && FindStaff(p.DealerId) is { } d ? Speed(d) * (HasOnDuty(StaffRole.PitBoss) ? 1.05 : 1) : 1;
    }

    /// <summary>Each technician looks after one game at a time: broken ones first, then the most worn.</summary>
    private void Technicians()
    {
        double hands = ServiceSpeed(StaffRole.Technician);
        int count = 0, busy = 0;
        foreach (var m in _s.Staff) if (m is { Role: StaffRole.Technician, State: StaffState.Working }) count++;
        if (count == 0) return;
        foreach (var p in _s.Plots) if (p.OwnRepair) busy++;
        while (busy < count)
        {
            PlotState? next = null;
            foreach (var p in _s.Plots)
            {
                // A worn game is done when nobody plays, or when it cannot wait.
                bool due = p is { Owned: true, Stored: false } && p.RepairMinutes <= 0 && (p.Broken || p.Condition < 42 || p.Condition < 55 && CountFree(p) == p.Seats.Length);
                if (due && (next is null || p.Broken && !next.Broken || p.Broken == next.Broken && p.Condition < next.Condition)) next = p;
            }
            if (next is null) return;
            _s.Finance.Book(EntryKind.Repairs, -Math.Round(Catalog.Game(next.Kind).Price * (decimal)(100 - next.Condition) / 100m * 0.05m));
            next.RepairMinutes = 25 / (hands / count);
            next.OwnRepair = true;
            busy++;
        }
    }

    private static void FinishRepair(PlotState p)
    {
        p.RepairMinutes = 0;
        p.OwnRepair = p.Broken = false;
        p.Condition = 100;
    }

    private void BreakDown(PlotState p)
    {
        p.Broken = true;
        p.Condition = Math.Min(p.Condition, 25);
        RefreshRunning(p);
        Tell(NewsKind.Trouble, p.Kind == GameKind.Slot ? $"{NameOf(p)} goes dark in the middle of a spin." : $"{NameOf(p)} is broken and closed.");
        if (!HasOnDuty(StaffRole.Technician) || _rng.Chance(0.25)) Comes(DecisionKind.MachineBroken, plot: p, amount: RepairPrice(p) * 2);
    }

    private void RemoveStaff(StaffMember m)
    {
        if (m.PlotId is not null && Plot(m.PlotId) is { } p) p.DealerId = 0;
        _s.Staff.Remove(m);
        AssignDealers();
        RefreshNumbers();
    }

    /// <summary>After closing: sleep, moods settle towards what the pay deserves, unhappy people may quit.</summary>
    private void StaffGoHome()
    {
        double boss = HasOnDuty(StaffRole.PitBoss) ? 4 : 0;
        for (int i = _s.Staff.Count - 1; i >= 0; i--)
        {
            var m = _s.Staff[i];
            double pay = (double)(m.Wage / FairWage(m)), tired = m.Energy < 25 ? 10 : 0;
            m.Mood += (Math.Clamp(62 + 130 * (pay - 1) - tired + boss, 0, 95) - m.Mood) * 0.25;
            m.State = StaffState.OffDuty;
            m.PlotId = null;
            m.Energy = 100;
            m.TrainedToday = false;
            m.DaysHere++;
            if (m.Mood < 28 && _rng.Chance(0.35))
            {
                Tell(NewsKind.Staff, $"{m.Name} quits. \"I can get better pay elsewhere.\"");
                _s.Staff.RemoveAt(i);
            }
        }
        foreach (var p in _s.Plots) p.DealerId = 0;
        // The cleaners do the big round at night.
        double cleaners = 0;
        foreach (var m in _s.Staff) if (m.Role == StaffRole.Cleaner) cleaners += 0.7 + 0.15 * m.Skill;
        _s.Dirt = Math.Max(0, _s.Dirt - 8 - 40 * cleaners);
    }
}
