using Casino.Core;

namespace Casino.Mob;

/// <summary>The games of the house, as the people upstairs see them.</summary>
public enum Game { Roulette, Blackjack, Ultimate, Baccarat, Craps, MoneyWheel, Poker, Keno, Bingo, Scoundrel, Pazaak, Slot, Race, ThreeCard, SicBo, PaiGow, War, Faro }

/// <summary>What the house may expect from a round. <paramref name="Edge"/>: its share of the stake; <paramref name="Spread"/>: standard
/// deviation of the guest's result, per unit staked; <paramref name="Top"/>: the most a guest usually wins, per unit staked.</summary>
public readonly record struct Odds(double Edge, double Spread, double Top)
{
    /// <summary>Good averages, measured with Casino.Core (OddsTests). When the app knows the exact bet, it should pass exact numbers.</summary>
    public static Odds Of(Game g) => g switch
    {
        Game.Roulette => new(0.0526, 1.0, 1), Game.Blackjack => new(0.006, 1.13, 1.5), Game.Ultimate => new(0.039, 0.98, 1.5), Game.Baccarat => new(0.012, 0.95, 1),
        Game.Craps => new(0.014, 1.0, 1), Game.MoneyWheel => new(0.17, 2.2, 20), Game.Poker => new(0.03, 1.6, 3), Game.Keno => new(0.33, 9, 200),
        Game.Bingo => new(0.15, 4.3, 40), Game.Scoundrel => new(0.31, 0.6, 3), Game.Pazaak => new(0.04, 0.95, 1),
        Game.Race => new(0.078, 3.7, 35), Game.ThreeCard => new(0.03, 1.2, 7), Game.SicBo => new(0.145, 5.1, 180), Game.PaiGow => new(0.027, 0.75, 0.95), Game.War => new(0.04, 1.07, 3.7), Game.Faro => new(0.02, 1, 4), _ => new(0.06, 5, 200),
    };

    /// <summary>A roulette bet that pays <paramref name="payout"/> to 1 on a wheel with 38 pockets.</summary>
    public static Odds RouletteBet(int payout)
    {
        double p = 36.0 / (payout + 1) / 38;
        return new(1 - p * (payout + 1), (payout + 1) * Math.Sqrt(p * (1 - p)), payout);
    }

    /// <summary>In these a clever guest can honestly do better than most, so the house shrugs a little longer.</summary>
    public static bool IsSkill(Game g) => g is Game.Poker or Game.Pazaak or Game.Scoundrel or Game.Ultimate or Game.ThreeCard or Game.PaiGow;
}

/// <summary>One finished round of one person, as the table sees it.</summary>
public sealed class RoundSeen
{
    public Game Game { get; set; }
    public string PlotId { get; set; } = "";
    public decimal Stake { get; set; }
    public decimal Returned { get; set; }
    /// <summary>The bet before the first card; 0 means the same as Stake.</summary>
    public decimal OpeningBet { get; set; }
    /// <summary>Null: use the averages of the game.</summary>
    public Odds? Odds { get; set; }
    /// <summary>True count (Hi-Lo) before the deal; null when the game has no count.</summary>
    public double? Count { get; set; }
}

public enum Stage { Nobody, Noticed, Watched, Pressed, Hunted }

/// <summary>Everything besides the rounds that the house may see. Good things lower the bar.</summary>
public enum Deed
{
    // raises
    SuddenBigBet, CountingAloud, HotSeat, HitAndRun, Fight, Theft, Questions, BadCompany, Running, StaffDoor, SaidNo, StaredAtCamera,
    BribeRefused, CaughtLying, ManyCashOuts, NervousChips, SillyOutfit, DisguiseSlipped, ChangedInView, Noise, StillHere,
    // lowers
    Tip, SmallTalk, Drink, GoodStory, BribeTaken, Dinner, Photo, StayedAfterWin, GaveUpSeat, FavourDone,
}

/// <summary>Why the bar moved. Every movement has one.</summary>
public enum Why { Luck, GaveBack, BigMoney, Counting, CountCold, Deed, GoodDeed, Recognised, NewFace, Time, House }

