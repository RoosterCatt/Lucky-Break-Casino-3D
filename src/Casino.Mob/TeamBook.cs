namespace Casino.Mob;

/// <summary>What the house thinks connects two FACES. A new face has no friends.</summary>
public sealed class Tie
{
    public int A { get; internal set; }
    public int B { get; internal set; }
    /// <summary>They like each other: seen together, same tables, came together. At most <see cref="TeamBook.MostCompany"/>, and harmless alone.</summary>
    public double Company { get; internal set; }
    /// <summary>They work together: signals, big bets on call, talk about the count.</summary>
    public double Work { get; internal set; }
    /// <summary>0..100</summary>
    public double Strength => Math.Min(100, Company + Work);
    internal int Step { get; set; }
    internal int FromA { get; set; }
    internal int FromB { get; set; }
    internal double Covered { get; set; } = -99;
    internal double Reviewed { get; set; } = -99;
    internal bool Has(int a, int b) => A == a && B == b || A == b && B == a;
}

internal sealed class Sign
{
    public int From { get; set; }
    public List<int> To { get; set; } = [];
    public double Minute { get; set; }
    public double House { get; set; }
}

/// <summary>One person of a possible team, as the eyes see it now. The app of the owner's side fills it from its own guests.</summary>
public sealed class TeamFace
{
    public Suspect Who { get; init; } = new();
    /// <summary>The table, "" when standing.</summary>
    public string Table { get; init; } = "";
    /// <summary>Minutes at this table.</summary>
    public double Sat { get; init; }
    public bool Inside { get; init; } = true;
}

internal sealed class TeamState
{
    public int Version { get; set; } = 1;
    public ulong[] Luck { get; set; } = [];
    public PotState Pot { get; set; } = new();
    public double Clock { get; set; }
    /// <summary>Minutes not yet looked at: people are compared every three seconds, not in every picture.</summary>
    public double Rest { get; set; }
    public List<Tie> Ties { get; set; } = [];
    public List<Sign> Signs { get; set; } = [];
    public int Code { get; set; }
    /// <summary>How well the house knows each signal of the newest code, 0..1.</summary>
    public List<double> Learned { get; set; } = [];
    public List<TeamPlayer> Players { get; set; } = [];
    public List<Whisper> Whispers { get; set; } = [];
    public List<TalkReport> Reports { get; set; } = [];
    public int LastReport { get; set; }
}

/// <summary>What the team rules remember of one player.</summary>
internal sealed class TeamPlayer
{
    public int Player { get; set; }
    public int Code { get; set; }
    public int File { get; set; }
    public bool Inside { get; set; }
    public double Came { get; set; } = -99;
    public double Went { get; set; } = -99;
    public bool Greeted { get; set; }
    public double Excused { get; set; } = -99;
}

/// <summary>
/// Teams: who belongs to whom, in the eyes of the house. Works on faces (<see cref="Dossier"/>), so it is the same for players and for computer
/// teams of the owner's side. <see cref="GuestGame"/> calls it by itself; the owner's side has one of its own.
/// </summary>
public sealed class TeamBook
{
    public const double MostCompany = 22;
    /// <summary>At these strengths the camera room speaks up.</summary>
    public static readonly double[] Steps = [35, 55, 75];
    private readonly TeamState _s;
    private readonly MobRng _rng;
    internal TeamBook(TeamState s) { _s = s; _rng = new MobRng(s.Luck); }
    public static TeamBook New(Casino.Core.IRng seed) => new(new TeamState { Luck = new MobRng(seed).State });
    public static TeamBook Load(string json) => new(SaveText.Read<TeamState>(json));
    public string Save() => SaveText.Write(_s);

    internal MobRng Luck => _rng;
    public IReadOnlyList<Tie> Ties => _s.Ties;
    /// <summary>The newest code of the team.</summary>
    public int Code => _s.Code;
    /// <summary>0 (only a gesture) to 1 (they could teach it).</summary>
    public double Known(Signal s) => (int)s < _s.Learned.Count ? _s.Learned[(int)s] : 0;
    public Tie? Between(int fileA, int fileB) => _s.Ties.Find(t => t.Has(fileA, fileB));
    private Tie Of(int a, int b)
    {
        if (Between(a, b) is { } t) return t;
        _s.Ties.Add(t = new Tie { A = a, B = b });
        return t;
    }

