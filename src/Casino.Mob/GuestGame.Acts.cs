namespace Casino.Mob;

/// <summary>A quest that is open or done, apart from the eight chapters (those are in <see cref="StoryState.Chapter"/>).</summary>
public sealed class QuestState
{
    public string Id { get; internal set; } = "";
    public int Way { get; internal set; } = -1;
    public bool Done { get; internal set; }
    /// <summary>The evening on which it was done.</summary>
    public int Evening { get; internal set; }
    internal List<string> Keys { get; set; } = [];
    internal List<double> Values { get; set; } = [];
    internal double Get(string key) { int i = Keys.IndexOf(key); return i < 0 ? 0 : Values[i]; }
    internal void Add(string key, double by) { int i = Keys.IndexOf(key); if (i < 0) { Keys.Add(key); Values.Add(by); } else Values[i] += by; }
}

/// <summary>One line of the log.</summary>
public readonly record struct LogEntry(QuestDef Def, int Way, bool Done)
{
    public string Id => Def.Quest.Id;
}

public sealed partial class GuestGame
{
    private FloorBook? _floors;
    /// <summary>The lift: open floors and who is where.</summary>
    public FloorBook Floors => _floors ??= new FloorBook(_s.Floors);
    /// <summary>True since <see cref="UseFloors"/>. Before it everything is one hall and one line of chapters.</summary>
    public bool FloorsOn => _s.FloorsOn;
    /// <summary>The act the story is in, 0 without a story or floors.</summary>
    /// <summary>Number of the highest floor the app has. Quests of floors above it wait; a story from before the floors is played on without them.</summary>
    public int Built { get; private set; } = FloorBook.All.Count;
    public ActDef? Act => _s.FloorsOn && _s.Story.On && _s.Story.Act > 0 ? ActBook.Acts[_s.Story.Act - 1] : null;

    // ---- Floors ----

    /// <summary>
    /// Switches the floors on; call it after every New and Load (again does nothing). A story from before goes on in the act of its open chapter.
    /// Then report everybody's money with <see cref="OwnMoney"/>: that opens the floors.
    /// </summary>
    public void UseFloors(int built = 6)
    {
        if (Far is not null) { Built = built; return; }
        Built = built;
        if (_s.FloorsOn) { CheckLog(null); return; } // a floor may be new since the save
        _s.FloorsOn = true;
        var s = _s.Story;
        if (!s.On) return;
        s.Old = true;
        s.Act = s.Finished || s.Chapter >= StoryBook.Chapters.Count ? 6 : ActBook.Find(StoryBook.Chapters[s.Chapter].Id)!.Act;
        s.FromAct = s.Finished ? 7 : s.Act;
        Tell(0, Icon.Door, "There is a lift behind the palm tree. It has always been there, they say. There are five more floors. They have always been there, too.");
        CheckLog(null);
    }

    /// <summary>Own money of a player: pocket + boot - everything borrowed. Tell it whenever it changes, or every few seconds.</summary>
    public void OwnMoney(int player, decimal amount)
    {
        if (Far is not null) { Away("OwnMoney", amount); return; }
        Player(player);
        if (!_s.FloorsOn) return;
        decimal was = Floors.Highest; int open = Floors.Open;
        Floors.Own(player, amount);
        for (int f = open; f < Floors.Open; f++) Tell(0, Icon.Star, f < Built ? $"{FloorBook.All[f].Name} is open to you. {FloorBook.All[f].Text}" : $"You have earned {FloorBook.All[f].Name}. It is still being built, and it opens for you in a later update.");
        if (Floors.Highest > was) CheckLog(Player(player));
    }

    /// <summary>May this player take the lift? The message says why not.</summary>
    public Reply CanRide(int player, int floor)
    {
        var p = Player(player);
        if (!_s.FloorsOn) return Reply.No("There is no lift. There is a palm tree.");
        if (p.Place != Place.Floor || p.Gone) return Reply.No("The lift is in the hall.");
        if (p.Talk is not null) return Reply.No("Somebody is talking to you.");
        if (floor > Built && floor <= FloorBook.All.Count) return Reply.No($"{FloorBook.All[floor - 1].Name} is still being built. It opens in a later update.");
        if (HuntFor(player) is not null) return Reply.No("The lift has seen you running, and has closed its doors.");
        return Floors.CanRide(player, floor, _s.Temper == HouseTemper.Quiet ? Stage.Nobody : StageOf(player));
    }

