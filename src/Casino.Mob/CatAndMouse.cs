using Casino.Core;

namespace Casino.Mob;

public enum Side { Mob, Runners }
public enum MatchPhase { Lobby, Dressing, Running, BetweenHalves, Over }

public sealed class MatchPlayer
{
    public int Number { get; internal set; }
    public string Name { get; internal set; } = "";
    public Side Side { get; internal set; }
    /// <summary>Runner: chips on the body. Mob: nothing.</summary>
    public decimal Carried { get; internal set; }
    public decimal Banked { get; internal set; }
    public bool Out { get; internal set; }
    public Suspect Person { get; internal set; } = new();
    /// <summary>Mob: the camera this one looks through, 0 when walking.</summary>
    public int Camera { get; internal set; }
    public int Accusations { get; internal set; }
    internal double Waits { get; set; }
    internal decimal Score { get; set; }
    public List<string> Bag { get; internal set; } = [];
}

/// <summary>What one player may see: only this goes over the wire to that player.</summary>
public sealed class MatchView
{
    public MatchPhase Phase { get; init; }
    public int Half { get; init; }
    public double MinutesLeft { get; init; }
    public decimal Goal { get; init; }
    /// <summary>Money out of the house in this half. The mob sees it too: the cage counts.</summary>
    public decimal Out { get; init; }
    public decimal ScoreA { get; init; }
    public decimal ScoreB { get; init; }
    public Side Side { get; init; }
    public List<MatchPlayer> Own { get; init; } = [];
    /// <summary>Mob: faces with a file and how hot they are, without saying who is a player. Runners: only the own bar.</summary>
    public List<FaceView> Faces { get; init; } = [];
    public List<string> Hints { get; init; } = [];
    public double YourDanger { get; init; }
    public double Seen { get; init; }
}

public sealed record FaceView(int Face, string Alias, double Danger, Stage Stage, double X, double Z, bool InView);

internal sealed class MatchState
{
    public ulong[] Luck { get; set; } = [];
    public MatchPhase Phase { get; set; }
    public int Half { get; set; } = 1;
    public double Minute { get; set; }
    public double Length { get; set; } = 15;
    public decimal Goal { get; set; }
    public decimal Out { get; set; }
    public decimal ScoreA { get; set; }
    public decimal ScoreB { get; set; }
    public List<MatchPlayer> Players { get; set; } = [];
    public List<Suspect> Crowd { get; set; } = [];
    public List<Observer> Eyes { get; set; } = [];
    public HouseEye Eye { get; set; } = new();
    public List<MobNews> News { get; set; } = [];
    public int LastNumber { get; set; }
    public double Dressing { get; set; }
    /// <summary>Public number of every face in this half: real keys, and beside them what the mob sees.</summary>
    public List<int> Keys { get; set; } = [];
    public List<int> Masks { get; set; } = [];
}

/// <summary>
/// Cat and mouse: one or two players are the mob, the others try to carry an amount out of the house in disguise among the guests of the
/// computer. Two halves with changed sides. The host runs it; every player gets only <see cref="ViewFor"/>.
/// </summary>
public sealed class CatAndMouse
{
    private readonly MatchState _s;
    private readonly MobRng _rng;
    public const double DressingMinutes = 1.5;
    /// <summary>Wrong accusations a mob player may make in a half; after that he only watches.</summary>
    public const int WrongAllowed = 3;

    private CatAndMouse(MatchState s) { _s = s; _rng = new MobRng(s.Luck); }

    /// <param name="minutes">Length of one half, 7 to 15.</param>
    public static CatAndMouse New(IRng seed, double minutes = 12) => new(new MatchState { Luck = new MobRng(seed).State, Length = Tools.Clamp(minutes, 5, 15) });
    public static CatAndMouse Load(string json) => new(SaveText.Read<MatchState>(json));
    public string Save() => SaveText.Write(_s);

