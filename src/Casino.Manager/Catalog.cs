namespace Casino.Manager;

/// <summary>Price, upkeep, seats and so on for one kind of game. RoundMinutes is for a level 1 game with a rested dealer.</summary>
public sealed record GameInfo(GameKind Kind, string Name, decimal Price, decimal UpkeepPerDay, int Seats, bool NeedsDealer,
    double RoundMinutes, double Appeal, double UnlockStars, decimal MinBet, decimal MaxBet, decimal HighestLimit, double WearPerRound, string Blurb);

/// <summary>A house rule in the owner's words. Edge is the expected share of all stakes the house keeps; the tests measure it.</summary>
public sealed record RuleInfo(HouseRule Rule, string Name, string Text, double Edge);

public sealed record StaffInfo(StaffRole Role, string Name, decimal BaseWage, string Text);
public sealed record UpgradeInfo(UpgradeKind Kind, string Name, decimal Price, string Text);
public sealed record CampaignInfo(CampaignKind Kind, string Name, decimal Price, int Days, double NeedsStars, string Text);

/// <summary>How a type of guest behaves. Bet is the wish per round as a share of the money brought.</summary>
internal sealed record ArchetypeInfo(Archetype Kind, double PurseLow, double PurseHigh, double BetLow, double BetHigh,
    double StayMinutes, double Patience, double OddsSense, double Honesty, double Weight, double StarWeight, (GameKind Kind, double Weight)[] Likes);

/// <summary>All fixed numbers of the owner mode in one place.</summary>
public static class Catalog
{
    public const int MaxGuests = 90;
    public const int MaxLevel = 3;
    public const int MaxUpgradeLevel = 3;
    /// <summary>Doors open 10:00 to 04:00.</summary>
    public const double DayMinutes = 1080;
    public const int OpeningHour = 10;

    public static IReadOnlyList<GameInfo> Games { get; } =
    [
        //  kind                  name               price upkeep seats dealer round appeal stars min  max highest wear
        new(GameKind.Roulette,   "Roulette",         12000,  60, 5, true,  2.0, 1.00, 1.0,  5,  50,  500, 0.030, "Everybody knows it. Slow and steady."),
        new(GameKind.Blackjack,  "Blackjack",         9000,  50, 5, true,  1.2, 1.00, 1.0,  5, 100, 1000, 0.018, "The classic. Small edge, many hands."),
        new(GameKind.Ultimate,   "Ultimate Hold'em", 11000,  55, 5, true,  1.8, 0.80, 2.5, 10, 150, 1000, 0.025, "Poker against the house."),
        new(GameKind.Baccarat,   "Baccarat",         16000,  70, 7, true,  1.5, 0.80, 3.0, 20, 500, 5000, 0.022, "Where high rollers sit. Big swings."),
        new(GameKind.Craps,      "Craps",            14000,  70, 6, true,  3.0, 1.10, 2.0, 10, 150, 1000, 0.045, "Loud and fun. Low edge, lifts the room."),
        new(GameKind.MoneyWheel, "Money Wheel",       7000,  40, 6, true,  1.8, 0.45, 1.5,  1,  25,  500, 0.025, "High edge for small change."),
        new(GameKind.Poker,      "Poker Room",       13000,  60, 6, true,  2.5, 0.90, 2.0,  5, 100,  500, 0.030, "No risk: you take a small part of every pot."),
        new(GameKind.Keno,       "Keno Desk",         6000,  30, 4, false, 4.0, 0.40, 1.5,  1,  20,  500, 0.060, "Runs by itself. High edge, few fans."),
        new(GameKind.Bingo,      "Bingo Hall",        9000,  50, 6, true,  5.0, 0.60, 2.0,  3,  25,  500, 0.080, "Retirees love it. Needs a caller."),
        new(GameKind.Scoundrel,  "The Dungeon",       8000,  40, 1, false, 9.0, 0.50, 2.5, 10, 100,  500, 0.120, "One brave guest at a time against a deck of monsters."),
        new(GameKind.Pazaak,     "Pazaak Table",      6000,  35, 1, false, 5.0, 0.50, 2.0, 10, 100, 1000, 0.080, "One guest against the machine."),
        new(GameKind.Slot,       "Slot Machine",      3500,  18, 1, false, 0.4, 0.55, 1.0,  1,  10,  500, 0.009, "No dealer, no talk, all day long."),
    ];

    public static GameInfo Game(GameKind kind) => Games[(int)kind];

    private static readonly RuleInfo[][] RuleTable = BuildRules();

    /// <summary>The house rules to choose from for a kind of game. One entry means there is no choice.</summary>
    public static IReadOnlyList<RuleInfo> Rules(GameKind kind) => RuleTable[(int)kind];

