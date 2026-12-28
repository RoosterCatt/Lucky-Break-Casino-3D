using Casino.Core;

namespace Casino.Manager.Tests;

public enum Style
{
    /// <summary>Fair rules, full staff, invests the profit, pays the loan back step by step.</summary>
    Sensible,
    /// <summary>The same purchases, but the tightest rule at every game.</summary>
    Greedy,
    /// <summary>The same purchases, but the most generous rule at every game.</summary>
    Generous,
    /// <summary>Same first day as Sensible, then only opens the doors.</summary>
    DoesNothing,
}

/// <summary>Simple owners for the balance runs. They use only what a player can see and do.</summary>
internal static class Strategies
{
    public static readonly FloorPlan Plan = FloorPlan.FromWorldJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "world.json")));

    public static ManagerGame NewGame(int seed, Difficulty difficulty = Difficulty.Normal) => ManagerGame.New(Plan, new SeededRng(seed), difficulty);

    /// <summary>The floor in the order it is bought; "+" is a level, "!" an upgrade of the house.</summary>
    private static readonly string[] Wishes =
    [
        "moneywheel-1", "slot-5", "slot-6", "!Bar", "poker-1", "slot-7", "slot-8", "!Music", "roulette-2", "!Air", "craps-1", "pazaak-1", "!Carpet", "keno-1",
        "blackjack-2", "bingo-1", "slot-9", "slot-10", "!Neon", "baccarat-1", "!Music", "ultimate-1", "!Bar", "scoundrel-1", "+roulette-1", "+blackjack-1", "!Cameras",
        "slot-11", "slot-12", "blackjack-3", "!Air", "!Carpet", "slot-13", "slot-14", "!Neon", "+roulette-2", "+blackjack-2", "slot-15", "slot-16", "!Music", "!Air", "!Carpet", "!Bar",
        "craps-2", "blackjack-4", "+baccarat-1", "+craps-1", "!Neon", "!Cameras", "+poker-1", "+moneywheel-1", "blackjack-5",
    ];

    public static void Setup(ManagerGame g)
    {
        foreach (var id in new[] { "roulette-1", "blackjack-1", "slot-1", "slot-2", "slot-3", "slot-4" }) Assert.True(g.BuyGame(id).Ok, id);
        foreach (var role in new[] { StaffRole.Dealer, StaffRole.Dealer, StaffRole.Bartender, StaffRole.Cleaner, StaffRole.Technician }) HireBest(g, role);
    }

    private static bool HireBest(ManagerGame g, StaffRole role)
    {
        var best = g.Candidates.Where(c => c.Role == role).OrderByDescending(c => c.Skill * 30 - (double)c.Wage).FirstOrDefault();
        return best is not null && g.Hire(best.Id).Ok;
    }

    public static void Morning(ManagerGame g, Style style)
    {
        if (g.Day == 1) Setup(g);
        else if (style != Style.DoesNothing) Manage(g, style);
        if (style is Style.Greedy or Style.Generous) // games without such a rule say no
            foreach (var p in g.Plots) if (p.Owned) g.SetHouseRule(p.Id, style == Style.Greedy ? HouseRule.Harsh : HouseRule.Friendly);
    }

    private static void Manage(ManagerGame g, Style style)
    {
        int tables = g.Plots.Count(p => p.Owned && Catalog.Game(p.Kind).NeedsDealer);
        int crowd = g.LastReport!.PeakGuests;
        Need(StaffRole.Dealer, tables + tables / 4);
        Need(StaffRole.Bartender, 1 + crowd / 45);
        Need(StaffRole.Cleaner, 1 + crowd / 40);
        Need(StaffRole.Technician, 1 + g.Plots.Count(p => p.Owned) / 20);
        if (g.Day > 3) { Need(StaffRole.Guard, 1); Need(StaffRole.Clerk, 1); }
        if (g.Day > 7) Need(StaffRole.PitBoss, 1);
        if (g.Day == 5) g.SetCreditPolicy(CreditPolicy.Careful, 0.05m);
        foreach (var m in g.Staff.ToList()) if (m.Mood < 45) g.Raise(m.Id);

        // Keeps a reserve that grows with the costs, spends the rest on the next wish or the loan in turn.
        decimal reserve = 8000 + g.Finance.FixedCostsToday * 2;
        foreach (string wish in Wishes)
        {
            decimal free = g.Finance.Cash - reserve;
            if (free <= 0) break;
            if (wish[0] == '!')
            {
                var kind = Enum.Parse<UpgradeKind>(wish[1..]);
                int times = Wishes.TakeWhile(w => !ReferenceEquals(w, wish)).Count(w => w == wish);
                if (g.UpgradeLevel(kind) > times) continue;
                if (g.NextUpgradePrice(kind) > free) break;
                g.BuyUpgrade(kind);
            }
            else if (wish[0] == '+')
            {
                var p = g.Plot(wish[1..])!;
                if (!p.Owned || p.Level > 1) continue;
                if (g.UpgradePrice(p) > free) break;
                g.UpgradeGame(p.Id);
            }
            else
            {
                var p = g.Plot(wish)!;
                if (p.Owned || Catalog.Game(p.Kind).UnlockStars > g.Reputation) continue;
                if (Catalog.Game(p.Kind).Price > free) break;
                g.BuyGame(p.Id);
                if (Catalog.Game(p.Kind).NeedsDealer) HireBest(g, StaffRole.Dealer);
            }
        }
        decimal spare = g.Finance.Cash - reserve;
        if (spare > 0 && g.Finance.Loan > 0) g.Repay(Math.Floor(spare * 0.4m));
        if (g.Day % 7 == 5) g.StartCampaign(CampaignKind.Flyers);

        void Need(StaffRole role, int count) { while (g.Staff.Count(m => m.Role == role) < count && HireBest(g, role)) { } }
    }

    /// <summary>The first answer of most cards is the solid one; markers follow the clerk, limits are halved.</summary>
    public static void Answer(ManagerGame g, Style style)
    {
        if (g.PendingDecision is not { } d) return;
        g.Decide(style == Style.DoesNothing ? d.Options.Count - 1 : d.Kind switch
        {
            DecisionKind.WhaleLimit => 1,
            DecisionKind.BigMarker => d.Text.Contains("pays") ? 0 : 2,
            DecisionKind.CardCounter => 1,
            DecisionKind.PowerCut => g.Guests.Count > 25 ? 0 : 1,
            _ => 0,
        });
    }

    public static void PlayDay(ManagerGame g, Style style, double step = 0.5)
    {
        Morning(g, style);
        Assert.True(g.OpenDoors().Ok);
        while (g.Phase == GamePhase.Open) { g.Tick(step); Answer(g, style); }
    }
}