    public MatchPhase Phase => _s.Phase;
    public int Half => _s.Half;
    public decimal Goal => _s.Goal;
    /// <summary>For the host only: everything.</summary>
    public IReadOnlyList<MatchPlayer> Players => _s.Players;
    public IReadOnlyList<MobNews> News => _s.News;
    public MatchPlayer Player(int n) => _s.Players.Find(p => p.Number == n) ?? throw new ArgumentException("There is no player " + n);

    public Reply Join(int number, string name, Side side)
    {
        if (_s.Phase != MatchPhase.Lobby) return Reply.No("They have already started.");
        if (_s.Players.Exists(p => p.Number == number)) return Reply.No("You are in.");
        int same = 0;
        foreach (var p in _s.Players) if (p.Side == side) same++;
        if (side == Side.Mob && same >= 2) return Reply.No("Two are enough up there. There are only two chairs.");
        _s.Players.Add(new MatchPlayer { Number = number, Name = name, Side = side });
        return Reply.Yes(side == Side.Mob ? "You own the place. Keep it that way." : "You have never been here before. Keep it that way.");
    }

    public void AddObserver(EyeKind kind, string name, double skill, double x, double z, double yaw) { var o = Observer.Make(kind, name, skill, x, z, yaw); o.Id = _s.Eyes.Count + 1; _s.Eyes.Add(o); }
    public IReadOnlyList<Observer> Observers => _s.Eyes;

    public Reply Start()
    {
        int mob = 0, run = 0;
        foreach (var p in _s.Players) if (p.Side == Side.Mob) mob++; else run++;
        if (mob == 0 || run == 0) return Reply.No("It takes a cat and a mouse.");
        BeginHalf();
        return Reply.Yes();
    }

    private void BeginHalf()
    {
        _s.Phase = MatchPhase.Dressing; _s.Minute = 0; _s.Out = 0; _s.Dressing = DressingMinutes;
        _s.Eye = new HouseEye { PainfulWin = 800 };
        int runners = 0;
        foreach (var p in _s.Players)
        {
            p.Person = new Suspect { Key = p.Number, Hidden = true, Look = new Appearance { Body = Body.From(_rng) } };
            p.Person.Look.Items.Add(new Worn { Id = "own_clothes" });
            p.Carried = 0; p.Banked = 0; p.Out = false; p.Accusations = 0; p.Waits = 0; p.Camera = 0; p.Bag = [];
            if (p.Side == Side.Runners) runners++;
        }
        _s.Goal = Math.Round((decimal)(85 * _s.Length * runners) / 100) * 100;
        // A few of the computer's guests are odd, too: the mob cannot simply take the odd ones.
        _s.Crowd.Clear();
        for (int i = 0; i < 12; i++) _s.Crowd.Add(new Suspect { Key = -(i + 1), Look = _rng.Chance(0.35) ? Disguises.Professional(_rng, Body.From(_rng)) : Disguises.Everyday(_rng), X = _rng.Range(-15, 15), Z = _rng.Range(-15, 15) });
        // The mob sees numbers that say nothing about who is a player.
        _s.Keys.Clear(); _s.Masks.Clear();
        void Mask(int key) { int m; do m = _rng.Next(100, 1000); while (_s.Masks.Contains(m)); _s.Keys.Add(key); _s.Masks.Add(m); }
        foreach (var p in _s.Players) if (p.Side == Side.Runners) Mask(p.Number);
        foreach (var c in _s.Crowd) Mask(c.Key);
        Tell(0, _s.Half == 1 ? "First half. The mirrors are over there." : "Second half. Now you know what it feels like.");
    }