/// <summary>One movement of the bar with a reason in plain English.</summary>
public sealed class DangerChange
{
    public int DossierId { get; internal set; }
    public double Delta { get; internal set; }
    public double Danger { get; internal set; }
    public Why Why { get; internal set; }
    public Icon Icon { get; internal set; }
    public string Text { get; internal set; } = "";
    /// <summary>Who saw it, "" when it was only time or arithmetic.</summary>
    public string By { get; internal set; } = "";
}

/// <summary>A drawing in the black book. Quality 0 (a potato with a hat) to 1 (your mother would frame it).</summary>
public sealed class Sketch
{
    public Appearance Look { get; internal set; } = new();
    public double Quality { get; internal set; }
}

/// <summary>The books on somebody's results. Old rounds fade, so nobody pays for ever for one good night.</summary>
public sealed class Ledger
{
    public double Staked { get; internal set; }
    public double Net { get; internal set; }
    /// <summary>What luck alone should have done to the net (negative).</summary>
    public double Expected { get; internal set; }
    public double Variance { get; internal set; }
    /// <summary>The biggest single win that was possible on one round.</summary>
    public double TopWin { get; internal set; }
    public double Rounds { get; internal set; }
    // Bets against the count: sums of 1, c, b, cc, bb, cb.
    internal double N { get; set; }
    internal double C { get; set; }
    internal double B { get; set; }
    internal double CC { get; set; }
    internal double BB { get; set; }
    internal double CB { get; set; }

    internal void Add(RoundSeen r)
    {
        var o = r.Odds ?? Odds.Of(r.Game);
        double stake = (double)r.Stake;
        double trust = Odds.IsSkill(r.Game) ? 0.7 : 1;
        Staked += stake; Rounds++;
        Net += (double)(r.Returned - r.Stake) * trust;
        Expected -= o.Edge * stake * trust;
        Variance += o.Spread * o.Spread * stake * stake;
        TopWin = Math.Max(TopWin, Math.Max(o.Top * stake, (double)(r.Returned - r.Stake)));
        if (r.Count is { } count && r.Stake > 0)
        {
            double c = Tools.Clamp(count, -6, 6), b = Math.Log((double)(r.OpeningBet > 0 ? r.OpeningBet : r.Stake));
            N++; C += c; B += b; CC += c * c; BB += b * b; CB += c * b;
        }
    }

    internal void Fade(double f)
    {
        Staked *= f; Net *= f; Expected *= f; Variance *= f * f; TopWin *= f; Rounds *= f;
        N *= f; C *= f; B *= f; CC *= f; BB *= f; CB *= f;
    }

    internal void Join(Ledger o)
    {
        Staked += o.Staked; Net += o.Net; Expected += o.Expected; Variance += o.Variance; TopWin = Math.Max(TopWin, o.TopWin); Rounds += o.Rounds;
        N += o.N; C += o.C; B += o.B; CC += o.CC; BB += o.BB; CB += o.CB;
    }

    /// <summary>
    /// How surprising the result is, in "nats": about one evening in e^x goes this well by luck. Bernstein's inequality, which also
    /// holds for games that pay rarely and a lot: one jackpot is a lucky dog, nine good hours at blackjack are not.
    /// </summary>
    public double Surprise
    {
        get
        {
            double t = Net - Expected;
            return t <= 0 || Variance <= 0 ? 0 : t * t / (2 * (Variance + TopWin * t / 3));
        }
    }

    /// <summary>How far the bets lie apart: 0 for flat bets, about 0.3 for 1 to 2, about 1 for 1 to 12. Small steps look like moods.</summary>
    public double BetSpread => N < 2 ? 0 : Math.Sqrt(Math.Max(0, BB / N - B / N * (B / N)));

    /// <summary>How surely the bet follows the count, in the same unit. 0 for flat bets.</summary>
    public double CountSurprise
    {
        get
        {
            if (N < 8) return 0;
            double vc = CC - C * C / N, vb = BB - B * B / N, cov = CB - C * B / N;
            if (vc < 1e-6 || vb < 1e-6 || cov <= 0) return 0;
            double r2 = Math.Min(0.98, cov * cov / (vc * vb));
            return r2 / (1 - r2) * (N - 2) / 2;
        }
    }
}

