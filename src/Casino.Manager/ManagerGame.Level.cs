namespace Casino.Manager;

// House level, rooms, who did what, and the reasons for a grey button.
public sealed partial class ManagerGame
{
    internal const double PointsForGoal = 60, PointsForProfitDay = 80, PointsPerPlayMinute = 0.0035;
    /// <summary>The first week is gentle in the second version: no rent, half the power bill, and the bank lends $5,000 more.</summary>
    internal const int GentleDays = 7;

    private bool Gentle => _s.Second && _s.Day <= GentleDays;

    /// <summary>True when levels, dated bills and the new marketing count. Without it the house plays as before.</summary>
    public bool SecondVersion => _s.Second;

    /// <summary>Turns an old house into one of the second version. It keeps all it has and gets the level that fits. Nothing happens the second time.</summary>
    public CommandResult StartSecondVersion(string? who = null)
    {
        if (_s.Second) return No("That is done already.");
        _s.Second = true;
        CountRooms();
        RefreshNumbers();
        return Yes($"Your house starts at level {Level}.");
    }

    /// <summary>1 to 40.</summary>
    public int Level => Levels.LevelAt(_s.Points);
    public double Points => _s.Points;
    /// <summary>How far to the next level, 0..1; 1 at level 40.</summary>
    public double LevelProgress
    {
        get
        {
            int level = Level;
            if (level >= Levels.Highest) return 1;
            double from = Levels.PointsFor(level);
            return Math.Clamp((_s.Points - from) / (Levels.PointsFor(level + 1) - from), 0, 1);
        }
    }

    /// <summary>The house reached this level.</summary>
    public event Action<int>? LevelReached;

    internal void PointsForTest(double points) { _s.Points = points; _s.LevelTold = Level; }

    private void AddPoints(double points) => _s.Points += points;

    private void UpdateLevel()
    {
        while (_s.LevelTold < Level)
        {
            int level = ++_s.LevelTold;
            if (!_s.Second) continue;
            string opens = string.Join(", ", Levels.All[level - 1].Opens);
            Tell(NewsKind.Goal, $"Level {level}! New: {opens}.");
            Write(PhoneApp.Goals, "Your house", $"Level {level}", $"New: {opens}.");
            LevelReached?.Invoke(level);
        }
    }

    private void PointsForTheDay()
    {
        var r = _s.Reports[^1];
        if (r.Profit > 0) AddPoints(PointsForProfitDay);
        (r.LevelBefore, r.LevelAfter, r.PointsEarned) = (Levels.LevelAt(_s.PointsAtOpening), Level, _s.Points - _s.PointsAtOpening);
    }

    /// <summary>"" when the house may have it, else why not.</summary>
    private string Locked(int level, double stars)
    {
        if (_s.Second && Level < level) return $"Opens at level {level}. You are at level {Level}.";
        if (_s.Stars < stars) return $"You need {stars.ToString("0.0", Plain)} stars. You have {_s.Stars.ToString("0.0", Plain)}.";
        return "";
    }

    private static readonly System.Globalization.CultureInfo Plain = System.Globalization.CultureInfo.InvariantCulture;

    // ---- Stars that fall ----

    /// <summary>True when the stars have been too low for this kind of game for two days: high rollers, whales and regulars do not play it until they are back.</summary>
    public bool BestGuestsStayAway(GameKind kind) => _s.Second && _s.LowSince[(int)kind] > 0 && _s.Day - _s.LowSince[(int)kind] >= 2;

    /// <summary>A yellow note for this kind of game, "" when all is well.</summary>
    public string StarNote(GameKind kind)
    {
        int since = _s.LowSince[(int)kind];
        if (!_s.Second || since == 0) return "";
        string need = Catalog.Game(kind).UnlockStars.ToString("0.0", Plain);
        int left = 2 - (_s.Day - since);
        return left > 0 ? $"Below {need} stars. The best guests stay away in {(left == 1 ? "1 day" : left + " days")}." : $"Below {need} stars. The best guests stay away.";
    }

    private void LookAtStars()
    {
        if (!_s.Second) return;
        foreach (var info in Catalog.Games)
        {
            int k = (int)info.Kind;
            bool owned = false;
            foreach (var p in _s.Plots) owned |= p.Owned && p.Kind == info.Kind;
            if (!owned || _s.Stars >= info.UnlockStars) { if (_s.LowSince[k] != 0 && owned) Tell(NewsKind.Info, $"{info.Name}: the stars are back, and so are the best guests."); _s.LowSince[k] = 0; continue; }
            if (_s.LowSince[k] != 0) continue;
            _s.LowSince[k] = _s.Day;
            Write(PhoneApp.Goals, "Your house", "Stars are falling", $"{info.Name} asks for {info.UnlockStars.ToString("0.0", Plain)} stars, you have {_s.Stars.ToString("0.0", Plain)}. In two days the best guests stay away from it. It keeps running.");
        }
    }