    /// <summary>Runners dress before the start and in the washroom, up to six pieces; everything is free, silly is still silly.</summary>
    public Reply Dress(int player, IReadOnlyList<string> items)
    {
        var p = Player(player);
        if (p.Side == Side.Mob) return Reply.No("You wear the good suit.");
        if (_s.Phase != MatchPhase.Dressing && !(p.Person.Hidden && _s.Phase == MatchPhase.Running)) return Reply.No("Not in front of everybody.");
        if (items.Count > 6) return Reply.No("Six pieces. You have to be able to walk.");
        var parts = new List<Part>();
        foreach (string id in items)
        {
            if (!Disguises.Exists(id) || parts.Contains(Disguises.Item(id).Part)) return Reply.No("One of each.");
            parts.Add(Disguises.Item(id).Part);
        }
        if (!parts.Contains(Part.Clothes)) return Reply.No("Wear something.");
        p.Person.Look.Items = [];
        foreach (string id in items) p.Person.Look.Items.Add(new Worn { Id = id });
        if (_s.Phase == MatchPhase.Running) _s.Eye.Changed(p.Person, 0, "", _rng);
        return Reply.Yes(Disguises.Remark(p.Person.Look) ?? Disguises.CostumeLine(p.Person.Look) ?? "The mirror nods.");
    }

    public void Move(int player, double x, double z, double light = 0.8, double crowd = 0, bool hidden = false)
    {
        var s = Player(player).Person;
        s.X = x; s.Z = z; s.Light = light; s.Crowd = crowd; s.Hidden = hidden;
    }

    /// <summary>The host moves the twelve strangers the mob may confuse with players (keys -1 to -12).</summary>
    public void MoveStranger(int key, double x, double z) { foreach (var c in _s.Crowd) if (c.Key == key) { c.X = x; c.Z = z; } }

    /// <summary>A runner's round at a table: winnings become carried chips, and the table sees it.</summary>
    public Reply Round(int player, RoundSeen r)
    {
        var p = Player(player);
        if (_s.Phase != MatchPhase.Running || p.Side != Side.Runners || p.Out) return Reply.No("Not now.");
        p.Carried = Math.Max(0, p.Carried + r.Returned - r.Stake);
        var f = _s.Eye.File(p.Person.DossierId) ?? _s.Eye.Open(p.Person, _rng);
        _s.Eye.Round(f, r, Math.Max(0.3, p.Person.Seen), 0.6, "The dealer");
        return Reply.Yes();
    }

    /// <summary>Chips from the runners' secret pick-up points (a plant, a coat, a cistern): quick money that somebody may see.</summary>
    public Reply PickUp(int player)
    {
        var p = Player(player);
        if (_s.Phase != MatchPhase.Running || p.Side != Side.Runners || p.Out) return Reply.No("Not now.");
        if (p.Waits > 0) return Reply.No("Nothing here yet.");
        p.Waits = 1.5; p.Carried += 250;
        Do(p, Deed.NervousChips, 5);
        return Reply.Yes("$250 in chips. They are warm. Best not to think about that.");
    }

    public void Do(int player, Deed deed) => Do(Player(player), deed, 1);

    private void Do(MatchPlayer p, Deed deed, double strength)
    {
        if (_s.Phase != MatchPhase.Running || p.Out || p.Side == Side.Mob) return;
        double seen = p.Person.Hidden ? 0 : Sight.Together(_s.Eyes, p.Person.X, p.Person.Z, p.Person.Light, p.Person.Crowd, out _);
        _s.Eye.Act(_s.Eye.File(p.Person.DossierId) ?? _s.Eye.Open(p.Person, _rng), deed, seen, "", strength);
    }

    /// <summary>Through the door with what is carried. The runner may come back in for more, in another face if he is wise.</summary>
    public Reply CarryOut(int player)
    {
        var p = Player(player);
        if (_s.Phase != MatchPhase.Running || p.Side != Side.Runners || p.Out) return Reply.No("Not now.");
        if (p.Carried <= 0) return Reply.No("With empty pockets it is only a walk.");
        decimal sum = p.Carried;
        p.Banked += sum; _s.Out += sum; p.Carried = 0; p.Waits = 1;
        Tell(0, $"The cage misses {Tools.Money(sum)}.");
        if (_s.Out >= _s.Goal) EndHalf("Everything is out. The cage echoes.");
        return Reply.Yes($"{Tools.Money(sum)} in the car. One more time?");
    }