/// <summary>What the house knows about one FACE. A new face starts a new file.</summary>
public sealed class Dossier
{
    /// <summary>How strict the floor is on which this person is (1 = the hall), and how much larger a big win is there.</summary>
    internal double Strict { get; set; } = 1;
    internal double Scale { get; set; } = 1;
    public int Id { get; internal set; }
    /// <summary>What they call this one upstairs.</summary>
    public string Alias { get; internal set; } = "";
    public List<Sketch> Sketches { get; internal set; } = [];
    public Ledger Books { get; internal set; } = new();
    /// <summary>The four parts of the bar.</summary>
    public double Luck { get; internal set; }
    public double Money { get; internal set; }
    public double Counting { get; internal set; }
    public double Heat { get; internal set; }
    /// <summary>What the house has not forgotten from other evenings and other faces.</summary>
    public double Memory { get; internal set; }
    public bool Barred { get; internal set; }
    public int Caught { get; internal set; }
    public int EveningsSeen { get; internal set; }
    /// <summary>Pieces of disguise the house has seen through on this person.</summary>
    public List<string> Tricks { get; internal set; } = [];
    public Stage Stage { get; internal set; }

    public double Danger => Math.Min(100, Math.Min(Luck + Money, Books.Surprise > 14 ? 90 : 76) + Counting + Heat + Memory);
    /// <summary>In the black book: worth looking up.</summary>
    public bool InBlackBook => Barred || Caught > 0 || Best >= 40;
    internal double Best { get; set; }
    internal double[] Pending { get; set; } = new double[(int)Why.House + 1];
    internal List<double> DeedTimes { get; set; } = [];
    internal List<int> DeedKinds { get; set; } = [];
    internal bool LaughedAt { get; set; }
    internal double UsualBet { get; set; }
    internal double CalmMinutes { get; set; }
}

/// <summary>Somebody the house can look at: a player, or a guest of the computer.</summary>
public sealed class Suspect
{
    /// <summary>How strict the floor is on which this person is (1 = the hall), and how much larger a big win is there.</summary>
    internal double Strict { get; set; } = 1;
    internal double Scale { get; set; } = 1;
    /// <summary>Player number, or the guest's id.</summary>
    public int Key { get; internal set; }
    public Appearance Look { get; internal set; } = new();
    /// <summary>The file the house keeps for this face, 0 for none yet.</summary>
    public int DossierId { get; internal set; }
    public double X { get; internal set; }
    public double Z { get; internal set; }
    /// <summary>0..1</summary>
    public double Light { get; internal set; } = 0.8;
    public double Crowd { get; internal set; }
    /// <summary>Out of all sight: washroom, car, behind a wall.</summary>
    public bool Hidden { get; internal set; }
    public bool Talking { get; internal set; }
    /// <summary>How clearly the house saw this person at the last look.</summary>
    public double Seen { get; internal set; }
}

/// <summary>
/// The eyes and the memory of the house: one model for everybody. In guest mode it looks at the players, in mob mode at the computer's
/// professionals for the player, in cat and mouse at the runners for the other side.
/// </summary>
public sealed class HouseEye
{
    public List<Dossier> Files { get; internal set; } = [];
    /// <summary>1 = normal. Light houses are slower to anger, strict ones faster.</summary>
    public double Temper { get; internal set; } = 1;
    /// <summary>A win of this size hurts.</summary>
    public double PainfulWin { get; internal set; } = 6000;
    internal int LastId { get; set; }
    internal double Clock { get; set; }
    /// <summary>Movements since the last <see cref="TakeChanges"/>.</summary>
    internal List<DangerChange> Changes { get; set; } = [];

    /// <summary>Stage borders on the bar. A stage is left again 5 points below its border.</summary>
    public static readonly double[] Borders = [0, 20, 40, 60, 80];
    /// <summary>Books lose half their weight in this many minutes.</summary>
    public const double HalfLife = 90;
    internal const double HeatFade = 0.28, SeenEnough = 0.12;

    public Dossier? File(int id) { foreach (var d in Files) if (d.Id == id) return d; return null; }

    public List<DangerChange> TakeChanges() { var c = Changes; Changes = []; return c; }

