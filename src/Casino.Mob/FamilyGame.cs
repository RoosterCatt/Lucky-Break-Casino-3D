using Casino.Core;

namespace Casino.Mob;

/// <summary>
/// Running the house for Mr. Sunday. It lies on top of the owner's economy (<see cref="IHouse"/>). A day: <see cref="OpenNight"/>,
/// <see cref="Tick"/> with house minutes (1080 a night, the same as in Casino.Manager), <see cref="CloseNight"/>. Every command says
/// which player acts, so a family of several people can run it together.
/// </summary>
public sealed partial class FamilyGame
{
    private readonly FamilyState _s;
    private readonly MobRng _rng;
    private readonly IHouse _house;
    public const double NightMinutes = 1080;

    private FamilyGame(FamilyState s, IHouse house) { _s = s; _rng = new MobRng(s.Luck); _house = house; }

    /// <param name="light">The mob layer set to light: smaller sums, slower police, no sand.</param>
    /// <param name="fromChair">The guest campaign ended in the chair: you start with more respect, and with a friend.</param>
    public static FamilyGame New(IRng seed, IHouse house, bool light = false, bool fromChair = false)
    {
        var g = new FamilyGame(new FamilyState { Luck = new MobRng(seed).State, Light = light }, house);
        if (fromChair) { g._s.Respect = 60; g._s.Flags.Add("fromchair"); var otis = g.NewSoldier(SoldierRole.Guard); otis.Name = "Otis"; otis.Skill = 5; otis.Loyalty = 90; otis.TraitIndex = 2; otis.Rat = 0; g._s.People.Add(otis); }
        g.NewCandidates();
        g.Show("welcome");
        return g;
    }

    public static FamilyGame Load(string json, IHouse house) => new(SaveText.Read<FamilyState>(json), house);
    public string Save() => SaveText.Write(_s);

    // ---- Read ----
    public int Day => _s.Day;
    public double Minute => _s.Minute;
    public bool IsOpen => _s.Open;
    /// <summary>The family's opinion of you, 0..100.</summary>
    public double Respect => _s.Respect;
    /// <summary>How much the police, the tax office and the commission know, 0..100.</summary>
    public double Law => _s.Law;
    /// <summary>How angry the Marina is, 0..100.</summary>
    public double RivalAnger => _s.Rival;
    /// <summary>Strikes with Mr. Sunday. The third one is the last.</summary>
    public double BossAnger => _s.Anger;
    /// <summary>Your own drawer: skimmed money that is in no book.</summary>
    public decimal Drawer => _s.Drawer;
    /// <summary>What lies in the envelope so far, and what he expects in it on the seventh day.</summary>
    public decimal Envelope => _s.Envelope;
    public decimal EnvelopeAsked => _s.Asked;
    public int DaysToEnvelope => 7 - (_s.Day - 1) % 7 - 1;
    public IReadOnlyList<Soldier> People => _s.People;
    public IReadOnlyList<Soldier> Candidates => _s.Candidates;
    /// <summary>People at the tables whom somebody has begun to look at. Most of the others are only guests.</summary>
    public IReadOnlyList<Visitor> Visitors => _s.Visitors;
    public HouseEye Eye => _s.Eye;
    public CardState? Card => _s.Card;
    public HeistPlan? Heist => _s.Heist is { Hints.Count: > 0 } h ? h : null;
    /// <summary>The day of a raid when you were warned, 0 otherwise.</summary>
    public int RaidWarning => _s.RaidKnown ? _s.RaidDay : 0;
    public IReadOnlyList<MobNews> News => _s.News;
    public FamilyEnding Ending => _s.Ending;
    public string EndText => _s.EndText;
    public decimal LossesToCheats => _s.Losses;
    public int CaughtRight => _s.Caught;
    public int CaughtWrong => _s.Wronged;
    public bool Owns(Gear g) => _s.Gear[(int)g];
    public bool Runs(Venture v) => _s.Ventures[(int)v];
    public Visitor? Find(int id) { foreach (var v in _s.Visitors) if (v.Id == id) return v; return null; }