    /// <summary>
    /// A mob player lays a hand on a shoulder: the number of a face as shown in the view. Wrong ones cost.
    /// </summary>
    public Reply Accuse(int player, int face) { int i = _s.Masks.IndexOf(face); return i < 0 ? Reply.No("There is nobody there.") : AccuseFigure(player, _s.Keys[i]); }

    /// <summary>The same for the host, when a mob player touches a figure: a player's number, a stranger's key (-1 to -12), or any other
    /// guest (0).</summary>
    public Reply AccuseFigure(int player, int key)
    {
        var m = Player(player);
        if (_s.Phase != MatchPhase.Running || m.Side != Side.Mob) return Reply.No("Not now.");
        if (m.Accusations >= WrongAllowed) return Reply.No("Mr. Pym has asked you to touch nobody else today.");
        if (m.Waits > 0) return Reply.No("One apology at a time.");
        m.Waits = 0.75;
        var r = _s.Players.Find(p => p.Number == key && p.Side == Side.Runners && !p.Out);
        if (r is null)
        {
            m.Accusations++;
            _s.Goal = Math.Max(500, _s.Goal - 250);
            string left = m.Accusations >= WrongAllowed ? "From now on you only watch." : $"{WrongAllowed - m.Accusations} left.";
            Tell(0, "The house has apologised to a guest, loudly. The runners need $250 less.");
            return Reply.No($"\"I sell curtains!\" A real guest. {left}");
        }
        if (r.Person.Hidden) return Reply.No("There is nobody there.");
        r.Out = true;
        Tell(0, $"{m.Name} has found somebody. {Tools.Money(r.Carried)} stay in the house.");
        Tell(r.Number, "A hand on your shoulder. Clean nails. You can watch the rest from the bar.");
        r.Carried = 0;
        if (_s.Players.TrueForAll(p => p.Side == Side.Mob || p.Out)) EndHalf("All the mice have been found.");
        return Reply.Yes("It is one of them. The beard comes off with a small sound.");
    }

    public Reply LookThrough(int player, int camera)
    {
        var m = Player(player);
        if (m.Side != Side.Mob) return Reply.No("That door is locked.");
        if (camera != 0 && !_s.Eyes.Exists(o => o.Id == camera && o.Kind == EyeKind.Camera)) return Reply.No("No picture.");
        m.Camera = camera;
        return Reply.Yes();
    }

    public void TurnCamera(int player, double yaw) { var m = Player(player); if (m.Side == Side.Mob) foreach (var o in _s.Eyes) if (o.Id == m.Camera) { o.Yaw = yaw; o.Attention = 1; } }

    public void Tick(double minutes)
    {
        while (minutes > 1e-9)
        {
            double dt = Math.Min(0.1, minutes);
            minutes -= dt;
            if (_s.Phase == MatchPhase.Dressing && (_s.Dressing -= dt) <= 0) { _s.Phase = MatchPhase.Running; Tell(0, "The doors open. Everybody looks like somebody."); }
            if (_s.Phase != MatchPhase.Running) continue;
            _s.Minute += dt;
            _s.Eye.Tick(dt * 2); // a round is short, so tempers cool faster
            foreach (var p in _s.Players)
            {
                p.Waits = Math.Max(0, p.Waits - dt);
                if (p.Side == Side.Runners && !p.Out) _s.Eye.Watch(p.Person, _s.Eyes, dt, _rng);
            }
            foreach (var c in _s.Crowd)
            {
                _s.Eye.Watch(c, _s.Eyes, dt, _rng);
                // Strangers do suspicious things as well. They only have no reason to.
                if (_rng.Chance(dt * 0.05) && _s.Eye.File(c.DossierId) is { } f) _s.Eye.Act(f, _rng.Pick(new[] { Deed.NervousChips, Deed.HotSeat, Deed.Questions, Deed.SuddenBigBet, Deed.HitAndRun }), 0.8, "", _rng.Range(1, 4));
            }
            _s.Eye.TakeChanges();
            if (_s.Minute >= _s.Length) EndHalf("Time. Everybody stops where they are, and some of them put their hands up.");
        }
    }