    /// <summary>The house sees this face for the first time.</summary>
    internal Dossier Open(Suspect s, IRng rng)
    {
        var d = new Dossier { Id = ++LastId, Alias = AliasFor(s.Look, rng), EveningsSeen = 1, Strict = s.Strict, Scale = s.Scale };
        d.Sketches.Add(new Sketch { Look = s.Look.Copy(), Quality = 0.15 });
        Files.Add(d);
        s.DossierId = d.Id;
        return d;
    }

    private string AliasFor(Appearance a, IRng rng)
    {
        var clothes = a.At(Part.Clothes)?.Item.Name ?? "No jacket";
        string[] seconds = a.At(Part.Beard) is { } b ? ["with the " + b.Item.Name.ToLowerInvariant()] : a.At(Part.Hat) is { } h ? ["in the " + h.Item.Name.ToLowerInvariant()]
            : a.At(Part.Glasses) is { } g ? ["with the " + g.Item.Name.ToLowerInvariant()] : a.Body.Height > 0.66 ? ["the tall one"] : a.Body.Height < 0.33 ? ["the short one"]
            : ["with the quiet shoes", "who says thank you", "with the nice hands", "who never looks up", "with the good posture"];
        string alias = clothes.Replace("Your own jacket", "Old jacket") + (seconds[0].StartsWith("the ", StringComparison.Ordinal) ? ", " : " ") + rng.Pick(seconds);
        int same = 0;
        foreach (var d in Files) if (d.Alias.StartsWith(alias, StringComparison.Ordinal)) same++;
        return same == 0 ? alias : $"{alias}, number {same + 1}";
    }

    // ---- Moving the bar ----

    private void Note(Dossier d, double before, Why why, Icon icon, string text, string by = "")
    {
        double delta = d.Danger - before;
        d.Best = Math.Max(d.Best, d.Danger);
        if (delta == 0) return;
        double sum = d.Pending[(int)why] += delta;
        if (Math.Abs(sum) < 0.8) return;
        d.Pending[(int)why] = 0;
        Changes.Add(new DangerChange { DossierId = d.Id, Delta = sum, Danger = d.Danger, Why = why, Icon = icon, Text = text, By = by });
        UpdateStage(d);
    }

    private static void UpdateStage(Dossier d)
    {
        double x = d.Danger;
        while (d.Stage < Stage.Hunted && x >= Borders[(int)d.Stage + 1]) d.Stage++;
        while (d.Stage > Stage.Nobody && x < Borders[(int)d.Stage] - 5) d.Stage--;
    }

    /// <summary>"1 in 140": how often luck alone does this.</summary>
    public static string Chance(double nats) => nats > 13.8 ? "less than 1 in a million" : "1 in " + Tools.Say(Math.Exp(nats)).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// A finished round. <paramref name="clarity"/> says how well the house saw it, <paramref name="skill"/> how good the best eyes were.
    /// Nothing is written down when nobody saw it.
    /// </summary>
    internal void Round(Dossier d, RoundSeen r, double clarity, double skill, string by)
    {
        if (clarity < SeenEnough || r.Stake <= 0) return;
        double opening = (double)(r.OpeningBet > 0 ? r.OpeningBet : r.Stake);
        if (d.UsualBet > 0 && opening >= 50 && opening >= d.UsualBet * 8 && d.Books.Rounds > 5)
            Act(d, Deed.SuddenBigBet, clarity, by, Math.Min(2, opening / (d.UsualBet * 16)));
        d.UsualBet = d.UsualBet == 0 ? opening : d.UsualBet * 0.93 + opening * 0.07;
        d.Books.Add(r);
        double follow = 0.35 + 0.35 * clarity;
        double was = d.Danger, target = LuckTarget(d);
        d.Luck += (target - d.Luck) * follow;
        if (d.Danger > was) Note(d, was, Why.Luck, Icon.Dice, $"You win more than luck explains: {Chance(d.Books.Surprise)}.", by);
        else Note(d, was, Why.GaveBack, Icon.Dice, "You gave some of it back. They like that.", by);

        was = d.Danger;
        d.Money += (MoneyTarget(d) - d.Money) * follow;
        if (d.Danger > was) Note(d, was, Why.BigMoney, Icon.Money, "That is real money now, and it is theirs.", by);
        else Note(d, was, Why.GaveBack, Icon.Money, "You gave some of it back. They like that.", by);

        if (r.Count is not null)
        {
            // A dealer who cannot count sees a guest with moods. A good one sees a machine.
            double knows = Tools.Clamp01((skill - 0.25) / 0.6) * Math.Min(1, clarity * 1.5);
            was = d.Danger;
            double wish = CountTarget(d) * knows;
            if (wish > d.Counting) d.Counting += (wish - d.Counting) * 0.25;
            else d.Counting += (wish - d.Counting) * 0.04;
            if (d.Danger > was) Note(d, was, Why.Counting, Icon.Count, "Your bets go up when the big cards are due.", by);
            else Note(d, was, Why.CountCold, Icon.Count, "Your bets make no sense to them. Good.", by);
        }
    }