    /// <summary>0..100: how good the case against somebody is. A good case can still be a wrong one.</summary>
    public double Evidence(int visitor)
    {
        if (Find(visitor) is not { } v) return 0;
        if (v.Proven) return 100;
        double sum = 0;
        foreach (var c in v.Clues) sum += c.Weight;
        return Math.Min(95, sum + (_s.Eye.File(v.Person.DossierId)?.Danger ?? 0) * 0.35);
    }

    // ---- Catalogue ----
    public static (string Name, decimal Price, decimal Upkeep, string Text) Of(Gear g) => g switch
    {
        Gear.MoreCameras => ("Eight more cameras", 2500, 25, "They see everything except what is under them."),
        Gear.TurningCameras => ("Cameras that turn", 4000, 30, "They follow somebody. The plant will miss them."),
        Gear.FaceFiles => ("The black book", 2200, 15, "Drawings, names, habits. Mrs. Lavender keeps it under the wool."),
        Gear.ShuffleMachines => ("Shuffle machines", 5500, 40, "Counting becomes a hobby again."),
        Gear.MarkedChips => ("Chips with a memory", 4200, 20, "Every chip knows where it has been. Forgeries have amnesia."),
        Gear.TableScale => ("Scales under the felt", 3500, 15, "The table knows how much you bet, and when."),
        Gear.DoorPhotos => ("Photos for the doormen", 1800, 20, "\"Good evening, Mr. Rook. New nose?\""),
        Gear.CameraRoom => ("A camera room", 4500, 35, "Twelve screens and one chair. The chair is yours."),
        Gear.TimeLock => ("A time lock for the vault", 6500, 10, "Opens at noon. Not for you either."),
        _ => ("A friend at the switchboard", 3000, 60, "Rings once when somebody asks for a van with twenty seats."),
    };

    public static (string Name, decimal Price, decimal Income, double Law, double Rival, double Stars, string Text) Of(Venture v) => v switch
    {
        Venture.BackRoomGame => ("A game behind the bookcase", 3600, 540, 0.7, 0.3, 2.0, "Six chairs, one lamp, no clock. People ask for the book with the red spine."),
        Venture.SecondFloor => ("Favours on the second floor", 2600, 330, 0.45, 0.2, 2.5, "Somebody needs something, somebody has something. You have a corridor."),
        Venture.Politician => ("A friend in the town hall", 9000, -180, -1.6, 0, 3.0, "He shakes hands with both hands. You need to count your fingers, but it helps."),
        Venture.StreetParking => ("The street outside", 1400, 200, 0.3, 1.2, 1.5, "Parking, flowers, chestnuts. The Marina thinks that the street belongs to the Marina."),
        Venture.Laundry => ("A laundry", 3200, 400, 0.6, 0.1, 2.0, "It washes tablecloths. Mostly tablecloths."),
        _ => ("A charity ball, monthly", 3500, -90, -0.7, -0.2, 2.5, "Everybody whom you would like to know comes, and for one evening they are ashamed of the right things."),
    };

    // ---- Little helpers ----
    private void Tell(Icon icon, string text, decimal amount = 0, int player = 0)
    {
        _s.News.Add(new MobNews { Number = ++_s.LastId, Minute = _s.Minute, Player = player, Icon = icon, Text = text, Amount = amount });
        if (_s.News.Count > 200) _s.News.RemoveAt(0);
    }

    private double Scale => _s.Light ? 0.5 : 1;