    private void EndHalf(string text)
    {
        Tell(0, text);
        // The team that ran in the first half is A.
        if (_s.Half == 1) _s.ScoreA = _s.Out; else _s.ScoreB = _s.Out;
        foreach (var p in _s.Players) p.Score += p.Banked;
        if (_s.Half == 1) _s.Phase = MatchPhase.BetweenHalves;
        else
        {
            _s.Phase = MatchPhase.Over;
            Tell(0, _s.ScoreA == _s.ScoreB ? "A draw. Nobody has learnt anything." : _s.ScoreA > _s.ScoreB ? "The first mice were the better mice." : "The second mice were the better mice. They had watched.");
        }
    }

    /// <summary>Changes sides and starts the second half. With uneven teams the players who wait on the other side move over.</summary>
    public Reply ChangeSides(IReadOnlyList<int> newMob)
    {
        if (_s.Phase != MatchPhase.BetweenHalves) return Reply.No("Not now.");
        if (newMob.Count is 0 or > 2 || newMob.Count >= _s.Players.Count) return Reply.No("One or two up there, at least one down here.");
        foreach (int n in newMob) if (!_s.Players.Exists(p => p.Number == n) || Player(n).Side == Side.Mob) return Reply.No("Somebody who has run, please.");
        foreach (var p in _s.Players) p.Side = Side.Runners;
        foreach (int n in newMob) Player(n).Side = Side.Mob;
        _s.Half = 2;
        BeginHalf();
        return Reply.Yes();
    }

    /// <summary>
    /// Everything one player may know, and nothing else. The mob never learns from it who is a player: strangers and runners look the
    /// same, and a face is only there when somebody (or the camera one looks through) can see it.
    /// </summary>
    public MatchView ViewFor(int player)
    {
        var me = Player(player);
        var v = new MatchView
        {
            Phase = _s.Phase, Half = _s.Half, MinutesLeft = Math.Max(0, _s.Phase == MatchPhase.Dressing ? _s.Dressing : _s.Length - _s.Minute), Goal = _s.Goal, Out = _s.Out,
            ScoreA = _s.ScoreA, ScoreB = _s.ScoreB, Side = me.Side, YourDanger = me.Side == Side.Runners ? _s.Eye.File(me.Person.DossierId)?.Danger ?? 0 : 0, Seen = me.Side == Side.Runners ? me.Person.Seen : 0,
        };
        foreach (var p in _s.Players) if (p.Side == me.Side) v.Own.Add(p);
        if (me.Side == Side.Mob && _s.Phase == MatchPhase.Running)
        {
            Observer? camera = _s.Eyes.Find(o => o.Id == me.Camera);
            void Face(Suspect s)
            {
                if (s.Hidden || _s.Eye.File(s.DossierId) is not { } f) return;
                bool inView = camera is not null && Sight.Clarity(camera, s.X, s.Z, s.Light, s.Crowd) > 0.1;
                if (s.Seen < 0.12 && !inView) return;
                v.Faces.Add(new FaceView(_s.Masks[_s.Keys.IndexOf(s.Key)], f.Alias, f.Danger, f.Stage, s.X, s.Z, inView));
            }
            foreach (var c in _s.Crowd) Face(c);
            foreach (var p in _s.Players) if (p.Side == Side.Runners && !p.Out) Face(p.Person);
            v.Faces.Sort((a, b) => a.Danger != b.Danger ? b.Danger.CompareTo(a.Danger) : string.CompareOrdinal(a.Alias, b.Alias));
        }
        foreach (var n in _s.News) if (n.Player == 0 || n.Player == player) v.Hints.Add(n.Text);
        while (v.Hints.Count > 5) v.Hints.RemoveAt(0);
        return v;
    }

    private void Tell(int player, string text)
    {
        _s.News.Add(new MobNews { Number = ++_s.LastNumber, Player = player, Minute = _s.Minute, Icon = Icon.Eye, Text = text });
        if (_s.News.Count > 100) _s.News.RemoveAt(0);
    }
}