    /// <summary>Luck and money count more upstairs, too, but what the floor adds ends at 50 and 28: nobody is hunted only for an honest lucky evening.</summary>
    private double LuckTarget(Dossier d) { double b = Math.Min(80, LuckBar(d.Books.Surprise) * Temper); return Math.Max(b, Math.Min(50, b * d.Strict)); }
    /// <summary>One evening in 11 gets a look (20), one in 400 a scout (42), one in 160,000 the full treatment (76).</summary>
    private static double LuckBar(double s) => s <= 0.6 ? 0 : s <= 2.4 ? (s - 0.6) * 11.1 : s <= 6 ? 20 + (s - 2.4) * 6.1 : 42 + (s - 6) * 5.7;
    private double MoneyTarget(Dossier d) => d.Books.Net <= 0 ? 0 : Math.Max(14 * Temper, Math.Min(28, 14 * Temper * d.Strict)) * Math.Tanh(d.Books.Net / (PainfulWin * d.Scale));
    private double CountTarget(Dossier d) => Math.Min(70, Math.Max(0, d.Books.CountSurprise - 5) * 2.5 * Temper * d.Strict) * Tools.Clamp01((d.Books.BetSpread - 0.1) / 0.8);

    internal void Warned(Dossier d, double points, int number, bool shownOut)
    {
        double was = d.Danger;
        d.Heat = Math.Min(100, d.Heat + points * Temper * d.Strict);
        d.CalmMinutes = 0;
        Note(d, was, Why.Deed, Icon.Badge, number < 4 && !shownOut ? "Security wrote down warning " + number + "." : "Security showed you the door.", "The guard");
    }

    /// <summary>Something the house saw a person do (or, for the good deeds, enjoyed).</summary>
    internal void Act(Dossier d, Deed deed, double clarity, string by, double strength = 1)
    {
        if (clarity < SeenEnough) return;
        var (size, icon, text) = Deeds.Of(deed);
        // The same thing again within half an hour counts less, good and bad.
        int again = 0;
        for (int i = d.DeedTimes.Count - 1; i >= 0; i--)
            if (Clock - d.DeedTimes[i] > 30) { d.DeedTimes.RemoveAt(i); d.DeedKinds.RemoveAt(i); }
            else if (d.DeedKinds[i] == (int)deed) again++;
        d.DeedTimes.Add(Clock); d.DeedKinds.Add((int)deed);
        double was = d.Danger;
        if (size > 0)
        {
            d.Heat = Math.Min(100, d.Heat + size * strength * Temper * d.Strict * (0.5 + 0.5 * Math.Min(1, clarity * 1.6)) * Math.Pow(0.75, again));
            d.CalmMinutes = 0;
            Note(d, was, Why.Deed, icon, text, by);
        }
        else
        {
            // Kindness works on heat first, then a little on memory. It does not change arithmetic.
            double give = -size * strength * Math.Pow(0.55, again);
            double fromHeat = Math.Min(d.Heat, give);
            d.Heat -= fromHeat;
            d.Memory = Math.Max(0, d.Memory - (give - fromHeat) * 0.4);
            Note(d, was, Why.GoodDeed, icon, text, by);
        }
    }