    /// <summary>How good each kind of eye is at: gestures, two people in one view, arrivals. Cameras compare, scouts read hands, the staff sees bets.</summary>
    private static (double Hands, double Pair) Eyes(EyeKind k) => k switch
    {
        EyeKind.Camera => (0.6, 1), EyeKind.Scout => (1.3, 0.8), EyeKind.PitBoss => (1, 0.8), EyeKind.Dealer => (0.6, 0.4), EyeKind.Guard => (0.5, 0.5), EyeKind.Doorman => (0.3, 1), _ => (0.3, 0.3),
    };

    // ---- Signals ----

    /// <summary>A new code: only out of sight. The house starts from nothing, and whoever does not know it yet sees nonsense.</summary>
    public int NewCode() { _s.Learned.Clear(); return ++_s.Code; }

    /// <summary>What the house sees of a gesture, and what it learns from it.</summary>
    internal double Shown(HouseEye eye, Suspect from, Signal what, bool clear, List<int> toFiles, IReadOnlyList<Observer> eyes, int code, out string by)
    {
        by = ""; double top = 0;
        if (!from.Hidden)
            foreach (var o in eyes)
            {
                if (o.BribedBy != 0) continue;
                double c = Sight.Clarity(o, from.X, from.Z, from.Light, from.Crowd) * o.Skill * Eyes(o.Kind).Hands;
                if (!clear) c *= Tools.Distance(o.X, o.Z, from.X, from.Z) > 7 ? 0 : 0.35;
                if (c > top) { top = c; by = o.Name; }
            }
        if (top <= 0.01) { by = ""; top = 0; }
        while (_s.Learned.Count < Signals.All.Count) _s.Learned.Add(0);
        double was = code == _s.Code ? _s.Learned[(int)what] : 0, now = Math.Min(1, was + top * 0.3 * from.Strict);
        if (code == _s.Code) _s.Learned[(int)what] = now;
        if (was < 0.6 && now >= 0.6 && eye.File(from.DossierId) is { } d)
            eye.Adjust(d, 5 * eye.Temper, "They have seen that gesture before. Several times. A new code would help.", Icon.Eye);
        _s.Signs.Add(new Sign { From = from.DossierId, To = toFiles, Minute = _s.Clock, House = top * (0.35 + 0.65 * now) });
        return top;
    }

    // ---- What makes and what cuts a tie ----

    /// <summary>After <see cref="HouseEye.Round"/>: is this the big bet that somebody was waiting for?</summary>
    internal void Bet(HouseEye eye, TeamFace me, RoundSeen r, double seen, double skill, IReadOnlyList<TeamFace> others)
    {
        if (seen < HouseEye.SeenEnough || eye.File(me.Who.DossierId) is not { } mine) return;
        double bet = (double)(r.OpeningBet > 0 ? r.OpeningBet : r.Stake), knows = Tools.Clamp01((skill - 0.25) / 0.6);
        bool cover = false;
        foreach (var o in others)
        {
            if (o.Who == me.Who || eye.File(o.Who.DossierId) is not { } f || f == mine) continue;
            // Large next to what the other one bets, or next to the own habit.
            bool big = bet >= 25 && f.UsualBet > 0 && bet >= f.UsualBet * 4;
            if (big)
                foreach (var s in _s.Signs)
                    if (s.From == f.Id && s.To.Contains(mine.Id) && _s.Clock - s.Minute < 4 && s.House > 0)
                    {
                        Work(eye, mine, f, 40 * s.House * Math.Min(1, seen * 1.3) * (s.Minute + 0.7 > _s.Clock ? 1.4 : 1));
                        s.House = 0;
                    }
            if (o.Table.Length == 0 || o.Table != me.Table) continue;
            // No signal seen, but somebody sat down beside a small steady bettor exactly when the shoe was good, and bet big at once.
            if (big && me.Sat < 1 && o.Sat > 6 && r.Count >= 2) Work(eye, mine, f, 10 * knows * Math.Min(1, seen * 1.3));
            // The one who bets big on a bad count, too, is only rich.
            if (big && r.Count <= 0.5) cover = true;
        }
        if (cover) Cover(mine.Id, 2.5);
    }

