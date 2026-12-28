namespace Casino.Manager;

public sealed partial class ManagerGame
{
    private static List<Goal> FirstGoals() =>
    [
        G("slot", "Buy your first slot machine", "Slots run by themselves. Pick a plot in Slot Alley.", 500),
        G("table", "Buy a table", "Blackjack and roulette are what most people look for.", 500),
        G("dealer", "Hire a dealer", "A table without a dealer stays closed.", 500),
        G("open", "Open the doors", "Guests come from ten in the morning to four at night.", 500),
        G("team", "Hire a bartender and a cleaner", "Thirst and dirt drive people away.", 500),
        G("guests20", "20 guests at the same time", "More different games bring more people. Flyers help too.", 1000, 20),
        G("profit", "End a day with a profit", "Watch the wages and the upkeep, not only the games.", 1000),
        G("variety", "Own 4 different kinds of game", "Every guest has a favourite.", 1500, 4),
        G("stars2", "Reach 2 stars", "Happy guests tell their friends when they go home.", 2500, 2),
        G("level2", "Raise a game to level 2", "Faster rounds, more appeal, higher limits.", 1500),
        G("guests40", "40 guests at the same time", "Enough seats, enough drinks, and a clean floor.", 2000, 40),
        G("profit5000", "Earn $5,000 in one day", "Friday and Saturday are your best chance.", 4000, 5000),
        G("stars3", "Reach 3 stars", "Upgrades of the house count for the stars too.", 5000, 3),
        G("whale", "Welcome a whale", "With 3 stars you can invite one.", 4000),
        G("loan", "Pay off the bank loan", "No loan, no interest.", 10000),
        G("stars5", "A five-star house without a loan", "Fair odds, happy staff, every corner upgraded.", 25000, 4.75),
    ];

    private static Goal G(string id, string title, string tip, decimal reward, double needed = 1) =>
        new() { Id = id, Title = title, Tip = tip, Reward = reward, Needed = needed };

    private bool Employs(StaffRole role) => _s.Staff.Exists(m => m.Role == role);

    private double ProgressOf(Goal goal) => goal.Id switch
    {
        "slot" => _s.Plots.Exists(p => p.Owned && p.Kind == GameKind.Slot) ? 1 : 0,
        "table" => _s.Plots.Exists(p => p.Owned && Catalog.Game(p.Kind).NeedsDealer) ? 1 : 0,
        "dealer" => Employs(StaffRole.Dealer) ? 1 : 0,
        "open" => _s.Phase == GamePhase.Open || _s.Day > 1 ? 1 : 0,
        "team" => (Employs(StaffRole.Bartender) ? 0.5 : 0) + (Employs(StaffRole.Cleaner) ? 0.5 : 0),
        "guests20" or "guests40" => Math.Max(_s.Peak, _s.Guests.Count),
        "profit" => LastReport is { Profit: > 0 } ? 1 : 0,
        "variety" => KindsOwned(),
        "stars2" or "stars3" => _s.Stars,
        "level2" => _s.Plots.Exists(p => p.Owned && p.Level > 1) ? 1 : 0,
        "profit5000" => (double)Math.Max(0, LastReport?.Profit ?? 0),
        "whale" => _s.WhaleSeen ? 1 : 0,
        "loan" => _s.Finance.Loan == 0 ? 1 : 0,
        "stars5" => _s.Finance.Loan == 0 ? _s.Stars : Math.Min(_s.Stars, goal.Needed - 0.01),
        _ => 0,
    };

    private int KindsOwned()
    {
        int seen = 0, kinds = 0;
        foreach (var p in _s.Plots)
            if (p.Owned && (seen & 1 << (int)p.Kind) == 0) { seen |= 1 << (int)p.Kind; kinds++; }
        return kinds;
    }

    private void UpdateGoals()
    {
        foreach (var goal in _s.Goals)
        {
            if (goal.Done) continue;
            goal.Progress = Math.Min(goal.Needed, ProgressOf(goal));
            if (goal.Progress < goal.Needed) continue;
            goal.Done = true;
            AddPoints(PointsForGoal);
            _s.Finance.Book(EntryKind.GoalReward, goal.Reward);
            Tell(NewsKind.Goal, $"Goal reached: {goal.Title}. {Money(goal.Reward)} for you.");
            if (goal.Id != "stars5") continue;
            _s.Won = true;
            Tell(NewsKind.Goal, "Five stars and not a dollar of debt. The town has never seen a house like yours.");
        }
    }
}
