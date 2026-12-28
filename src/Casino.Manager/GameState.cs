namespace Casino.Manager;

/// <summary>Everything that goes into a save.</summary>
internal sealed partial class GameState
{
    internal static readonly int Kinds = Enum.GetValues(typeof(DecisionKind)).Length;

    public ulong[] Luck { get; set; } = [];
    public Difficulty Difficulty { get; set; }
    public int Day { get; set; } = 1;
    public double Minute { get; set; }
    public double MinutePart { get; set; }
    public GamePhase Phase { get; set; }
    public double Stars { get; set; } = 1.4;
    public double OddsTalk { get; set; }
    public double Dirt { get; set; } = 10;
    public CreditPolicy Credit { get; set; }
    public decimal MarkerInterest { get; set; } = 0.05m;
    public int DaysBelowZero { get; set; }
    public bool Won { get; set; }
    public int NextId { get; set; } = 1;
    public double NextArrival { get; set; }
    public double BarWork { get; set; }
    public double CageWork { get; set; }
    public double QuietMinutes { get; set; } = 120;
    public double BlackoutMinutes { get; set; }
    public double RivalDays { get; set; }
    public int[] LastAsked { get; set; } = new int[Kinds]; // the day, per kind
    public int[] LastAnswer { get; set; } = new int[Kinds]; // the option + 1, per kind; 0 = never answered
    public int CardsToday { get; set; }
    public int CardsWanted { get; set; } = 1; // drawn every morning
    public int LastBigDay { get; set; }
    public double TalkFactor { get; set; } = 1;
    public int TalkDays { get; set; }
    public int Respect { get; set; }
    public int Law { get; set; }
    public bool WhaleComing { get; set; }
    public bool WhaleSeen { get; set; }
    public double StarsAtOpening { get; set; }

    public int Visitors { get; set; }
    public int TurnedAway { get; set; }
    public int Peak { get; set; }
    public double MoodSum { get; set; }
    public int MoodCount { get; set; }
    public double[] Moods { get; set; } = new double[(int)MoodReason.Trouble + 1];

    public Finance Finance { get; set; } = new();
    public List<PlotState> Plots { get; set; } = [];
    public List<StaffMember> Staff { get; set; } = [];
    public List<StaffMember> Candidates { get; set; } = [];
    public List<Guest> Guests { get; set; } = [];
    public List<NewsItem> News { get; set; } = [];
    public List<Goal> Goals { get; set; } = [];
    public List<RunningCampaign> Campaigns { get; set; } = [];
    public List<Debtor> Debtors { get; set; } = [];
    public int[] Upgrades { get; set; } = new int[(int)UpgradeKind.Neon + 1];
    public Decision? Decision { get; set; }
    public List<DayReport> Reports { get; set; } = [];
    public List<Story> Stories { get; set; } = [];
    public List<Incident> Incidents { get; set; } = [];
    public List<DailyExtra> DailyExtras { get; set; } = [];
    /// <summary>Things that tales remember for each other: "key", "cat".</summary>
    public List<string> Marks { get; set; } = [];

    /// <summary>A save from an older version has no value for what came later, and shorter tables. Plots new in the building are for sale.</summary>
    public void FillGaps(FloorPlan plan)
    {
        LastAsked = Longer(LastAsked);
        LastAnswer = Longer(LastAnswer);
        Stories ??= [];
        Incidents ??= [];
        DailyExtras ??= [];
        Marks ??= [];
        FillNewGaps(plan);
        foreach (var p in plan.Plots) if (!Plots.Exists(x => x.Id == p.Id)) Plots.Add(NewPlot(p, plan));

        static int[] Longer(int[]? old) { Array.Resize(ref old, Kinds); return old; }
    }

    public static PlotState NewPlot(PlotInfo p, FloorPlan plan) =>
        new() { Id = p.Id, Kind = p.Kind, Variant = p.Variant, X = p.X, Z = p.Z, Yaw = p.Yaw, Area = plan.AreaAt(p.X, p.Z), Seats = new int[Catalog.Game(p.Kind).Seats], ClosedReason = "For sale" };
}