    public static RuleInfo Rule(GameKind kind, HouseRule rule)
    {
        foreach (var r in RuleTable[(int)kind]) if (r.Rule == rule) return r;
        return RuleTable[(int)kind][0];
    }

    // Edges: roulette is exact (1/37, 2/38). The others are measured in RoundTests with the way our guests bet.
    private static RuleInfo[][] BuildRules()
    {
        var t = new RuleInfo[(int)GameKind.Slot + 1][];
        t[(int)GameKind.Roulette] =
        [
            new(HouseRule.Normal, "Double zero", "The American wheel with 0 and 00.", 0.0526),
            new(HouseRule.Friendly, "Single zero", "00 does not count and is spun again. Guests who know the game love it.", 0.0270),
        ];
        t[(int)GameKind.Blackjack] =
        [
            new(HouseRule.Normal, "Blackjack pays 3:2", "The fair way: $15 for a $10 blackjack.", 0.0165),
            new(HouseRule.Harsh, "Blackjack pays 6:5", "Only $12 for a $10 blackjack. Regulars notice.", 0.0285),
        ];
        t[(int)GameKind.Craps] =
        [
            new(HouseRule.Normal, "Single odds", "Guests may add one fair bet behind the line.", 0.0082),
            new(HouseRule.Friendly, "Full odds", "Up to 3, 4 or 5 times behind the line, paid fair.", 0.0038),
            new(HouseRule.Harsh, "No odds", "Line bets only. You keep more, players grumble.", 0.014),
        ];
        t[(int)GameKind.Slot] =
        [
            new(HouseRule.Normal, "Normal", "Pays back about 94 %.", 0.06),
            new(HouseRule.Friendly, "Loose", "Pays back about 97 %. Guests stay longer and tell friends.", 0.031),
            new(HouseRule.Harsh, "Tight", "Pays back about 89 %. Money runs out faster, and people feel it.", 0.107),
        ];
        t[(int)GameKind.Pazaak] =
        [
            new(HouseRule.Normal, "Normal house", "A fair opponent, pays 1.90 for 1.", 0.044),
            new(HouseRule.Friendly, "Easy house", "Guests win 7 of 10, each win pays 1.40 for 1.", 0.034),
        ];
        t[(int)GameKind.Ultimate] = [new(HouseRule.Normal, "Standard", "The usual pay table.", 0.040)];
        t[(int)GameKind.Baccarat] = [new(HouseRule.Normal, "Standard", "5 % commission on banker wins, tie pays 8:1.", 0.019)];
        t[(int)GameKind.MoneyWheel] = [new(HouseRule.Normal, "Standard", "54 segments, up to 40:1.", 0.17)];
        t[(int)GameKind.Poker] = [new(HouseRule.Normal, "Standard", "5 % of every pot, at most $5.", 0.04)];
        t[(int)GameKind.Keno] = [new(HouseRule.Normal, "Standard", "The usual pay table.", 0.27)];
        t[(int)GameKind.Bingo] = [new(HouseRule.Normal, "Standard", "Pays by how fast the line comes.", 0.104)];
        t[(int)GameKind.Scoundrel] = [new(HouseRule.Normal, "Standard", "Pays by how deep the guest gets.", 0.31)];
        return t;
    }

    public static IReadOnlyList<StaffInfo> Staff { get; } =
    [
        new(StaffRole.Dealer, "Dealer", 130, "Runs a table. A table without one is closed. Dealers need breaks."),
        new(StaffRole.Technician, "Technician", 160, "Repairs worn and broken games, day and night."),
        new(StaffRole.Guard, "Guard", 120, "Spots cheats and calms trouble."),
        new(StaffRole.Bartender, "Bartender", 110, "Serves drinks. Thirsty guests leave early."),
        new(StaffRole.Clerk, "Cage clerk", 120, "Works at the cashier. Without one there are no markers."),
        new(StaffRole.Cleaner, "Cleaner", 80, "Keeps the floor clean."),
        new(StaffRole.PitBoss, "Pit boss", 220, "Looks after dealers and gives unlucky good guests a comp."),
    ];

    public static StaffInfo StaffFor(StaffRole role) => Staff[(int)role];

    /// <summary>Prices are for level 1; level 2 costs twice, level 3 three times as much.</summary>
    public static IReadOnlyList<UpgradeInfo> Upgrades { get; } =
    [
        new(UpgradeKind.Bar, "Better bar", 5000, "Faster service, better drinks, more income from the bar."),
        new(UpgradeKind.Cameras, "Cameras", 6000, "Cheats and card counters are found sooner."),
        new(UpgradeKind.Air, "Fresh air", 5000, "Guests and staff tire more slowly."),
        new(UpgradeKind.Music, "Live music", 4000, "Lifts the mood and covers the noise."),
        new(UpgradeKind.Carpet, "New carpet", 5000, "Looks better and hides dirt."),
        new(UpgradeKind.Neon, "Neon sign", 6000, "More people see you from the street."),
    ];

