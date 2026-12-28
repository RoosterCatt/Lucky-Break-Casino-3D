using Casino.Core;

namespace Casino.Manager;

/// <summary>
/// The owner mode. The app calls <see cref="Tick"/> with game minutes, reads the properties and draws them, and passes
/// the player's wishes on through the commands. Use it from one thread.
/// </summary>
public sealed partial class ManagerGame
{
    private readonly FloorPlan _plan;
    private readonly GameState _s;
    private readonly ManagerRng _rng;
    private readonly RoundEngine _rounds;
    private readonly Dictionary<string, PlotState> _plotById = [];

    private ManagerGame(FloorPlan plan, GameState state)
    {
        _plan = plan;
        _s = state;
        _rng = new ManagerRng();
        _s.Luck.CopyTo(_rng.State, 0);
        _rounds = new RoundEngine(_rng);
        foreach (var p in _s.Plots) _plotById[p.Id] = p;
        CountRooms();
    }

    // ---- Start, save, load ----

    /// <summary>A new house: empty plots, some cash, a bank loan. The rng only gives the seed.</summary>
    public static ManagerGame New(FloorPlan plan, IRng rng, Difficulty difficulty = Difficulty.Normal, bool secondVersion = false)
    {
        var s = new GameState { Luck = new ManagerRng(rng).State, Difficulty = difficulty, Goals = FirstGoals(), Second = secondVersion };
        foreach (var p in plan.Plots)
            s.Plots.Add(GameState.NewPlot(p, plan));
        s.Finance.StartCash = s.Finance.Cash = difficulty switch { Difficulty.Easy => 80_000m, Difficulty.Hard => 50_000m, _ => 60_000m };
        s.Finance.Loan = 50_000m;
        var game = new ManagerGame(plan, s);
        if (secondVersion) game.Charge(BillKind.Licence, EntryKind.Licence, OpeningLicence); // so there is a bill in the phone from the first minute
        game.NewCandidates();
        game.RefreshNumbers();
        game.Tell(NewsKind.Info, "The keys are yours. The bank lent you $50,000 and wants to see it again.");
        return game;
    }

    public static ManagerGame Load(string json, FloorPlan plan)
    {
        var state = SaveText.Read<GameState>(json);
        state.FillGaps(plan);
        var game = new ManagerGame(plan, state);
        game.RefreshNumbers();
        return game;
    }

    /// <summary>The whole game as JSON, at any moment. A loaded game goes on with the same luck.</summary>
    public string Save()
    {
        _s.Luck = (ulong[])_rng.State.Clone();
        return SaveText.Write(_s);
    }

    // ---- What the app reads ----

    public Difficulty Difficulty => _s.Difficulty;
    public GamePhase Phase => _s.Phase;
    /// <summary>1 is the first day, a Monday.</summary>
    public int Day => _s.Day;
    public string Weekday => Catalog.Weekdays[(_s.Day - 1) % 7];
    /// <summary>Minutes since the doors opened, 0 to 1080.</summary>
    public double Minute => _s.Minute;
    /// <summary>The time as "21:35".</summary>
    public string Clock => ClockText(_s.Minute);
    /// <summary>Stars from 1.0 to 5.0.</summary>
    public double Reputation => _s.Stars;
    internal void StarsForTest(double stars) => _s.Stars = stars;
    internal GameState StateForTest => _s;
    /// <summary>What the town says about your odds: 1 = robbers, 0 = normal, -0.5 = generous. Moves slowly, and moves stars and guests.</summary>
    public double OddsTalk => _s.OddsTalk;
    /// <summary>0 (spotless) to 100.</summary>
    public double Dirt => _s.Dirt;
    /// <summary>True during a power cut: the app may dim the lamps.</summary>
    public bool Blackout => _s.BlackoutMinutes > 0;
    /// <summary>Five stars and no loan left. The game goes on.</summary>
    public bool Won => _s.Won;