    // ---- How big, and how new ----
    /// <summary>A new house is left in peace at first; the full weight comes in steps: days 1 to 3, the first week, the second, then everything.</summary>
    private double Weight => _s.Day <= 3 ? 0.4 : _s.Day <= 7 ? 0.7 : _s.Day <= 14 ? 0.9 : 1;
    /// <summary>What a professional hopes to carry out of this house in one night: $150, 1.5 % of its cash (up to $100,000) and 0.4 % of a day's bets. Everything that the family costs follows from it.</summary>
    private double Prize => 150 + 0.015 * Tools.Clamp((double)_house.Cash, 0, 100000) + 0.004 * (double)_house.DayBets;
    /// <summary>The sums in the texts are those of a house with a prize of $2,500.</summary>
    private double Price => Math.Min(1.5, Weight * Prize / 2500) * Scale;
    /// <summary>What the other houses in town pay for the picture of a professional.</summary>
    private decimal Reward(Visitor v) => Tools.Say((600 + 0.35 * v.Enough) * (_s.Light ? 0.6 : 1));
    private void AddRespect(double by) => _s.Respect = Tools.Clamp(_s.Respect + by, 0, 100);
    private void AddLaw(double by) => _s.Law = Tools.Clamp(_s.Law + (by > 0 ? by * Scale : by), 0, 100);
    private void AddRival(double by) => _s.Rival = Tools.Clamp(_s.Rival + (by > 0 ? by * Scale : by), 0, 100);
    private void AllLoyalty(double by) { foreach (var p in _s.People) p.Loyalty = Tools.Clamp(p.Loyalty + by, 0, 100); }

    private Soldier NewSoldier(SoldierRole role)
    {
        int trait = _rng.Next(0, FamilyTexts.Traits.Length), skill = _rng.Next(1, 6);
        var t = FamilyTexts.Traits[trait];
        double greed = Tools.Clamp(25 + _rng.Range(0, 40) + t.Greed, 0, 100), loyalty = Tools.Clamp(35 + _rng.Range(0, 35) + t.Loyalty, 5, 95);
        return new Soldier
        {
            Id = ++_s.LastId, Role = role, Skill = skill, TraitIndex = trait, Look = _rng.Next(1, 1 << 30), Name = _rng.Pick(FamilyTexts.FirstNames) + " " + _rng.Pick(FamilyTexts.LastNames),
            Wage = 40 + 25 * skill + (role is SoldierRole.Fixer or SoldierRole.Accountant ? 60 : 0), Loyalty = loyalty, Greed = greed,
            Nerve = Tools.Clamp(30 + _rng.Range(0, 40) + t.Nerve, 0, 100), Rat = _rng.Chance(0.04 + greed / 900) ? _rng.Next(1, 3) : 0,
        };
    }

    private void NewCandidates()
    {
        _s.Candidates.Clear();
        foreach (var role in new[] { SoldierRole.Guard, SoldierRole.Scout, SoldierRole.CameraOperator, SoldierRole.PitBoss }) _s.Candidates.Add(NewSoldier(role));
        _s.Candidates.Add(NewSoldier(_rng.Pick(new[] { SoldierRole.Fixer, SoldierRole.Accountant, SoldierRole.Cleaner, SoldierRole.Forger, SoldierRole.Scout })));
    }

    /// <summary>Best skill 1..5 of a role on duty, 0 if there is none.</summary>
    private int Best(SoldierRole role) { int s = 0; foreach (var p in _s.People) if (p.Role == role && !p.AtVault) s = Math.Max(s, p.Skill); return s; }

    // ---- Commands ----

    private Reply? Closed() => _s.Ending != FamilyEnding.None ? Reply.No("It is over. Somebody else has your chair.") : null;

    public Reply Hire(int player, int id)
    {
        if (Closed() is { } no) return no;
        var c = _s.Candidates.Find(x => x.Id == id);
        if (c is null) return Reply.No("Already working for somebody else.");
        if (_s.People.Count >= 14) return Reply.No("Fourteen people know your name. That is enough.");
        if (_house.Cash < c.Wage) return Reply.No("Not on that promise.");
        _s.Candidates.Remove(c);
        _s.People.Add(c);
        return Reply.Yes($"{c.Name} starts tonight. {c.TraitText}");
    }

    public Reply Fire(int player, int id)
    {
        var p = _s.People.Find(x => x.Id == id);
        if (p is null) return Reply.No("Nobody of that name.");
        _s.People.Remove(p);
        // People who leave talk, unless they liked you.
        if (p.Loyalty < 45) AddLaw((45 - p.Loyalty) / 8);
        AllLoyalty(-2);
        if (p.Rat == 0) return Reply.Yes($"{p.Name} takes the coat and the good umbrella. It was yours.");
        AddRespect(3); AllLoyalty(3);
        return Reply.Yes($"{p.Name} smiles as if a weight had fallen from him. In his locker there are two telephones and a very well-kept list. So that was the leak.");
    }