    // ---- Who did what ----

    private string _by = "";

    /// <summary>Runs a command for an owner: news and the list of acts carry the name.</summary>
    private CommandResult Act(string? who, Func<CommandResult> command)
    {
        string before = _by;
        bool outer = before.Length == 0;
        if (!string.IsNullOrEmpty(who)) _by = who!;
        try
        {
            var result = command();
            if (result.Ok && outer && !string.IsNullOrEmpty(who))
            {
                _s.Acts.Add(new OwnerAct { Day = _s.Day, Minute = _s.Minute, Who = who!, What = result.Message });
                if (_s.Acts.Count > 100) _s.Acts.RemoveAt(0);
            }
            return result;
        }
        finally { _by = before; }
    }

    /// <summary>The last 100 things that named owners did, oldest first.</summary>
    public IReadOnlyList<OwnerAct> Acts => _s.Acts;

    // ---- Names on the sign ----

    public string HouseName => _s.HouseName;
    public string SecondName => _s.SecondName;

    public CommandResult SetHouseName(string name, string? who = null) => Act(who, () =>
    {
        name = name.Trim();
        if (name.Length is < 1 or > 24) return No("1 to 24 letters, please.");
        _s.HouseName = name;
        return Yes($"The sign says \"{name}\".");
    });

    public CommandResult SetSecondName(string name, string? who = null) => Act(who, () =>
    {
        name = name.Trim();
        if (Locked(Levels.SecondName, 0) is { Length: > 0 } why) return No(why);
        if (name.Length > 24) return No("At most 24 letters, please.");
        _s.SecondName = name;
        return Yes(name.Length == 0 ? "One name is enough." : $"\"{name}\" stands on the sign.");
    });

    // ---- Limits ----

    /// <summary>The highest bet a game may take: $500 everywhere, more with a higher level of the game before the second version, and more in the high limit room.</summary>
    public decimal HighestLimit(PlotState p)
    {
        decimal top = Catalog.Game(p.Kind).HighestLimit * p.Level;
        if (!_s.Second) return Math.Max(500, top);
        if (p.Area.Length == 0 || p.Area != _s.HighLimitRoom) return 500;
        return Math.Max(1000, top) * (Level >= Levels.Penthouse ? 4 : 1);
    }

    /// <summary>For a slot: every bet the machine really has up to its highest limit. For a table: useful steps.</summary>
    public IReadOnlyList<decimal> BetsOf(PlotState p)
    {
        decimal top = Math.Max(HighestLimit(p), p.MaxBet);
        if (p.Kind == GameKind.Slot) return RoundEngine.BetsOf(p.Variant).Where(b => b <= top).ToList();
        var steps = new List<decimal>();
        foreach (decimal s in Steps) if (s <= top) steps.Add(s);
        return steps;
    }
    private static readonly decimal[] Steps = [1, 2, 3, 5, 10, 15, 20, 25, 50, 75, 100, 150, 200, 250, 300, 400, 500, 1000, 2000, 5000, 10000, 20000, 40000, 60000];

    /// <summary>The room where limits above $500 are allowed, "" for none.</summary>
    public string HighLimitRoom => _s.HighLimitRoom;

    public CommandResult SetHighLimitRoom(string area, string? who = null) => Act(who, () =>
    {
        if (Locked(Levels.HighLimitRoom, 0) is { Length: > 0 } why) return No(why);
        if (area.Length > 0 && _plan.Area(area) is null) return No("There is no such room.");
        _s.HighLimitRoom = area;
        foreach (var p in _s.Plots) if (p.Owned && p.MaxBet > HighestLimit(p)) p.MaxBet = Math.Max(p.MinBet, HighestLimit(p));
        return Yes(area.Length == 0 ? "No high limit room." : $"{_plan.Area(area)!.Name} takes high limits now.");
    });

    // ---- Numbers of a game ----

    /// <summary>Today, the last seven days with today, and since it was bought.</summary>
    public GameNumbers NumbersOf(PlotState p)
    {
        var week = new GameStats();
        week.Add(p.Today);
        foreach (var d in p.Week) week.Add(d);
        return new GameNumbers(p.Today, week, p.Total, Catalog.Rule(p.Kind, p.Rule).Edge);
    }

    /// <summary>The money of the last days, today included: 7 for a week.</summary>
    public DayBook MoneyOfDays(int days)
    {
        var sum = new DayBook();
        bool closed = _s.Phase is GamePhase.Closed or GamePhase.Lost;
        sum.Add(_s.Finance.Today);
        for (int i = _s.Reports.Count - 1, n = closed ? 0 : 1; i >= 0 && n < days; i--, n++) sum.Add(_s.Reports[i].Money);
        return sum;
    }
}