    public Reply Ride(int player, int floor)
    {
        if (Far is not null) return Reply.Yes();
        var r = CanRide(player, floor);
        if (!r.Ok) return r;
        var p = Player(player);
        LeaveSeat(p);
        if (floor > Floors.FloorOf(player).Number && _s.Temper != HouseTemper.Quiet && StageOf(player) == Stage.Watched) Tell(player, Icon.Door, "The first time, the lift man looks the other way. Only the first time.");
        r = Floors.Ride(player, floor);
        Strictness(p);
        while (_s.Visits.Count < FloorBook.All.Count) _s.Visits.Add(0);
        _s.Visits[floor - 1]++;
        _s.Story.Reached = Math.Max(_s.Story.Reached, floor);
        CheckLog(p);
        return r;
    }

    /// <summary>After a load the place where the app put the player counts: no visit, no news. Never above the open floors.</summary>
    public void StandsOn(int player, int floor)
    {
        if (Far is not null) return;
        var p = Player(player);
        if (!_s.FloorsOn) return;
        Floors.Put(player, Math.Max(1, Math.Min(floor, Math.Min(Built, Floors.Open))));
        Strictness(p);
    }

    /// <summary>True while this player is upstairs and "Pressed" or worse: a guard comes and brings the player down (order <see cref="OrderKind.BringDown"/>). The app walks, then calls <see cref="BroughtDown"/>.</summary>
    public bool MustGoDown(int player) => _s.FloorsOn && _s.Temper != HouseTemper.Quiet && Floors.FloorOf(player).Number > 1 && Player(player).Place == Place.Floor && StageOf(player) >= Stage.Pressed;

    /// <summary>The guard has arrived in the hall with the player.</summary>
    public Reply BroughtDown(int player)
    {
        if (Far is not null) return Reply.Yes();
        var p = Player(player);
        if (Floors.FloorOf(player).Number == 1) return Reply.No("You are already at the bottom.");
        LeaveSeat(p);
        Ground(p);
        const string text = "The lift goes down without anybody pressing a button. \"Mind the step,\" says the guard. There is no step.";
        Tell(player, Icon.Door, text);
        return Reply.Yes(text);
    }

    private void Ground(MobPlayer p) { if (Floors.FloorOf(p.Number).Number == 1) return; Floors.Down(p.Number); Strictness(p); }
    /// <summary>The floor sets how much everything counts for this face, and what a big win is there.</summary>
    private void Strictness(MobPlayer p)
    {
        var f = Floors.FloorOf(p.Number);
        p.Person.Strict = f.Factor; p.Person.Scale = (double)(f.MaxBet / FloorBook.All[0].MaxBet);
        if (_s.Eye.File(p.Person.DossierId) is { } d) { d.Strict = p.Person.Strict; d.Scale = p.Person.Scale; }
    }

    // ---- The log ----

    /// <summary>All open quests: the story first, then the small ones. Several at a time.</summary>
    public IReadOnlyList<LogEntry> Log
    {
        get
        {
            var list = new List<LogEntry>();
            if (Act is null) return list;
            foreach (var d in ActBook.Quests)
                if (d.Side) continue;
                else if (Chapter?.Id == d.Quest.Id) list.Add(new LogEntry(d, _s.Story.Way, false));
                else if (Of(d.Quest.Id) is { Done: false } q && !_s.Story.Finished) list.Add(new LogEntry(d, q.Way, false));
            foreach (var d in ActBook.Sides) if (Of(d.Quest.Id) is { Done: false } q) list.Add(new LogEntry(d, q.Way, false));
            return list;
        }
    }

    /// <summary>The quests of one act that are done or open; the ones to come are not told.</summary>
    public IReadOnlyList<LogEntry> LogOf(int act)
    {
        var list = new List<LogEntry>();
        if (Act is null) return list;
        foreach (var d in ActBook.Quests)
        {
            if (d.Act != act || d.Side) continue;
            if (QuestDone(d)) list.Add(new LogEntry(d, -1, true));
            else foreach (var e in Log) if (e.Def == d) list.Add(e);
        }
        return list;
    }

    private QuestState? Of(string id) { foreach (var q in _s.Story.Quests) if (q.Id == id) return q; return null; }
    private bool QuestDone(QuestDef d)
    {
        if (d.Act < _s.Story.FromAct) return true;
        int c = ActBook.ChapterIndex(d.Quest.Id);
        return c >= 0 ? c < _s.Story.Chapter : Of(d.Quest.Id) is { Done: true };
    }

