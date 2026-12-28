namespace Casino.Manager;

// The machinery of the tales: when a card comes, what waits for later, what the floor can show.
public sealed partial class ManagerGame
{
    private const int DaysBetweenSameCard = 8;

    /// <summary>When a tale may start: not before this day, how often against the others, and whether it is a big one.</summary>
    private static readonly (DecisionKind Kind, int FromDay, double Weight, bool Big)[] Tales =
    [
        (DecisionKind.FloorFight, 3, 1.2, false), (DecisionKind.StaffRomance, 4, 1, false), (DecisionKind.StaffFeud, 3, 1, false),
        (DecisionKind.LuckyDealer, 4, 1, false), (DecisionKind.StolenPainting, 3, 0.8, false), (DecisionKind.HealthCheck, 3, 0.8, false),
        (DecisionKind.FilmStar, 4, 0.8, true), (DecisionKind.FilmShoot, 6, 0.6, true), (DecisionKind.TourBus, 2, 1, false),
        (DecisionKind.PressRumour, 3, 1, false), (DecisionKind.RivalBet, 4, 1, false), (DecisionKind.LostChild, 2, 0.9, false),
        (DecisionKind.HotMachine, 2, 1.5, false), (DecisionKind.FakeBill, 4, 1, false), (DecisionKind.BankManager, 3, 0.9, false),
        (DecisionKind.CardSystem, 3, 0.9, false), (DecisionKind.Birthday, 1, 1, false), (DecisionKind.AnonymousLetter, 3, 1, false),
        (DecisionKind.HouseCat, 1, 0.8, false), (DecisionKind.GhostRumour, 3, 0.9, false), (DecisionKind.StrikeThreat, 6, 1.2, true),
        (DecisionKind.LotteryTicket, 2, 1, false), (DecisionKind.Magician, 2, 0.9, false), (DecisionKind.Nephew, 5, 0.7, true),
        (DecisionKind.FlowerVan, 4, 0.9, false), (DecisionKind.Goose, 3, 1, false), (DecisionKind.Poaching, 5, 0.9, false),
        (DecisionKind.OldChip, 1, 1, false), (DecisionKind.SilentMinute, 5, 3, true),
    ];

    private double Now => (_s.Day - 1) * Catalog.DayMinutes + _s.Minute;
    private bool AskedLately(DecisionKind kind) => _s.LastAsked[(int)kind] != 0 && _s.Day - _s.LastAsked[(int)kind] < DaysBetweenSameCard;

    /// <summary>Goes on with what is due. Quiet outcomes happen at once; a card waits until the table is free.</summary>
    private void UpdateStories()
    {
        for (int i = 0; i < _s.Stories.Count; i++)
        {
            var s = _s.Stories[i];
            if (s.Due > Now) continue;
            if (_s.Decision is not null || _s.QuietMinutes > 0 || _s.Minute > Catalog.DayMinutes - 70) return;
            _s.Stories.RemoveAt(i);
            // People who are needed may have quit meanwhile; then the tale ends quietly.
            if (s.StaffId != 0 && FindStaff(s.StaffId) is null || s.StaffId2 != 0 && FindStaff(s.StaffId2) is null) return;
            if (s.PlotId is not null && Plot(s.PlotId) is not { Owned: true }) return;
            Turn(s, -1);
            return;
        }
    }

    /// <summary>A new tale, if there is room today. Tales not seen yet come first.</summary>
    private void StartTale()
    {
        Span<double> weights = stackalloc double[Tales.Length];
        double total = 0;
        for (int i = 0; i < Tales.Length; i++)
        {
            var t = Tales[i];
            if (_s.Day < t.FromDay || AskedLately(t.Kind) || _s.Stories.Exists(s => s.Kind == t.Kind) || t.Big && _s.Day - _s.LastBigDay < 5) continue;
            int last = _s.LastAsked[(int)t.Kind];
            total += weights[i] = t.Weight * (last == 0 ? 3 : Math.Min(1, (_s.Day - last) / 20.0));
        }
        for (int attempt = 0; attempt < 5 && total > 0; attempt++)
        {
            double r = _rng.NextDouble() * total;
            for (int i = 0; i < Tales.Length; i++)
            {
                if (weights[i] == 0 || (r -= weights[i]) >= 0) continue;
                if (Begin(Tales[i].Kind)) { if (Tales[i].Big) _s.LastBigDay = _s.Day; return; }
                total -= weights[i];
                weights[i] = 0;
                break;
            }
        }
    }

    /// <summary>Finds the people and the place for a tale and shows its first card. False if they are not here now.</summary>
    internal bool Begin(DecisionKind kind)
    {
        if (_s.Decision is not null || _s.Phase != GamePhase.Open) return false;
        var s = new Story { Kind = kind, Truth = _rng.NextDouble() };
        if (!Cast(s)) return false;
        Turn(s, -1);
        return _s.Decision is not null;
    }