    /// <summary>More money, or a kind word: +10 % wage and loyalty.</summary>
    public Reply Raise(int player, int id)
    {
        var p = _s.People.Find(x => x.Id == id);
        if (p is null) return Reply.No("Nobody of that name.");
        p.Wage = Math.Round(p.Wage * 1.1m);
        p.Loyalty = Math.Min(100, p.Loyalty + 10);
        return Reply.Yes($"{p.Name} says thank you, and looks round to see who has heard it.");
    }

    /// <summary>Sends somebody after one visitor (0 = back to the whole floor).</summary>
    public Reply Watch(int player, int soldier, int visitor)
    {
        var p = _s.People.Find(x => x.Id == soldier);
        if (p is null || p.Role is not (SoldierRole.Scout or SoldierRole.CameraOperator or SoldierRole.PitBoss or SoldierRole.Guard)) return Reply.No("That is not what they are for.");
        if (visitor != 0 && Find(visitor) is not { Here: true }) return Reply.No("Not in the house.");
        p.Watches = visitor; p.AtVault = false;
        return Reply.Yes(visitor == 0 ? $"{p.Name} looks at everybody again." : $"{p.Name} suddenly finds the next table very interesting.");
    }

    /// <summary>Guards at the vault do not see the floor, and the other way round.</summary>
    public Reply GuardVault(int player, int soldier, bool there)
    {
        var p = _s.People.Find(x => x.Id == soldier);
        if (p is null || p.Role != SoldierRole.Guard) return Reply.No("Only guards. The others get lonely down there.");
        p.AtVault = there; if (there) p.Watches = 0;
        return Reply.Yes(there ? $"{p.Name} goes downstairs with a chair and a crossword." : $"{p.Name} comes up again and needs a seven-letter word.");
    }

    public Reply Buy(int player, Gear gear)
    {
        if (Closed() is { } no) return no;
        var (name, price, _, text) = Of(gear);
        if (Owns(gear)) return Reply.No("You have that.");
        if (gear == Gear.TurningCameras && !Owns(Gear.MoreCameras)) return Reply.No("First some cameras. Then they can turn.");
        if (_house.Cash < price) return Reply.No($"{name}: {Tools.Money(price)}. Not today.");
        _house.Book(-price, name);
        _s.Gear[(int)gear] = true;
        return Reply.Yes(text);
    }

    public Reply Start(int player, Venture v)
    {
        if (Closed() is { } no) return no;
        var d = Of(v);
        if (Runs(v)) return Reply.No("That is already going on. Very quietly.");
        if (_house.Stars < d.Stars) return Reply.No($"For that the house needs {d.Stars:0.0} stars. Friends like that read guides.");
        if (_house.Cash < d.Price) return Reply.No($"{d.Name}: {Tools.Money(d.Price)}. Not today.");
        _house.Book(-d.Price, d.Name);
        _s.Ventures[(int)v] = true;
        AddRespect(4);
        return Reply.Yes(d.Text);
    }

    public Reply Stop(int player, Venture v)
    {
        if (!Runs(v)) return Reply.No("There is no such thing here. Quite right.");
        _s.Ventures[(int)v] = false;
        AddRespect(-3);
        return Reply.Yes("It never existed. Somebody paints over the door.");
    }

    /// <summary>Money for Mr. Sunday, any time during the week.</summary>
    public Reply FillEnvelope(int player, decimal amount)
    {
        if (amount <= 0 || amount > _house.Cash) return Reply.No("The envelope can hear that it is being lied to.");
        _house.Book(-amount, "Stationery");
        _s.Envelope += amount;
        return Reply.Yes($"{Tools.Money(_s.Envelope)} in it. He expects {Tools.Money(_s.Asked)}.");
    }

    /// <summary>Money for yourself. It is in no book, until somebody reads very carefully.</summary>
    public Reply Skim(int player, decimal amount)
    {
        if (amount <= 0 || amount > _house.Cash) return Reply.No("There is not that much to not notice.");
        _house.Book(-amount, "Rounding");
        _s.Drawer += amount; _s.Skimmed += amount;
        return Reply.Yes($"{Tools.Money(_s.Drawer)} in the drawer. The drawer has begun to stick.");
    }