    /// <summary>How far a step of any open quest is, 0..Needed.</summary>
    public double Progress(string quest, StepDef step)
    {
        if (Chapter?.Id == quest) return StepProgress(step);
        if (Of(quest) is not { } q) return 0;
        return q.Done ? step.Needed : Math.Min(step.Needed, Value(q, step, ActBook.Find(quest)!.Side));
    }

    private double Value(QuestState q, StepDef step, bool side)
    {
        string key = step.Key; int at = key.IndexOf(':');
        string word = at < 0 ? key : key.Substring(0, at), rest = at < 0 ? "" : key.Substring(at + 1);
        switch (word)
        {
            case "rich": return (double)Math.Max(0, Floors.Highest);
            case "ride": return _s.Story.Reached >= rest[0] - '0' ? 1 : 0;
            case "shares": return _s.Shares.Percent;
            case "crew": return _s.Story.HasRole(rest) ? 1 : 0;
            case "job": return _s.Story.JobsDone.Contains(rest) ? 1 : 0;
            case "met" when !side: return _s.Story.Met.Contains(rest) ? 1 : 0;
            default: return q.Get(key);
        }
    }

    /// <summary>Chooses or changes the way of any open quest. What is done stays done.</summary>
    public Reply ChooseWay(int player, string quest, int way)
    {
        if (Far is not null) return Away("QuestWay", quest, way);
        if (Chapter?.Id == quest) return ChooseWay(player, way);
        if (Of(quest) is not { Done: false } q || way < 0 || way >= ActBook.Find(quest)!.Quest.Ways.Length) return Reply.No("There is no such way.");
        var w = ActBook.Find(quest)!.Quest.Ways[way];
        q.Way = way;
        Tell(0, Icon.Note, $"{Player(player).Name}: \"{w.Name}.\" {w.Text}");
        CheckLog(Player(player));
        return Reply.Yes(w.Text);
    }

    /// <summary>What an open quest still wants from the boot, 0 if nothing.</summary>
    public decimal DueFor(string quest)
    {
        if (Chapter?.Id == quest) return PaymentDue;
        if (Of(quest) is { Done: false, Way: >= 0 } q) foreach (var x in ActBook.Find(quest)!.Quest.Ways[q.Way].Steps) if (x.Key == "pay") return (decimal)Math.Max(0, x.Needed - q.Get("pay"));
        return 0;
    }

    /// <summary>Pays from the boot for one quest, in parts if you like.</summary>
    public Reply PayStory(int player, string quest, decimal amount)
    {
        if (Far is not null) return Away("QuestPay", quest, amount);
        if (Chapter?.Id == quest) return PayStory(player, amount);
        var p = Player(player); decimal due = DueFor(quest);
        if (due <= 0) return Reply.No("Nobody is asking for money. Enjoy it.");
        amount = Math.Min(due, amount);
        if (amount <= 0 || p.Boot < amount) return Reply.No("There is not that much in the boot.");
        p.Boot -= amount;
        Tell(player, Icon.Envelope, $"{Tools.Money(amount)} from the boot.", -amount);
        Of(quest)!.Add("pay", (double)amount);
        CheckLog(p);
        return Reply.Yes();
    }

    /// <summary>The player has talked to a person of the story, by id ("verity", "cosmo"; all of them are in docs\mob-api.md).</summary>
    public void Met(int player, string person)
    {
        if (Far is not null) { Away("Met", person); return; }
        var p = Player(player);
        if (!_s.Story.Met.Contains(person)) _s.Story.Met.Add(person);
        LogFact(p, "met:" + person, 1);
    }

    /// <summary>The steps of all chosen ways that are open and not done yet.</summary>
    private IEnumerable<StepDef> OpenSteps()
    {
        if (Chapter is { } c && _s.Story.Way >= 0) foreach (var x in c.Ways[_s.Story.Way].Steps) if (StepProgress(x) < x.Needed) yield return x;
        foreach (var e in Log) if (e.Way >= 0 && e.Id != Chapter?.Id) foreach (var x in e.Def.Quest.Ways[e.Way].Steps) if (Progress(e.Id, x) < x.Needed) yield return x;
    }

    private void LogFact(MobPlayer p, string key, double amount)
    {
        if (Act is null || key == "pay") return;
        foreach (var q in _s.Story.Quests) if (!q.Done) q.Add(key, amount);
        CheckLog(p);
    }