    public IReadOnlyList<PlotState> Plots => _s.Plots;
    public IReadOnlyList<StaffMember> Staff => _s.Staff;
    /// <summary>People who would like a job today.</summary>
    public IReadOnlyList<StaffMember> Candidates => _s.Candidates;
    /// <summary>Everybody in the house. The list changes only inside Tick and the commands.</summary>
    public IReadOnlyList<Guest> Guests => _s.Guests;
    public Finance Finance => _s.Finance;
    public CreditPolicy CreditPolicy => _s.Credit;
    /// <summary>What a guest pays for a marker, 0.05 = 5 %.</summary>
    public decimal MarkerInterest => _s.MarkerInterest;
    public IReadOnlyList<Debtor> Debtors => _s.Debtors;
    public IReadOnlyList<RunningCampaign> Campaigns => _s.Campaigns;
    /// <summary>The card to show now, or null. There is never more than one.</summary>
    public Decision? PendingDecision => _s.Decision;
    /// <summary>What the floor can show now besides the guests: a cat, a quarrel, a film star.</summary>
    public IReadOnlyList<Incident> Incidents => _s.Incidents;
    /// <summary>All respect and police interest from answers so far. A library on top reads the change since it last looked.</summary>
    public int RespectSum => _s.Respect;
    public int LawSum => _s.Law;
    /// <summary>Nightly costs and income set by a library on top.</summary>
    public IReadOnlyList<DailyExtra> DailyExtras => _s.DailyExtras;
    public IReadOnlyList<Goal> Goals => _s.Goals;
    /// <summary>The last 200 news, oldest first.</summary>
    public IReadOnlyList<NewsItem> News => _s.News;
    /// <summary>One report for every day played, oldest first.</summary>
    public IReadOnlyList<DayReport> Reports => _s.Reports;
    public DayReport? LastReport => _s.Reports.Count > 0 ? _s.Reports[^1] : null;

    public PlotState? Plot(string id) => _plotById.GetValueOrDefault(id);
    public int UpgradeLevel(UpgradeKind kind) => _s.Upgrades[(int)kind];
    public Guest? FindGuest(int id) { foreach (var g in _s.Guests) if (g.Id == id) return g; return null; }
    public StaffMember? FindStaff(int id) { foreach (var m in _s.Staff) if (m.Id == id) return m; return null; }

    /// <summary>Metres a guest walks in one game minute when the app does not report arrivals itself.</summary>
    public double WalkSpeed { get; set; } = 4;

    /// <summary>Plot id, guest id, stake, returned.</summary>
    public event Action<string, int, decimal, decimal>? RoundPlayed;
    /// <summary>A guest came in, or has a new state or target.</summary>
    public event Action<Guest>? GuestChanged;
    /// <summary>The guest with this id is out of the door.</summary>
    public event Action<int>? GuestGone;
    public event Action<NewsItem>? NewsAdded;
    /// <summary>An incident began, or the one with this id is over. Time left is read from the list.</summary>
    public event Action<Incident>? IncidentStarted;
    public event Action<int>? IncidentEnded;
    /// <summary>A card was answered, by whom ever.</summary>
    public event Action<CardAnswer>? CardAnswered;

    public static string ClockText(double minute)
    {
        int m = (int)minute + Catalog.OpeningHour * 60;
        return $"{m / 60 % 24:00}:{m % 60:00}";
    }

    // ---- Time ----

    /// <summary>Moves the game on. Does nothing unless the doors are open. Any size is fine; big ones are cut up.</summary>
    public void Tick(double gameMinutes)
    {
        while (gameMinutes > 1e-9 && _s.Phase == GamePhase.Open)
        {
            double dt = Math.Min(gameMinutes, 0.5);
            gameMinutes -= dt;
            Step(dt);
        }
    }

    private void Step(double dt)
    {
        _s.Minute += dt;
        _s.MinutePart += dt;
        if (_s.MinutePart >= 1) { _s.MinutePart -= 1; EveryMinute(); }
        LetGuestsIn(dt);
        for (int i = _s.Guests.Count - 1; i >= 0; i--) UpdateGuest(_s.Guests[i], dt);
        foreach (var p in _s.Plots) if (p.Owned) UpdatePlot(p, dt);
        ServeAtBarAndCage(dt);
        if (_s.Minute >= Catalog.DayMinutes) CloseDoors();
    }