    /// <summary>The house itself changes its mind: a talk went well, or somebody upstairs wants a word.</summary>
    internal void Adjust(Dossier d, double heat, string text, Icon icon = Icon.Note)
    {
        double was = d.Danger;
        if (heat >= 0) d.Heat = Math.Min(100, d.Heat + heat * d.Strict);
        else
        {
            double left = -heat;
            double Take(double have) { double x = Math.Min(have, left); left -= x; return have - x; }
            d.Heat = Take(d.Heat); d.Memory = Take(d.Memory); d.Counting = Take(d.Counting); d.Luck = Take(d.Luck); d.Money = Take(d.Money);
            // What was forgiven is forgiven in the books, too.
            if (d.Luck <= 0.01) d.Books.Net = Math.Min(d.Books.Net, d.Books.Expected);
            if (d.Counting <= 0.01) d.Books.Fade(0.5);
        }
        Note(d, was, Why.House, icon, text);
        UpdateStage(d);
    }

    /// <summary>Writes a face into the memory of the house, or out of it. Like every other movement it is told.</summary>
    internal void Remember(Dossier d, double memory, string text)
    {
        double was = d.Danger;
        d.Memory = memory;
        Note(d, was, Why.House, Icon.Face, text);
        UpdateStage(d);
    }

    /// <summary>Turns anger into memory: the bar stays where it is, but this part no longer cools down in an evening.</summary>
    internal static void Settle(Dossier d, double memory)
    {
        double move = Math.Min(d.Heat, Math.Max(0, memory - d.Memory));
        d.Heat -= move; d.Memory += move;
    }

    /// <summary>Time for everybody: books fade, tempers cool.</summary>
    internal void Tick(double minutes)
    {
        Clock += minutes;
        double fade = Math.Pow(0.5, minutes / HalfLife);
        foreach (var d in Files)
        {
            double was = d.Danger;
            d.Books.Fade(fade);
            d.CalmMinutes += minutes;
            d.Heat = Math.Max(0, d.Heat - HeatFade * minutes * (d.CalmMinutes > 10 ? 1.4 : 1));
            double slow = Math.Min(1, minutes / 6);
            double luck = LuckTarget(d), money = MoneyTarget(d);
            if (luck < d.Luck) d.Luck += (luck - d.Luck) * slow;
            if (money < d.Money) d.Money += (money - d.Money) * slow;
            d.Counting *= Math.Pow(0.5, minutes / 120);
            Note(d, was, Why.Time, Icon.Clock, "Time passes. People look at other people.");
            UpdateStage(d);
        }
    }

    /// <summary>A night goes by. Clean faces are forgotten, others stay in the book.</summary>
    internal void NextEvening()
    {
        for (int i = Files.Count - 1; i >= 0; i--)
        {
            var d = Files[i];
            double keep = Math.Max(d.Memory * 0.7, d.Barred ? 45 : d.Danger > 60 ? d.Danger * 0.45 : d.Danger > 40 ? d.Danger * 0.3 : 0);
            d.Memory = Math.Min(55, keep);
            d.Heat = 0; d.Luck *= 0.2; d.Money *= 0.2; d.Counting *= 0.4;
            d.Books.Fade(0.2);
            Array.Clear(d.Pending, 0, d.Pending.Length);
            d.DeedKinds.Clear(); d.DeedTimes.Clear(); d.LaughedAt = false; d.UsualBet = 0;
            d.Stage = Stage.Nobody;
            UpdateStage(d);
            d.EveningsSeen++;
            // Drawings fade. Nobody keeps a face for ever, unless it was once thrown out.
            for (int k = d.Sketches.Count - 1; k >= 0; k--)
            {
                d.Sketches[k].Quality = Math.Max(d.Barred ? 0.4 : 0, d.Sketches[k].Quality * 0.85);
                if (d.Sketches[k].Quality < 0.12 && d.Sketches.Count > 1) d.Sketches.RemoveAt(k);
            }
            if (!d.InBlackBook && d.Danger < 5) Files.RemoveAt(i);
        }
    }

    // ---- Faces ----