    private void Work(HouseEye eye, Dossier a, Dossier b, double by)
    {
        var t = Of(a.Id, b.Id);
        t.Work = Math.Min(100, t.Work + by * eye.Temper * Math.Max(a.Strict, b.Strict));
        while (t.Step < Steps.Length && t.Strength >= Steps[t.Step])
        {
            double heat = t.Step == 0 ? 10 : t.Step == 1 ? 20 : 40; int step = t.Step++;
            foreach (var (d, other) in new[] { (a, b), (b, a) })
                eye.Adjust(d, heat * eye.Temper, step switch
                {
                    0 => $"The camera room: \"This one again, and the other one again.\" They mean \"{other.Alias}\".",
                    1 => $"Two photographs lie side by side upstairs. The other one is \"{other.Alias}\".",
                    _ => $"They say \"those two\" now. You, and \"{other.Alias}\".",
                }, Icon.Camera);
        }
    }

    /// <summary>Playing the fool: a tip, a drink, a small talk, a big bet at the wrong moment, another table. Again within four minutes does nothing.</summary>
    internal void Cover(int file, double points)
    {
        foreach (var t in _s.Ties)
            if ((t.A == file || t.B == file) && _s.Clock - t.Covered >= 4) { t.Work = Math.Max(0, t.Work - points); t.Covered = _s.Clock; }
    }

    /// <summary>Talk between two people that somebody saw, or heard. Serious 0: only talk.</summary>
    internal void Talked(HouseEye eye, Suspect a, Suspect b, int serious)
    {
        if (eye.File(a.DossierId) is not { } x || eye.File(b.DossierId) is not { } y || x == y) return;
        if (serious <= 0) { var t = Of(x.Id, y.Id); t.Company = Math.Min(MostCompany, t.Company + 1); }
        else Work(eye, x, y, 5 * serious);
    }

    /// <summary>Through the door within a minute of each other.</summary>
    internal void AtTheDoor(HouseEye eye, Suspect a, Suspect b, bool leaving)
    {
        if (eye.File(a.DossierId) is not { } x || eye.File(b.DossierId) is not { } y || x == y) return;
        var t = Of(x.Id, y.Id);
        t.Company = Math.Min(MostCompany, t.Company + 4);
        if (leaving && t.Work >= 15) Work(eye, x, y, 4);
    }

    /// <summary>Time: people who are in one view, and what is forgotten.</summary>
    internal void Tick(HouseEye eye, IReadOnlyList<TeamFace> faces, IReadOnlyList<Observer> eyes, double dt)
    {
        _s.Clock += dt;
        for (int i = _s.Signs.Count - 1; i >= 0; i--) if (_s.Clock - _s.Signs[i].Minute > 5) _s.Signs.RemoveAt(i);
        for (int i = 0; i < faces.Count; i++)
            for (int k = i + 1; k < faces.Count; k++)
            {
                TeamFace p = faces[i], q = faces[k];
                if (!p.Inside || !q.Inside || p.Who.Hidden || q.Who.Hidden) continue;
                if (eye.File(p.Who.DossierId) is not { } a || eye.File(q.Who.DossierId) is not { } b || a == b) continue;
                double far = Tools.Distance(p.Who.X, p.Who.Z, q.Who.X, q.Who.Z), top = 0;
                var tie = Between(a.Id, b.Id);
                bool known = tie is { Work: >= 15 };
                if (far > (known ? 25 : 4)) continue;
                foreach (var o in eyes)
                {
                    if (o.BribedBy != 0 || known && far > 4 && o.Kind is not (EyeKind.Camera or EyeKind.Scout)) continue;
                    double c = Math.Min(Sight.Clarity(o, p.Who.X, p.Who.Z, p.Who.Light, p.Who.Crowd), Sight.Clarity(o, q.Who.X, q.Who.Z, q.Who.Light, q.Who.Crowd));
                    if (c > 0.12) top = Math.Max(top, c * o.Skill * Eyes(o.Kind).Pair);
                }
                if (top <= 0) continue;
                tie ??= Of(a.Id, b.Id);
                if (far <= 4) tie.Company = Math.Min(MostCompany, tie.Company + (p.Table.Length > 0 && p.Table == q.Table ? 0.7 : 0.45) * top * dt);
                // Cameras compare: once two people have been noticed, every minute in one picture says it again.
                if (known) Work(eye, a, b, 0.35 * top * dt);
            }
        // Who has made them wonder gets looked up: the tape of the evening, played again. That is how careful people are found.
        foreach (var t in new List<Tie>(_s.Ties))
            if (t.Work >= 12 && !Reviewed(t) && eye.File(t.A) is { } a && eye.File(t.B) is { } b && Camera(eyes) is var c && c > 0 && _rng.Chance(dt * 0.00023 * t.Work * c * eye.Temper * Math.Max(a.Strict, b.Strict)))
            {
                t.Reviewed = _s.Clock;
                foreach (var d in new[] { a, b }) eye.Adjust(d, 3, "Upstairs somebody plays the last hour back, and then plays it again.", Icon.Camera);
                Work(eye, a, b, (26 + 1.6 * t.Work) / (eye.Temper * Math.Max(a.Strict, b.Strict)));
            }
        double company = Math.Pow(0.5, dt / 90), work = Math.Pow(0.5, dt / 75);
        for (int i = _s.Ties.Count - 1; i >= 0; i--)
        {
            var t = _s.Ties[i];
            if (eye.File(t.A) is null || eye.File(t.B) is null) { _s.Ties.RemoveAt(i); continue; }
            t.Company *= company; t.Work *= work;
            while (t.Step > 0 && t.Strength < Steps[t.Step - 1] - 12) t.Step--;
        }
        foreach (var w in _s.Whispers) w.Left -= dt;
    }

