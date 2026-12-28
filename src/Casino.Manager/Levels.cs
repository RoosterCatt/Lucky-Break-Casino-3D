namespace Casino.Manager;

/// <summary>One step of the house level: how many points it takes from the start, and what it opens, ready to show.</summary>
public sealed record LevelInfo(int Level, int Points, IReadOnlyList<string> Opens);

/// <summary>The house level, 1 to 40, and everything that asks for one. Only houses of the second version ask.</summary>
public static class Levels
{
    public const int Highest = 40;
    /// <summary>From here on dealers who look for work are one step better, one room may take high limits, that room may go up to four times its limits, and a second name may stand on the sign.</summary>
    public const int BetterDealers = 17, HighLimitRoom = 20, Penthouse = 36, SecondName = 40, ClubCard = 10;

    /// <summary>All points needed to be at this level: quick at first, then slower. Measured with the trial owner, see TrialTests.</summary>
    public static int PointsFor(int level) => level <= 1 ? 0 : (int)Math.Round(190 * Math.Pow(level - 1, 1.75) / 10) * 10;

    public static int LevelAt(double points)
    {
        int level = 1;
        while (level < Highest && points >= PointsFor(level + 1)) level++;
        return level;
    }

    public static int Of(GameKind kind) => kind switch
    {
        GameKind.Slot or GameKind.Roulette or GameKind.Blackjack => 1,
        GameKind.Keno or GameKind.MoneyWheel => 5,
        GameKind.Craps => 8,
        GameKind.Poker => 11,
        GameKind.Bingo => 14,
        GameKind.Ultimate => 17,
        GameKind.Baccarat => 24,
        _ => 28, // the Dungeon and Pazaak
    };

    /// <summary>The first step of an upgrade of the house. Step two asks for 9 levels more, step three for 18, at most 38.</summary>
    public static int Of(UpgradeKind kind, int step = 1)
    {
        int first = kind switch { UpgradeKind.Bar => 3, UpgradeKind.Music => 2, UpgradeKind.Carpet => 4, UpgradeKind.Air => 6, UpgradeKind.Neon => 7, _ => 11 };
        return Math.Min(38, first + 9 * (step - 1));
    }

    /// <summary>A game may be raised to level 2 from here, to level 3 from the second number.</summary>
    public static int OfGameStep(int step) => step <= 2 ? 9 : 22;

    /// <summary>When a room opens for things of your own.</summary>
    public static int OfRoom(string area) => area switch { "lounge" => 5, "poker" => 11, "den" or "cantina" => 28, _ => 1 };

    private static LevelInfo[]? _all;

    /// <summary>All 40 levels with what each one opens.</summary>
    public static IReadOnlyList<LevelInfo> All => _all ??= Build();

    private static LevelInfo[] Build()
    {
        var opens = new List<string>[Highest + 1];
        for (int i = 0; i < opens.Length; i++) opens[i] = [];
        foreach (var g in Catalog.Games) opens[Of(g.Kind)].Add(g.Name);
        opens[5].Add("Room: Keno and Bingo");
        opens[11].Add("Room: Poker Room");
        opens[28].Add("Rooms: Dungeon and Cantina");
        foreach (var u in Catalog.Upgrades) for (int step = 1; step <= Catalog.MaxUpgradeLevel; step++) opens[Of(u.Kind, step)].Add(step == 1 ? u.Name : $"{u.Name} {step}");
        opens[OfGameStep(2)].Add("Games of level 2");
        opens[OfGameStep(3)].Add("Games of level 3");
        foreach (var m in Marketing.All) opens[m.Level].Add(m.Name);
        opens[ClubCard].Add("Club card");
        opens[BetterDealers].Add("Better dealers");
        opens[HighLimitRoom].Add("A high limit room");
        opens[Penthouse].Add("Penthouse limits");
        opens[SecondName].Add("A second name on the sign");
        foreach (var g in Goods.All) opens[g.Level].Add(g.Name);
        var all = new LevelInfo[Highest];
        for (int i = 1; i <= Highest; i++) all[i - 1] = new LevelInfo(i, PointsFor(i), opens[i]);
        return all;
    }
}