    public static UpgradeInfo Upgrade(UpgradeKind kind) => Upgrades[(int)kind];

    public static IReadOnlyList<CampaignInfo> Campaigns { get; } =
    [
        new(CampaignKind.Flyers, "Flyers", 400, 2, 1.0, "About 15 % more guests for 2 days."),
        new(CampaignKind.Radio, "Radio", 1800, 4, 1.5, "About 25 % more guests for 4 days."),
        new(CampaignKind.FreeDrinks, "Free drinks night", 600, 1, 1.0, "Today every drink is on the house. More guests, better mood, more drunks."),
        new(CampaignKind.SlotTournament, "Slot tournament", 1200, 1, 1.5, "Today slot fans come in crowds. You need free machines."),
        new(CampaignKind.WhaleInvitation, "Whale invitation", 3000, 1, 3.0, "Two chances in three that a very rich guest comes today. He can win big too."),
    ];

    public static CampaignInfo Campaign(CampaignKind kind)
    {
        if ((int)kind < Campaigns.Count) return Campaigns[(int)kind];
        var m = Marketing.Of(kind);
        return new CampaignInfo(kind, m.Name, m.Price, m.Days, m.NeedsStars, m.Text);
    }

    // Weight: how common at one star. StarWeight: added for each further star.
    internal static readonly ArchetypeInfo[] Guests =
    [
        new(Archetype.Tourist, 80, 350, 0.025, 0.05, 150, 12, 0.5, 0.75, 40, 0,
            [(GameKind.Slot, 4), (GameKind.Roulette, 3), (GameKind.Blackjack, 2), (GameKind.MoneyWheel, 1.5), (GameKind.Craps, 1), (GameKind.Keno, 0.5), (GameKind.Pazaak, 1), (GameKind.Scoundrel, 1)]),
        new(Archetype.Regular, 120, 500, 0.02, 0.045, 190, 10, 1.4, 0.88, 28, 2,
            [(GameKind.Blackjack, 4), (GameKind.Craps, 2), (GameKind.Poker, 3), (GameKind.Ultimate, 2), (GameKind.Slot, 2), (GameKind.Roulette, 1), (GameKind.Pazaak, 1.5), (GameKind.Scoundrel, 1), (GameKind.Baccarat, 0.5)]),
        new(Archetype.Retiree, 60, 220, 0.015, 0.03, 220, 16, 0.9, 0.95, 24, 0,
            [(GameKind.Slot, 6), (GameKind.Bingo, 5), (GameKind.Keno, 3), (GameKind.MoneyWheel, 1)]),
        new(Archetype.HighRoller, 2500, 9000, 0.02, 0.05, 170, 5, 1.3, 0.85, 0.2, 1.4,
            [(GameKind.Baccarat, 5), (GameKind.Blackjack, 3), (GameKind.Craps, 2), (GameKind.Ultimate, 2), (GameKind.Roulette, 1.5), (GameKind.Poker, 1.5)]),
        new(Archetype.PartyGroup, 100, 400, 0.04, 0.09, 110, 7, 0.4, 0.65, 10, 2,
            [(GameKind.Craps, 5), (GameKind.Roulette, 4), (GameKind.MoneyWheel, 2), (GameKind.Slot, 2), (GameKind.Blackjack, 1)]),
        new(Archetype.CardCounter, 1500, 4000, 0.008, 0.015, 260, 14, 0, 0.9, 0.6, 0.5, [(GameKind.Blackjack, 1)]),
        new(Archetype.Cheat, 200, 700, 0.04, 0.08, 120, 12, 0, 0.1, 1.0, 0.3,
            [(GameKind.Roulette, 3), (GameKind.Craps, 2), (GameKind.Blackjack, 2), (GameKind.Baccarat, 1)]),
        new(Archetype.Whale, 40000, 110000, 0.02, 0.04, 200, 4, 1.0, 0.9, 0, 0,
            [(GameKind.Baccarat, 5), (GameKind.Blackjack, 2), (GameKind.Roulette, 1)]),
    ];

    /// <summary>Guests of the week: Monday is quiet, Friday and Saturday are full.</summary>
    internal static readonly double[] WeekdayFactor = [0.85, 0.85, 0.95, 1.0, 1.25, 1.35, 1.05];
    internal static readonly string[] Weekdays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];

    /// <summary>How busy each hour is from 10:00 on, mean 1.</summary>
    internal static readonly double[] HourFactor = [0.4, 0.5, 0.7, 0.8, 0.8, 0.9, 1.0, 1.1, 1.3, 1.5, 1.7, 1.8, 1.7, 1.4, 1.1, 0.7, 0.4, 0.2];
}