    private bool Reviewed(Tie t) => _s.Clock - t.Reviewed < 45;
    /// <summary>The best camera that works.</summary>
    private static double Camera(IReadOnlyList<Observer> eyes) { double c = 0; foreach (var o in eyes) if (o.Kind == EyeKind.Camera && !o.Off && o.BribedBy == 0) c = Math.Max(c, o.Skill); return c; }

    // ---- When one falls ----

    /// <summary>
    /// Somebody is Pressed (1), Hunted (2) or caught (3): a part of it goes to everybody tied to that face, by the strength of the tie.
    /// Each step passes a tie once an evening. Returns the files that got something.
    /// </summary>
    internal List<int> Falls(HouseEye eye, int file, int how)
    {
        var hit = new List<int>();
        if (eye.File(file) is not { } me) return hit;
        foreach (var t in new List<Tie>(_s.Ties))
        {
            if (t.A != file && t.B != file || t.Strength < 5) continue;
            bool isA = t.A == file;
            int before = isA ? t.FromA : t.FromB;
            if (before >= how || eye.File(isA ? t.B : t.A) is not { } other) continue;
            if (isA) t.FromA = how; else t.FromB = how;
            eye.Adjust(other, (how == 1 ? 14 : how == 2 ? 30 : 60) * t.Strength / 100 * eye.Temper, how switch
            {
                1 => $"They have stopped smiling at \"{me.Alias}\". Then they look at you.",
                2 => $"They are after \"{me.Alias}\". Somebody asks who came with that one.",
                _ => $"\"{me.Alias}\" sits in the back room. On the table lies a photograph of the two of you.",
            }, Icon.Eye);
            hit.Add(other.Id);
        }
        return hit;
    }

    /// <summary>The house has found out that two files are one face.</summary>
    internal void Same(int fresh, int known)
    {
        foreach (var t in new List<Tie>(_s.Ties))
        {
            if (t.A != fresh && t.B != fresh) continue;
            _s.Ties.Remove(t);
            int other = t.A == fresh ? t.B : t.A;
            if (other == known) continue;
            var n = Of(known, other);
            n.Company = Math.Max(n.Company, t.Company); n.Work = Math.Min(100, Math.Max(n.Work, t.Work) + 0.3 * Math.Min(n.Work, t.Work)); n.Step = Math.Max(n.Step, t.Step);
        }
    }

    internal void NextEvening()
    {
        _s.Signs.Clear(); _s.Whispers.Clear(); _s.Reports.Clear();
        for (int i = 0; i < _s.Learned.Count; i++) _s.Learned[i] *= 0.8;
        foreach (var t in _s.Ties) { t.Company *= 0.3; t.Work *= 0.5; t.FromA = t.FromB = 0; t.Covered = t.Reviewed = -99; while (t.Step > 0 && t.Strength < Steps[t.Step - 1]) t.Step--; }
        foreach (var p in _s.Players) { p.Came = p.Went = p.Excused = -99; }
    }

    /// <summary>Plain English for a page or the owner's camera room.</summary>
    public static string Say(double strength) => strength >= 75 ? "A team. Everybody says so." : strength >= 55 ? "They work together." : strength >= 35 ? "They know each other a little too well." : strength >= 8 ? "They came to enjoy themselves." : "Two strangers.";
}