    private void EveryMinute()
    {
        UpdateDeliveries();
        if (_s.BlackoutMinutes > 0 && --_s.BlackoutMinutes <= 0) Tell(NewsKind.Info, "The lights are back on.");
        UpdateStaff();
        UpdateHouse();
        UpdateGuestsMinute();
        UpdateIncidents();
        UpdateDecisions();
        UpdateGoals();
        UpdateLevel();
        RefreshNumbers();
        LookAtMoney();
        _s.Peak = Math.Max(_s.Peak, _s.Guests.Count);
    }

    /// <summary>Numbers that are worked out from others and shown to the player.</summary>
    private void RefreshNumbers()
    {
        var f = _s.Finance;
        f.LoanLimit = 50_000m + 1_000m * (decimal)Math.Round(20 * (_s.Stars - 1)) + (_s.Second && _s.Day <= GentleDays ? 5_000m : 0m); // the bank helps a new house
        f.MarkersOut = _s.Guests.Sum(g => g.Debt) + _s.Debtors.Sum(d => d.Amount);
        f.FixedCostsToday = _s.Staff.Sum(m => m.Wage) + UpkeepToday() + RentToday() + InterestToday() - _s.DailyExtras.Sum(x => x.Amount);
        foreach (var p in _s.Plots) RefreshRunning(p);
    }

    private decimal CostFactor => _s.Difficulty switch { Difficulty.Easy => 0.85m, Difficulty.Hard => 1.15m, _ => 1m };
    private decimal UpkeepToday() => Math.Round(_s.Plots.Where(p => p is { Owned: true, Stored: false }).Sum(p => Catalog.Game(p.Kind).UpkeepPerDay * (1 + 0.25m * (p.Level - 1))) * CostFactor * (Gentle ? 0.5m : 1m));
    private decimal RentToday() => Gentle ? 0 : Math.Round((300 + 100 * (decimal)(_s.Stars - 1) + 40 * _s.Upgrades.Sum()) * CostFactor);
    private decimal InterestToday() => Math.Round(_s.Finance.Loan * _s.Finance.LoanRate, 2);

    // ---- The end of the day ----

    private void CloseDoors()
    {
        _s.Minute = Catalog.DayMinutes;
        if (_s.Decision is not null) Decide(_s.Decision.Options.Count - 1);
        for (int i = _s.Guests.Count - 1; i >= 0; i--) SayGoodbye(_s.Guests[i]);

        var f = _s.Finance;
        CostsOfTheDay();
        foreach (var x in _s.DailyExtras) f.Book(EntryKind.Family, x.Amount);
        CollectDebts();
        SpreadTheWord();
        StaffGoHome();
        LookAtStars();
        foreach (var p in _s.Plots)
        {
            if (p.PrivateLimit) { p.PrivateLimit = false; p.MaxBet = p.UsualMaxBet; }
            if (p.StopMinutes > 0) (p.StoppedBecause, p.StopMinutes) = (null, 0);
        }
        EndIncidents(i => !i.Lasting);

        _s.Reports.Add(MakeReport());
        f.Today = new DayBook(); // what is booked after closing belongs to tomorrow
        _s.Phase = GamePhase.Closed;
        _s.DaysBelowZero = f.Cash < 0 ? _s.DaysBelowZero + 1 : 0;
        if (_s.DaysBelowZero >= 3)
        {
            _s.Phase = GamePhase.Lost;
            Tell(NewsKind.Trouble, "Three nights without cash. The bank takes the keys. The house is lost.");
        }
        else if (_s.DaysBelowZero > 0)
            Tell(NewsKind.Trouble, _s.DaysBelowZero == 1 ? "You ended the day below zero. Two more like this and the bank closes you." : "Below zero again. One more night and the bank takes the house.");
        UpdateGoals();
        PointsForTheDay();
        UpdateLevel();
        RefreshNumbers();
        LookAtMoney();
    }