    private static DecisionOption O(string text, string hint, int respect = 0, int law = 0) => new(text, hint) { Respect = respect, Law = law };

    /// <summary>Puts a step of a tale on the table.</summary>
    private string Card(Story s, string title, string text, params DecisionOption[] options)
    {
        _s.LastAsked[(int)s.Kind] = _s.Day;
        _s.CardsToday++;
        _s.Decision = new Decision
        {
            Id = _s.NextId++, Kind = s.Kind, Step = s.Step, Title = title, Text = OneDot(text), Options = options, PlotId = s.PlotId,
            GuestId = s.GuestId, StaffId = s.StaffId, Amount = s.Amount, MinutesLeft = 60, Story = s,
        };
        return "";
    }

    /// <summary>The next step comes this evening, or tomorrow if it is late.</summary>
    private void Soon(Story s, int step, double minutes)
    {
        if (_s.Minute + minutes > Catalog.DayMinutes - 90) { Days(s, step, 1); return; }
        s.Step = step;
        s.Due = Now + minutes;
        _s.Stories.Add(s);
    }

    /// <summary>The next step comes some days later. Guests have gone home by then.</summary>
    private void Days(Story s, int step, int days)
    {
        s.Step = step;
        s.GuestId = s.GuestId2 = 0;
        s.Due = (_s.Day - 1 + days) * Catalog.DayMinutes + _rng.Range(150, 700);
        _s.Stories.Add(s);
    }

    // ---- What a tale can do ----

    /// <summary>An amount that fits the house: grows with the stars, and is never more than 6 % of the cash.</summary>
    private decimal Fit(decimal amount) =>
        Math.Max(20, Math.Round(Math.Min(amount * (0.5m + 0.35m * (decimal)_s.Stars), Math.Max(100, _s.Finance.Cash * 0.06m)) / 10) * 10);

    private void Spend(EntryKind kind, decimal amount) => _s.Finance.Book(kind, -amount);
    private void Earn(decimal amount) => _s.Finance.Book(EntryKind.OtherIncome, amount);

    /// <summary>People talk: this much more or less guests for some days, from now on. The newest talk counts.
    /// Halved on purpose: with the full numbers the balance runs showed the tales making the house rich.</summary>
    private void Town(double factor, int days) => (_s.TalkFactor, _s.TalkDays) = (1 + (factor - 1) * 0.5, days);

    private static void Cheer(StaffMember? m, double by) { if (m is not null) m.Mood = Math.Clamp(m.Mood + by, 0, 100); }
    private void CheerAll(double by) { foreach (var m in _s.Staff) Cheer(m, by); }

    private void Out(Guest? g, string thought) { if (g is { State: not (GuestState.Leaving or GuestState.ThrownOut) }) ThrowOut(g, thought); }
    private void Home(Guest? g, string thought) { if (g is { State: not (GuestState.Leaving or GuestState.ThrownOut) }) Leave(g, thought); }

    /// <summary>A person of a tale walks in as a real guest, or is here already. Null when the house is full.</summary>
    private Guest? Visit(string name, int look, Archetype kind, string thought)
    {
        var g = _s.Guests.Find(x => x.Name == name && x.Look == look && x.State is not (GuestState.Leaving or GuestState.ThrownOut)) ?? AddGuest(kind, name, look);
        if (g is not null) g.Thought = thought;
        return g;
    }

    private Guest? Player(Func<Guest, bool> fits)
    {
        Guest? pick = null;
        int n = 0;
        foreach (var g in _s.Guests) if (g is { State: GuestState.Playing, Arrived: true } && fits(g) && _rng.Next(0, ++n) == 0) pick = g;
        return pick;
    }

    private StaffMember? Worker(Func<StaffMember, bool> fits)
    {
        StaffMember? pick = null;
        int n = 0;
        foreach (var m in _s.Staff) if (fits(m) && _rng.Next(0, ++n) == 0) pick = m;
        return pick;
    }

    private PlotState? Place(Func<PlotState, bool> fits)
    {
        PlotState? pick = null;
        int n = 0;
        foreach (var p in _s.Plots) if (p.IsRunning && fits(p) && _rng.Next(0, ++n) == 0) pick = p;
        return pick;
    }

    private string At(string? plotId) => plotId is not null && Plot(plotId) is { } p ? NameOf(p) : "the bar";
    private void NewPerson(Story s) => (s.Name, s.Look) = (Names.Guest(_rng), _rng.Next(1, int.MaxValue));

    // ---- What the floor can show ----