    public Reply PutBack(int player, decimal amount)
    {
        if (amount <= 0 || amount > _s.Drawer) return Reply.No("There is not that much in the drawer.");
        _s.Drawer -= amount;
        _house.Book(amount, "Found money");
        return Reply.Yes("It looks good back there. Almost untouched.");
    }

    /// <summary>For the day of a raid: ventures and drawer out of sight. Costs a night of income from ventures.</summary>
    public Reply TidyUp(int player)
    {
        if (_s.Tidy) return Reply.No("It is already so clean that it looks suspicious.");
        _s.Tidy = true;
        return Reply.Yes("The bookcase is a bookcase. The laundry washes tablecloths. Mr. Pym puts out a plate of biscuits.");
    }

    // ---- Night ----

    public Reply OpenNight()
    {
        if (Closed() is { } no) return no;
        if (_s.Open) return Reply.No("It is open.");
        _s.Open = true; _s.Minute = 0; _s.NextStep = 10; _s.NextLook = 0;
        _s.Eye.PainfulWin = Math.Max(200, Prize * Weight);
        int n = _s.Day <= 7 ? 1 : _rng.Next(1, 3) + (_s.Day > 14 && _rng.Chance(0.5) ? 1 : 0) + (int)(_s.Soft / 8);
        foreach (var v in _s.Visitors) { v.Tonight = 0; if (v.BackOn > 0 && _s.Day >= v.BackOn) ComeBack(v); }
        if (_s.Soft >= 5 && !_s.Flags.Contains("soft")) { _s.Flags.Add("soft"); Tell(Icon.Talk, "Word gets round: in the Lucky Break one can do as one likes. In certain cafes people make lists for a lift there."); }
        for (int i = 0; i < n; i++) NewVisitor();
        _s.Visitors.RemoveAll(v => v.Gone && !v.Here && v.BackOn == 0 && _s.Eye.File(v.Person.DossierId) is null);
        return Reply.Yes();
    }

    private void NewVisitor()
    {
        if (_house.Tables.Count == 0) return;
        var kind = _rng.NextDouble() switch { < 0.24 => VisitorKind.Counter, < 0.33 => VisitorKind.Crew, < 0.43 => VisitorKind.PastPoster, < 0.52 => VisitorKind.ChipForger, < 0.60 => VisitorKind.BentDealer, < 0.64 => VisitorKind.Spy, _ => VisitorKind.Lucky };
        if (_s.Rival > 45 && _rng.Chance(0.15)) kind = VisitorKind.Spy;
        var fit = new List<HouseTable>();
        foreach (var t in _house.Tables) if (kind is VisitorKind.Counter or VisitorKind.Crew ? t.Game == Game.Blackjack : t.Game is not (Game.Poker or Game.Slot)) fit.Add(t);
        if (fit.Count == 0) return;
        var table = _rng.Pick(fit);
        var look = Disguises.Everyday(_rng);
        double enough = Prize * Weight * _rng.Range(0.6, 1.4) * (_s.Light ? 0.6 : 1);
        var v = new Visitor
        {
            Id = ++_s.LastId, Kind = kind, Name = _rng.Pick(FamilyTexts.FirstNames) + " " + _rng.Pick(FamilyTexts.LastNames), Look = _rng.Next(1, 1 << 30), PlotId = table.PlotId, Game = table.Game, Here = true,
            Real = look.Body, Skill = _rng.Range(0.3, 1), Enough = enough, BaseBet = Math.Min((double)table.MaxBet * 0.25, enough / (40 * Math.Max(1, Odds.Of(table.Game).Spread))), Leaves = _rng.Range(300, 900), Partner = kind == VisitorKind.BentDealer ? "dealer" : "",
        };
        v.Person.Key = v.Id; v.Person.Look = look;
        _s.Visitors.Add(v);
        _house.ShowVisitor(v);
    }