    private DayReport MakeReport()
    {
        var f = _s.Finance;
        var report = new DayReport
        {
            Day = _s.Day, Weekday = Weekday, Money = f.Today, Profit = f.Today.Profit, CashAfter = f.Cash, LoanAfter = f.Loan,
            Visitors = _s.Visitors, TurnedAway = _s.TurnedAway, PeakGuests = _s.Peak,
            AverageMood = _s.MoodCount > 0 ? _s.MoodSum / _s.MoodCount : 0, StarsBefore = _s.StarsAtOpening, StarsAfter = _s.Stars,
            Complaints = Opinions(worst: true), Praise = Opinions(worst: false),
        };
        PlotState? best = null, worst = null;
        foreach (var p in _s.Plots)
        {
            if (!p.Owned) continue;
            report.Handle += p.Today.Handle; report.Drop += p.Today.Drop; report.Win += p.Today.Win;
            if (best is null || p.Today.Win > best.Today.Win) best = p;
            if (worst is null || p.Today.Win < worst.Today.Win) worst = p;
        }
        if (best is not null) report.BestGame = $"{NameOf(best)}: {Money(best.Today.Win)}";
        if (worst is not null && worst != best) report.WorstGame = $"{NameOf(worst)}: {Money(worst.Today.Win)}";
        return report;
    }

    private static readonly string[] Bad =
    [
        "The evening was dull.", "Many had bad luck and went home sad. Better odds or a comp help.", "The odds feel mean. Change a house rule.",
        "They waited too long for a seat. Buy more games or raise the minimum bet.", "The floor is dirty. Hire a cleaner.",
        "It was too loud and too full. Music and carpet help.", "They were thirsty. Hire a bartender or improve the bar.",
        "Nobody helped them. Check your staff at the bar and the cage.", "The minimum bets are too high for them.",
        "Games were broken or worn. Hire a technician.", "The house feels plain. Upgrades help.", "They were refused a marker.", "There was trouble on the floor. A guard helps.",
    ];
    private static readonly string[] Good =
    [
        "They had fun at the games.", "Some won nicely and will tell friends.", "They like your fair odds.", "Seats were easy to find.", "The house is clean.",
        "A good buzz in the room.", "They liked the drinks.", "Your staff takes care of them.", "Fair prices.", "Games in good shape.", "The house looks and sounds good.",
        "The cage was generous.", "Trouble was handled well.",
    ];

    private IReadOnlyList<string> Opinions(bool worst)
    {
        double sign = worst ? -1 : 1, least = Math.Max(20, _s.MoodCount) * 0.5;
        return Enumerable.Range(0, _s.Moods.Length).Where(i => _s.Moods[i] * sign > least).OrderByDescending(i => _s.Moods[i] * sign)
            .Take(3).Select(i => worst ? Bad[i] : Good[i]).ToArray();
    }

    // ---- Small helpers ----

    internal static string Money(decimal amount) => (amount < 0 ? "-$" : "$") + Math.Abs(amount).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>"Blackjack 2" for the plot blackjack-2.</summary>
    internal static string NameOf(PlotState p) => $"{Catalog.Game(p.Kind).Name} {p.Id[(p.Id.LastIndexOf('-') + 1)..]}";

    /// <summary>Guests are called "Kim R.", also at the end of a sentence.</summary>
    private static string OneDot(string text) => text.Replace("..", ".");

    private void Tell(NewsKind kind, string text)
    {
        text = OneDot(text);
        var item = new NewsItem { Day = _s.Day, Minute = _s.Minute, Kind = kind, Text = text, By = _by };
        _s.News.Add(item);
        if (_s.News.Count > 200) _s.News.RemoveAt(0);
        NewsAdded?.Invoke(item);
    }

    private bool CampaignRuns(CampaignKind kind) { foreach (var c in _s.Campaigns) if (c.Kind == kind && c.StartsDay <= _s.Day) return true; return false; }
}
