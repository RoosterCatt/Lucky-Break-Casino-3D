namespace Casino.Manager;

// Things that happen in the house: dirt, trouble, comps, debts.
public sealed partial class ManagerGame
{
    private void UpdateHouse()
    {
        double cleaning = 0.13 * ServiceSpeed(StaffRole.Cleaner);
        _s.Dirt = Math.Clamp(_s.Dirt + 0.0042 * _s.Guests.Count * LessDirt - cleaning, 0, 100);

        double guards = ServiceSpeed(StaffRole.Guard);
        bool boss = HasOnDuty(StaffRole.PitBoss);
        // Pickpockets when nobody watches.
        if (guards == 0 && _rng.Chance(0.0012 * _s.Guests.Count / 40))
        {
            decimal loss = _rng.Next(2, 9) * 50;
            _s.Finance.Book(EntryKind.FinesAndTrouble, -loss);
            MoodOfAll(MoodReason.Trouble, -2);
            Tell(NewsKind.Trouble, $"A bag is stolen near the door. You pay {Money(loss)} and say sorry. A guard would have helped.");
        }

        double find = 0.0025 * guards + (boss ? 0.002 : 0) + 0.0025 * UpgradeLevel(UpgradeKind.Cameras);
        foreach (var g in _s.Guests)
        {
            if (g.State != GuestState.Playing) continue;
            if (!g.Exposed && g.Archetype is (Archetype.Cheat or Archetype.CardCounter) && _rng.Chance(find))
                Comes(g.Archetype == Archetype.Cheat ? DecisionKind.ChipCheat : DecisionKind.CardCounter, Plot(g.TargetPlotId!), g);
            if (boss && !g.GotComp && g.Mood < 48 && g.Net < -Math.Max(150, g.StartPurse * 0.4m)) GiveComp(g);
        }
        foreach (var p in _s.Plots) if (p.IsRunning && FindStaff(p.DealerId) is { } dealer) DealerMistake(p, dealer, boss);
    }

    /// <summary>The pit boss buys a good guest with bad luck a meal: 10 % of what the guest lost, at most $400.</summary>
    private void GiveComp(Guest g)
    {
        g.GotComp = true;
        decimal comp = Math.Min(400, Math.Round(-g.Net * 0.1m));
        _s.Finance.Book(EntryKind.Comps, -comp);
        Feel(g, MoodReason.Service, 14);
        g.Energy = Math.Min(100, g.Energy + 15);
        g.Thought = "Dinner on the house? How kind.";
        if (comp >= 150) Tell(NewsKind.Guest, $"The pit boss sends {g.Name} to dinner for {Money(comp)}.");
    }

    /// <summary>Tired, new and unhappy dealers sometimes pay out too much.</summary>
    private void DealerMistake(PlotState p, StaffMember d, bool boss)
    {
        double chance = 0.0006 * (6 - d.Skill) * (d.Energy < 25 ? 2.5 : 1) * (d.Mood < 30 ? 1.5 : 1) * (boss ? 0.5 : 1);
        if (!_rng.Chance(chance)) return;
        foreach (int id in p.Seats)
        {
            if (id == 0 || FindGuest(id) is not { State: GuestState.Playing } g) continue;
            decimal amount = Math.Max(p.MinBet, Math.Round(Math.Min(p.MaxBet, g.BetWish)) * 2);
            g.Purse += amount;
            g.Net += amount;
            _s.Finance.Book(EntryKind.FinesAndTrouble, -amount);
            if (amount >= 40 || _rng.Chance(0.3))
                Tell(NewsKind.Staff, $"{d.Name} pays {g.Name} {Money(amount)} too much{(d.Energy < 25 ? ". Tired eyes." : ".")}");
            return;
        }
    }

    private void CollectDebts()
    {
        for (int i = _s.Debtors.Count - 1; i >= 0; i--)
        {
            var d = _s.Debtors[i];
            d.DaysOwed++;
            if (_rng.Chance(_s.Second ? PaysByPost(d) : d.Honesty * d.Honesty * 0.4 * (1 - (double)_s.MarkerInterest)))
            {
                _s.Finance.Book(EntryKind.MarkerRepaid, d.Amount);
                _s.Debtors.RemoveAt(i);
                if (d.Amount >= 100) Tell(NewsKind.Money, $"{d.Name} sends {Money(d.Amount)} and a thank-you card.");
            }
            else if (d.DaysOwed > (_s.Second ? DebtorStaysDays : 7))
            {
                _s.Debtors.RemoveAt(i);
                Tell(NewsKind.Money, $"{d.Name} has moved away. {Money(d.Amount)} is lost.");
            }
        }
    }

    private void MoodOfAll(MoodReason why, double change) { foreach (var g in _s.Guests) Feel(g, why, change); }
    private void ChangeStars(double by) => _s.Stars = Math.Clamp(_s.Stars + by, 1, 5);
    private int WornGames() { int n = 0; foreach (var p in _s.Plots) if (p.Owned && (p.Broken || p.Condition < 30)) n++; return n; }
}