    private void ComeBack(Visitor v)
    {
        if (_house.Tables.Count == 0) return;
        v.BackOn = 0; v.Here = true; v.Gone = false; v.Stopped = false; v.Limited = false; v.Slowed = 1; v.Trapped = false; v.Leaves = _rng.Range(300, 900);
        v.Name = _rng.Pick(FamilyTexts.FirstNames) + " " + _rng.Pick(FamilyTexts.LastNames);
        v.Look = _rng.Next(1, 1 << 30);
        v.Person.Look = Disguises.Professional(_rng, v.Real);
        v.Clues.Clear(); v.Proven = false;
        var old = _s.Eye.File(v.Person.DossierId);
        v.Person.DossierId = 0;
        if (old is not null && Owns(Gear.DoorPhotos) && _rng.Chance(0.25 + 0.6 * Alike(old, v.Person)))
        {
            v.Person.DossierId = old.Id; v.Proven = true;
            v.Clues.Add(new Clue { Day = _s.Day, By = "The doorman", Text = $"\"Good evening. New beard?\" It is \"{old.Alias}\" from the black book.", Weight = 80 });
            Tell(Icon.Face, $"The doorman has compared a photo: {v.Name} has been here before, with another face.");
        }
        _house.ShowVisitor(v);
    }

    private static double Alike(Dossier d, Suspect s) { double a = 0; foreach (var k in d.Sketches) a = Math.Max(a, Disguises.Alike(k.Look, s.Look, false, d.Tricks)); return a; }

    public void Tick(double minutes)
    {
        while (minutes > 1e-9 && _s.Open && _s.Ending == FamilyEnding.None)
        {
            double dt = Math.Min(minutes, Math.Max(0.01, _s.NextStep - _s.Minute));
            minutes -= dt; _s.Minute += dt;
            if (_s.Minute >= _s.NextStep - 1e-9) { _s.NextStep += 10; Step(); }
            if (_s.Minute >= NightMinutes) { _s.Minute = NightMinutes; return; }
        }
    }

    /// <summary>How well the house sees one visitor, 0..1, and how clever the best eyes are.</summary>
    private double Coverage(Visitor v, out double skill, out string by, out bool rat)
    {
        double miss = 1, wits = 0.3;
        string who = "The dealer";
        bool lies = false;
        void See(double clear, double wit, string name, bool false_)
        {
            miss *= 1 - Math.Min(0.9, clear);
            wits = Math.Max(wits, wit);
            if (_rng.Chance(clear)) { who = name; lies = false_; }
        }
        See(0.16, 0.35, "The dealer", v.Kind == VisitorKind.BentDealer);
        foreach (var p in _s.People)
        {
            if (p.AtVault) continue;
            double here = p.Watches == v.Id ? 1 : p.Watches == 0 ? 0.35 : 0.05, wit = 0.2 + 0.15 * p.Skill;
            double eyes = p.Role switch { SoldierRole.Scout => 0.5, SoldierRole.PitBoss => 0.38, SoldierRole.Guard => 0.2, SoldierRole.CameraOperator => Owns(Gear.TurningCameras) ? 0.6 : Owns(Gear.MoreCameras) ? 0.4 : 0.2, _ => 0 };
            if (eyes > 0) See(eyes * here * (0.6 + 0.1 * p.Skill), wit, p.Name, p.Rat == 2 || p.Rat != 0 && _rng.Chance(0.4));
        }
        if (Owns(Gear.MoreCameras)) See(0.15, 0.4, "A camera", false);
        skill = wits; by = who; rat = lies;
        return 1 - miss;
    }

    /// <summary>Ten minutes at the tables.</summary>
    private void Step()
    {
        _s.Eye.Tick(10);
        for (int i = 0; i < _s.Visitors.Count; i++)
        {
            var v = _s.Visitors[i];
            if (!v.Here) continue;
            double clear = Coverage(v, out double skill, out string by, out bool rat);
            Play(v, clear, skill, by);
            Look(v, clear, by, rat);
            if (_s.Minute >= v.Leaves) Leave(v);
        }
        foreach (var c in _s.Eye.TakeChanges())
            if (c.Delta > 8 && c.Danger >= 40) foreach (var v in _s.Visitors) if (v.Person.DossierId == c.DossierId && v.Here) Tell(c.Icon, $"{v.Name}: {Third(c.Text)}");
        if (_s.Card is null && _s.Waiting.Count == 0 && _rng.Chance(0.006)) DrawCard();
        NextWaiting();
    }