    /// <summary>Looks at a person for some minutes: the drawing gets better, silly clothes are enjoyed, old faces are recognised.
    /// Returns the file the person turned out to be in, when somebody recognised the face; otherwise null.</summary>
    /// <param name="here">Files of other people who are in the house right now: whoever stands over there cannot be this one as well.</param>
    internal Dossier? Watch(Suspect s, IReadOnlyList<Observer> eyes, double minutes, IRng rng, IReadOnlyCollection<int>? here = null)
    {
        Observer? best = null;
        s.Seen = s.Hidden ? 0 : Sight.Together(eyes, s.X, s.Z, s.Light, s.Crowd, out best);
        if (s.Seen < 0.05 || best is null) return null;
        var d = File(s.DossierId) ?? Open(s, rng);
        var page = Page(d, s.Look);
        page.Quality = Math.Min(d.Stage >= Stage.Watched ? 0.95 : 0.6, page.Quality + minutes * s.Seen * (0.004 + 0.02 * (int)d.Stage));

        if (!d.LaughedAt && s.Seen > 0.25 && Disguises.Remark(s.Look) is { } remark)
        {
            d.LaughedAt = true;
            double was = d.Danger;
            d.Heat = Math.Min(100, d.Heat + 14 * Temper * d.Strict * Disguises.Loudness(s.Look));
            page.Quality = Math.Max(page.Quality, 0.5);
            Note(d, was, Why.Deed, Icon.Face, remark, best.Name);
        }

        Dossier? found = null;
        double top = 0;
        foreach (var f in Files)
        {
            if (f == d || !f.InBlackBook || here is not null && here.Contains(f.Id)) continue;
            double p = RecognisePerMinute(f, s, best);
            if (p > top) { top = p; found = f; }
        }
        if (found is null || !rng.Chance(1 - Math.Pow(1 - Math.Min(0.95, top), minutes))) return null;
        Join(found, d, s, best.Name);
        return found;
    }

    /// <summary>The page of the black book that fits this look, or a new one.</summary>
    private static Sketch Page(Dossier d, Appearance look)
    {
        Sketch? page = null;
        double like = 0;
        foreach (var k in d.Sketches) { double a = Disguises.Alike(k.Look, look); if (a > like) { like = a; page = k; } }
        if (page is not null && like > 0.93) return page;
        page = new Sketch { Look = look.Copy(), Quality = 0.15 };
        d.Sketches.Add(page);
        if (d.Sketches.Count > 6) d.Sketches.RemoveAt(0);
        return page;
    }

    /// <summary>Chance per minute that these eyes connect a person with a page of the black book.</summary>
    public static double RecognisePerMinute(Dossier f, Suspect s, Observer o)
    {
        double match = 0;
        foreach (var k in f.Sketches)
            match = Math.Max(match, Tools.Clamp01((Disguises.Alike(k.Look, s.Look, s.Talking, f.Tricks) - 0.55) / 0.45) * (0.4 + 0.6 * k.Quality));
        double wanted = f.Barred || f.Caught > 0 ? 1.3 : 1;
        return Math.Pow(match, 1.4) * s.Seen * (0.25 + 0.75 * o.Skill) * wanted * 0.8;
    }

    private void Join(Dossier known, Dossier fresh, Suspect s, string by)
    {
        double was = fresh.Danger;
        foreach (var w in s.Look.Items)
        {
            bool old = false;
            foreach (var k in known.Sketches) foreach (var x in k.Look.Items) if (x.Id == w.Id) old = true;
            if (!old && w.Id != "own_clothes") known.Tricks.Add(w.Id);
        }
        foreach (var k in fresh.Sketches) { k.Quality = Math.Max(k.Quality, 0.55); known.Sketches.Add(k); }
        while (known.Sketches.Count > 6) known.Sketches.RemoveAt(0);
        known.Books.Join(fresh.Books);
        double heat = fresh.Heat, luck = Math.Max(known.Luck, fresh.Luck), counting = Math.Max(known.Counting, fresh.Counting);
        known.Luck = luck; known.Counting = counting; known.Money = Math.Max(known.Money, fresh.Money);
        known.Heat = Math.Min(100, Math.Max(known.Heat, heat) + (known.Barred ? 22 : 12) * Temper * fresh.Strict);
        known.Strict = fresh.Strict; known.Scale = fresh.Scale;
        for (int i = 0; i < known.Pending.Length; i++) known.Pending[i] = 0;
        Files.Remove(fresh);
        s.DossierId = known.Id;
        // The bar of this person jumps from the fresh file to the old one: tell it against what was shown before.
        Changes.Add(new DangerChange { DossierId = known.Id, Delta = known.Danger - was, Danger = known.Danger, Why = Why.Recognised, Icon = Icon.Face, By = by,
            Text = $"Recognised: \"{known.Alias}\"." });
        known.Best = Math.Max(known.Best, known.Danger);
        UpdateStage(known);
    }