    private void Show(IncidentKind kind, IncidentPlace place, double minutes, string text, string? plotId = null, int[]? guests = null, int[]? staff = null, bool lasting = false)
    {
        EndIncident(kind);
        var spot = PlaceOf(place switch { IncidentPlace.Plot => TargetKind.Plot, IncidentPlace.Bar => TargetKind.Bar, IncidentPlace.Cage => TargetKind.Cage, _ => TargetKind.Exit }, plotId);
        var i = new Incident
        {
            Id = _s.NextId++, Kind = kind, Place = place, PlotId = place == IncidentPlace.Plot ? plotId : null, X = spot.X, Z = spot.Z,
            GuestIds = guests ?? [], StaffIds = staff ?? [], Text = text, MinutesLeft = minutes, Lasting = lasting,
        };
        _s.Incidents.Add(i);
        IncidentStarted?.Invoke(i);
    }

    private void EndIncident(IncidentKind kind) => EndIncidents(i => i.Kind == kind);

    private void EndIncidents(Predicate<Incident> which)
    {
        for (int n = _s.Incidents.Count - 1; n >= 0; n--)
        {
            var i = _s.Incidents[n];
            if (!which(i)) continue;
            _s.Incidents.RemoveAt(n);
            IncidentEnded?.Invoke(i.Id);
        }
    }

    /// <summary>Once a minute: time runs, and a scene is over when all its guests have gone or its game was sold.</summary>
    private void UpdateIncidents()
    {
        if (_s.Incidents.Count == 0) return;
        foreach (var i in _s.Incidents) i.MinutesLeft--;
        EndIncidents(i =>
        {
            if (i.MinutesLeft <= 0 || i.PlotId is not null && Plot(i.PlotId) is not { Owned: true }) return true;
            foreach (int id in i.StaffIds) if (FindStaff(id) is null) return true;
            foreach (int id in i.GuestIds) if (FindGuest(id) is not null) return false;
            return i.GuestIds.Count > 0;
        });
    }

    // ---- For other libraries on top of this one ----

    /// <summary>Books money for something outside this library, with a line in the news if there is a text. It counts in the day report.</summary>
    public void BookExtra(EntryKind kind, decimal amount, string news = "")
    {
        _s.Finance.Book(kind, amount);
        if (news.Length > 0) Tell(NewsKind.Money, news);
        RefreshNumbers();
    }

    /// <summary>A cost (negative) or income that is booked every night under EntryKind.Family until it is set to 0.
    /// The same id changes the entry. Use it for wages of people this library does not know.</summary>
    public void SetDailyExtra(string id, string name, decimal amount)
    {
        _s.DailyExtras.RemoveAll(x => x.Id == id);
        if (amount != 0) _s.DailyExtras.Add(new DailyExtra { Id = id, Name = name, Amount = amount });
        RefreshNumbers();
    }

    /// <summary>Stops a game with a text for its sign. Minutes above 0: until then, at most until closing. 0: until ResumeGame, also on later days.</summary>
    public CommandResult StopGame(string plotId, string reason, double minutes = 0, string? who = null) => Act(who, () => StopGameNow(plotId, reason, minutes));

    private CommandResult StopGameNow(string plotId, string reason, double minutes)
    {
        if (Plot(plotId) is not { } p) return NoPlot;
        if (!p.Owned) return NoGame;
        (p.StoppedBecause, p.StopMinutes) = (reason.Length > 0 ? reason : "Closed", Math.Max(0, minutes));
        RefreshRunning(p);
        return Yes($"{NameOf(p)} is closed.");
    }

    public CommandResult ResumeGame(string plotId, string? who = null) => Act(who, () => ResumeGameNow(plotId));

    private CommandResult ResumeGameNow(string plotId)
    {
        if (Plot(plotId) is not { } p) return NoPlot;
        if (p.StoppedBecause is null) return No("It was not stopped.");
        (p.StoppedBecause, p.StopMinutes) = (null, 0);
        RefreshRunning(p);
        return Yes($"{NameOf(p)} is open again.");
    }

    /// <summary>Sends a guest out of the house: politely (the guest still tells friends about the evening) or thrown out.</summary>
    public CommandResult SendAway(int guestId, bool politely, string thought = "I was going anyway.", string? who = null) => Act(who, () => SendAwayNow(guestId, politely, thought));

    private CommandResult SendAwayNow(int guestId, bool politely, string thought)
    {
        if (FindGuest(guestId) is not { State: not (GuestState.Leaving or GuestState.ThrownOut) } g) return No("This guest is not here any more.");
        if (politely) Leave(g, thought); else ThrowOut(g, thought);
        return Yes($"{g.Name} leaves.");
    }

    /// <summary>Moves the stars by hand; the result stays between 1 and 5. A good day moves them by about 0.1.</summary>
    public void ChangeReputation(double by) { ChangeStars(by); RefreshNumbers(); }

    /// <summary>Everybody in the house feels better or worse, in points of 100.</summary>
    public void ChangeMood(MoodReason why, double by) => MoodOfAll(why, by);
}