    /// <summary>The reasons are written for the player; upstairs they are about somebody else.</summary>
    private static string Third(string t) => t.Replace("You win more", "wins more").Replace("Your bets go up", "the bets go up").Replace("You ", "This one ").Replace("your ", "the ").Replace("Your ", "The ");

    private void Leave(Visitor v)
    {
        if (!v.Here) return;
        v.Here = false;
        _house.HideVisitor(v);
        foreach (var p in _s.People) if (p.Watches == v.Id) p.Watches = 0;
        if (v.Kind == VisitorKind.Spy && !v.Gone) { AddRival(3); _s.Flags.Add("spied"); }
        // Who has done well and was left alone comes again, and tells friends.
        if (!v.Gone && v.Guilty) _s.Soft = Math.Min(15, _s.Soft + 0.5);
        if (!v.Gone && v.BackOn == 0 && v.Guilty && _rng.Chance(0.6)) v.BackOn = _s.Day + _rng.Next(1, 4);
        if (v.BackOn == 0) v.Gone = true;
    }

    /// <summary>About twelve rounds, as the real odds and the visitor's trick have them.</summary>
    private void Play(Visitor v, double clear, double skill, string by)
    {
        var o = Odds.Of(v.Game);
        for (int i = 0; i < 4; i++)
        {
            v.Count = v.Count * 0.7 + _rng.Bell() * 1.3;
            bool counts = v.Kind is VisitorKind.Counter or VisitorKind.Crew && !v.Stopped && !Owns(Gear.ShuffleMachines);
            double bet = v.BaseBet, edge = -o.Edge;
            if (counts) { edge = -0.006 + 0.011 * v.Count * v.Skill * v.Slowed; if (v.Count > 1) bet *= v.Kind == VisitorKind.Crew ? 9 : 2 + 6 * v.Skill; }
            else if (v.Kind is VisitorKind.PastPoster or VisitorKind.BentDealer or VisitorKind.ChipForger && !v.Stopped) edge = 0.05 + 0.05 * v.Skill * v.Slowed;
            else if (v.Kind == VisitorKind.Lucky) { edge += 0.07 * Math.Max(0, 1 - _s.Minute / 500); bet *= _rng.Chance(0.12) ? 3 : 1; }
            if (v.Limited) bet = Math.Min(bet, v.BaseBet * 1.5);
            if ((double)v.Tonight >= v.Enough || (double)v.Tonight <= -1.5 * v.Enough) { bet = Math.Min(bet, v.BaseBet) * 0.2; v.Leaves = Math.Min(v.Leaves, _s.Minute + 120); } // coat on, small bets, no hurry
            double net = 3 * bet * edge + bet * o.Spread * Math.Sqrt(3) * _rng.Bell();
            decimal win = Math.Round((decimal)net);
            v.Tonight += win; v.Total += win;
            _house.Book(-win, "Tables");
            if (v.Guilty) _s.Losses += win;
            decimal stake = Math.Round((decimal)(3 * bet));
            var file = _s.Eye.File(v.Person.DossierId) ?? _s.Eye.Open(v.Person, _rng);
            _s.Eye.Round(file, new RoundSeen { Game = v.Game, PlotId = v.PlotId, Stake = Math.Max(1, stake), Returned = Math.Max(0, stake + win), OpeningBet = Math.Max(1, Math.Round((decimal)bet)), Odds = new Odds(o.Edge, o.Spread / Math.Sqrt(3), o.Top),
                Count = v.Game == Game.Blackjack ? v.Count : null }, Math.Max(0.2, clear), skill, by);
        }
    }