    /// <summary>
    /// The person has changed. Out of sight and different enough, this is a new face with an empty file: returns true. In view it is
    /// only a new page in the old file, and an odd story for the staff room.
    /// </summary>
    internal bool Changed(Suspect s, double clarity, string by, IRng rng)
    {
        var d = File(s.DossierId);
        if (d is null) return true;
        if (clarity >= SeenEnough)
        {
            Page(d, s.Look).Quality = 0.6;
            Act(d, Deed.ChangedInView, clarity, by);
            return false;
        }
        double like = 0;
        foreach (var k in d.Sketches) like = Math.Max(like, Disguises.Alike(k.Look, s.Look, false, d.Tricks));
        if (like > 0.78) return false;
        double was = d.Danger;
        var n = Open(s, rng);
        Changes.Add(new DangerChange { DossierId = n.Id, Delta = -was, Danger = 0, Why = Why.NewFace, Icon = Icon.Face, Text = "A new face. Nobody knows it yet." });
        return true;
    }
}

/// <summary>What each deed is worth, and its plain reason.</summary>
public static class Deeds
{
    public static (double Size, Icon Icon, string Text) Of(Deed d) => d switch
    {
        Deed.SuddenBigBet => (6, Icon.Money, "A big bet out of nowhere."),
        Deed.CountingAloud => (4, Icon.Count, "Your lips move when you count."),
        Deed.HotSeat => (7, Icon.Chair, "You sit down exactly when the table gets good."),
        Deed.HitAndRun => (8, Icon.Door, "You left straight after a big win."),
        Deed.Fight => (16, Icon.Fist, "A fight. Everybody looked."),
        Deed.Theft => (28, Icon.Fist, "Somebody saw your hand where it should not be."),
        Deed.Questions => (6, Icon.Talk, "You ask a lot of questions."),
        Deed.BadCompany => (10, Icon.Eye, "You were seen with somebody they know."),
        Deed.Running => (5, Icon.Eye, "People only run here when they have a reason."),
        Deed.StaffDoor => (13, Icon.Door, "Staff only. You are not staff."),
        Deed.SaidNo => (9, Icon.Talk, "You said no to the manager. Politely. Still no."),
        Deed.StaredAtCamera => (3, Icon.Camera, "You looked straight into the camera."),
        Deed.BribeRefused => (12, Icon.Envelope, "The envelope came back, and somebody wrote down that it had come."),
        Deed.CaughtLying => (10, Icon.Talk, "Your story has a hole in it."),
        Deed.ManyCashOuts => (7, Icon.Money, "Many small visits to the cashier. The cashier counts, too."),
        Deed.NervousChips => (3, Icon.Dice, "You hide your big chips. They noticed the hiding."),
        Deed.SillyOutfit => (9, Icon.Face, "That outfit."),
        Deed.DisguiseSlipped => (15, Icon.Face, "Your disguise slipped, and somebody saw it."),
        Deed.ChangedInView => (16, Icon.Face, "You changed your face in front of them."),
        Deed.Noise => (6, Icon.Eye, "Too much noise around you."),
        Deed.StillHere => (7, Icon.Chair, "They have stopped smiling, and you are still playing."),
        Deed.Tip => (-4, Icon.Star, "You tipped well. The dealer remembers a nicer person."),
        Deed.SmallTalk => (-3, Icon.Talk, "You talked about nothing. It was lovely."),
        Deed.Drink => (-3, Icon.Glass, "You drink. People who count do not drink."),
        Deed.GoodStory => (-9, Icon.Talk, "They believe your story."),
        Deed.BribeTaken => (-16, Icon.Envelope, "The envelope did not come back."),
        Deed.Dinner => (-18, Icon.Glass, "You had dinner with the manager and used the right fork."),
        Deed.Photo => (-10, Icon.Camera, "You smiled for the photo. Now they have a photo."),
        Deed.StayedAfterWin => (-5, Icon.Chair, "You won and stayed. That is what guests do."),
        Deed.GaveUpSeat => (-3, Icon.Chair, "You gave up your seat. Clever people never do."),
        _ => (-20, Icon.Envelope, "You did them a favour. They are pretending not to like you."),
    };
}