    private void LogRound(MobPlayer p, string game, bool won)
    {
        if (Act is null) return;
        LogFact(p, "rounds:" + game, 1);
        if (won) LogFact(p, "wins", 1);
        if (Floors.FloorOf(p.Number).Number > 1) LogFact(p, "rounds:up", 1);
    }

    private void LogClothes()
    {
        foreach (var p in _s.Players)
            if (p.Place == Place.Floor) foreach (var w in p.Person.Look.Items)
                foreach (var x in OpenSteps()) if (x.Key == "wear:" + w.Id) { LogFact(p, x.Key, 1); return; }
    }

    /// <summary>Opens what can be opened and closes what is done, until nothing changes any more.</summary>
    private void CheckLog(MobPlayer? p)
    {
        var s = _s.Story;
        if (Act is null) return;
        for (bool again = true; again;)
        {
            again = false;
            if (!s.Finished) foreach (var d in ActBook.Quests)
            {
                if (d.Side || d.Act > s.Act || d.Act > Built || d.Act < s.FromAct || ActBook.ChapterIndex(d.Quest.Id) >= 0 || Of(d.Quest.Id) is not null || !Array.TrueForAll(d.After, a => QuestDone(ActBook.Find(a)!))) continue;
                Open(d); again = true;
            }
            for (int floor = 1; floor <= 2 && floor <= s.Act; floor++) again |= OfferSide(floor); if (s.Reached >= 4) again |= OfferSide(4); if (s.Reached >= 5) again |= OfferSide(5); if (s.Reached >= 6) again |= OfferSide(6);
            foreach (var q in new List<QuestState>(s.Quests))
            {
                var d = ActBook.Find(q.Id)!;
                if (q.Done || q.Way < 0 || s.Finished && !d.Side || !Array.TrueForAll(d.Quest.Ways[q.Way].Steps, x => Value(q, x, d.Side) >= x.Needed)) continue;
                var before = Chapter; q.Done = true; q.Evening = _s.Evening; again = true;
                Tell(0, Icon.Star, d.Quest.Done);
                if (d.Side) { Calm(3); if ((p ?? (_s.Players.Count > 0 ? _s.Players[0] : null)) is { } who) { who.Boot += d.Reward; s.Earned += d.Reward; Tell(who.Number, Icon.Money, $"{Tools.Money(d.Reward)} from {d.From}, into the boot.", d.Reward); } }
                if (d.Last && d.Act == s.Act && s.Act < ActBook.Acts.Count)
                {
                    s.Act++;
                    Tell(0, Icon.Star, $"{ActBook.Acts[s.Act - 1].Title}. {ActBook.Acts[s.Act - 1].Aim}");
                    if (!s.Old && Chapter is { } c && ActBook.Find(c.Id)!.Act == s.Act) OpenChapter(c);
                }
                else if (before is null && !d.Side && s.Act == 6 && Chapter is { } invited) OpenChapter(invited);
            }
        }
    }

    private void Open(QuestDef d)
    {
        _s.Story.Quests.Add(new QuestState { Id = d.Quest.Id, Way = d.Quest.Ways.Length == 1 ? 0 : -1 });
        Tell(0, Icon.Note, (d.Side ? d.From + ": " : "") + d.Quest.Text);
    }

    /// <summary>
    /// Two small quests are open on each of the first two floors and, for who has been there, in the Club, on the Counting Floor and in the Penthouse; one of them possible without a dollar in the pocket: whoever has lost everything can
    /// always earn a little. When all of a kind were done, they come again on the next evening.
    /// </summary>
    private bool OfferSide(int floor)
    {
        bool any = false;
        foreach (bool free in new[] { true, false })
        {
            var s = _s.Story; bool open = false; var fresh = new List<QuestDef>(); var done = new List<QuestState>();
            foreach (var d in ActBook.Sides) if (d.Act == floor && d.Free == free) { var q = Of(d.Quest.Id); if (q is null) fresh.Add(d); else if (q.Done) done.Add(q); else open = true; }
            if (open) continue;
            if (fresh.Count == 0)
            {
                if (done.Exists(q => q.Evening == _s.Evening)) continue;
                foreach (var q in done) { s.Quests.Remove(q); fresh.Add(ActBook.Find(q.Id)!); }
            }
            Open(_rng.Pick(fresh));
            any = true;
        }
        return any;
    }
}