    private void Look(Visitor v, double clear, string by, bool rat)
    {
        double chance = 0.24 * clear * (v.Kind == VisitorKind.Lucky ? 0.8 : 1);
        if (v.Trapped) chance += 0.05;
        if (_rng.Chance(chance)) AddClue(v, by, rat);
        // The scale and the chips do not sleep and cannot be bribed.
        if (v.Kind == VisitorKind.PastPoster && Owns(Gear.TableScale) && !v.Stopped && _rng.Chance(0.05)) AddProof(v, "The scale under the table", "Forty grams of chips after the ball had fallen. Tables do not gain weight by themselves.");
        if (v.Kind == VisitorKind.ChipForger && Owns(Gear.MarkedChips) && _rng.Chance(0.05)) AddProof(v, "The cage", "Eleven chips that have never been anywhere. That is a sad thing for a chip.");
        if (Owns(Gear.FaceFiles) && !v.Clues.Exists(c => c.By == "The black book") && _s.Eye.File(v.Person.DossierId) is { } mine)
        {
            v.Person.Seen = clear;
            foreach (var f in _s.Eye.Files)
            {
                if (f.Id == mine.Id || !f.InBlackBook) continue;
                double p = HouseEye.RecognisePerMinute(f, v.Person, new Observer { Skill = 0.2 + 0.15 * Math.Max(Best(SoldierRole.CameraOperator), Best(SoldierRole.Scout)) }) * 10;
                if (!_rng.Chance(Math.Min(0.4, p))) continue;
                v.Clues.Add(new Clue { Day = _s.Day, Minute = _s.Minute, By = "The black book", Text = $"Looks like \"{f.Alias}\". Without the beard, with the beard, with imagination.", Weight = 40 });
                Tell(Icon.Face, $"{by} compares {v.Name} with the black book, and does not turn the page.");
                break;
            }
        }
    }

    private void AddClue(Visitor v, string by, bool rat)
    {
        bool wrong = rat && _rng.Chance(0.7) || !v.Guilty && _rng.Chance(0.17); // people see what they look for
        // Honest people are odd now and then, and clever ones are careful.
        bool strong = v.Guilty != wrong && _rng.Chance(0.75 - 0.25 * v.Skill * (v.Guilty ? 1 : 0)) || !v.Guilty && !wrong && _rng.Chance(0.55);
        var kind = !wrong ? v.Kind : v.Guilty ? VisitorKind.Lucky : _rng.Pick(new[] { VisitorKind.Counter, VisitorKind.PastPoster, VisitorKind.Crew });
        string text = _rng.Fresh(strong ? FamilyTexts.Clues(kind) : FamilyTexts.VagueClues, _s.UsedLines);
        v.Clues.Add(new Clue { Day = _s.Day, Minute = _s.Minute, By = by, Text = text, Weight = !strong ? 3 : kind == VisitorKind.Lucky ? -9 : 17 });
        if (v.Clues.Count > 12) v.Clues.RemoveAt(0);
        Tell(Icon.Eye, $"{by}, about {v.Name}: {text}");
    }

    private void AddProof(Visitor v, string by, string text)
    {
        if (v.Proven) return;
        v.Proven = true;
        v.Clues.Add(new Clue { Day = _s.Day, Minute = _s.Minute, By = by, Text = text, Weight = 60 });
        Tell(Icon.Star, $"{by}, about {v.Name}: {text}");
    }

    /// <summary>You sit in the camera room yourself and look at somebody for a while. Once every ten house minutes.</summary>
    public Reply SitAndLook(int player, int visitor)
    {
        if (!Owns(Gear.CameraRoom)) return Reply.No("You have cameras and nobody has a chair. Buy the room.");
        if (!_s.Open || Find(visitor) is not { Here: true } v) return Reply.No("The picture shows an empty chair.");
        if (_s.Minute < _s.NextLook) return Reply.No("Rewinding.");
        _s.NextLook = _s.Minute + 10;
        if (_rng.Chance(0.45)) { AddClue(v, "You", false); return Reply.Yes(v.Clues[^1].Text); }
        return Reply.Yes(_rng.Pick(new[] { "Hands, chips, a glass. The hands are nice.", "Somebody scratches a nose. It seems to be an ordinary nose.", "The picture flickers. For a second, everybody looks guilty.", "Nothing. A very well-played nothing, or a real one." }));
    }
}
