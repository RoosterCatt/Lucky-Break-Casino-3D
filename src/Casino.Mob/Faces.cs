using Casino.Core;

namespace Casino.Mob;

/// <summary>Where a piece of a disguise goes. Accent counts only when somebody talks with you, Walk only while you move.</summary>
public enum Part { Clothes, Hair, Beard, Glasses, Hat, Walk, Bag, Accent }

/// <summary>What kind of person a piece says you are. Two worlds that do not meet look silly together.</summary>
public enum Style { Plain, Smart, Work, Holiday, Flashy, Old, Sport }

/// <summary>What is bad for a piece.</summary>
[Flags] public enum Weak { None = 0, Rain = 1, Warmth = 2, Drink = 4, Scuffle = 8, Talk = 16 }

/// <summary>One line of the price list.</summary>
/// <param name="Hides">0..1: how much it changes how you look.</param>
/// <param name="Loud">0..1: how many heads turn.</param>
/// <param name="Lasts">Hours of normal wear before it gives up.</param>
/// <param name="Shady">Only from the man in the car park.</param>
public sealed record DisguiseItem(string Id, Part Part, string Name, decimal Price, double Hides, double Loud, Style Style, Weak Weak, double Lasts, string Pitch, bool Shady = false);

/// <summary>A piece somebody wears. Wear 0 (fresh) to 100 (it falls off).</summary>
public sealed class Worn
{
    public string Id { get; internal set; } = "";
    public double Wear { get; internal set; }
    public DisguiseItem Item => Disguises.Item(Id);
}

/// <summary>What cannot be taken off: made from a seed. The app builds the 3D figure from the same numbers.</summary>
public sealed class Body
{
    /// <summary>Each 0..1: height, build, shoulders, face, age.</summary>
    public double Height { get; internal set; }
    public double Build { get; internal set; }
    public double Shoulders { get; internal set; }
    public double Face { get; internal set; }
    public double Age { get; internal set; }

    internal static Body From(IRng rng) => new()
    {
        Height = rng.NextDouble(), Build = rng.NextDouble(), Shoulders = rng.NextDouble(), Face = rng.NextDouble(), Age = rng.NextDouble(),
    };

    public double Like(Body b) => 1 - Math.Min(1, 0.9 * (Math.Abs(Height - b.Height) + Math.Abs(Build - b.Build) + Math.Abs(Shoulders - b.Shoulders)
        + 2 * Math.Abs(Face - b.Face) + Math.Abs(Age - b.Age)) / 2);

    public string Words => (Height > 0.66 ? "tall" : Height < 0.33 ? "short" : "middling") + (Build > 0.66 ? ", broad" : Build < 0.33 ? ", thin" : "");
}

/// <summary>How a person looks right now: the body and what is worn on it.</summary>
public sealed class Appearance
{
    public Body Body { get; internal set; } = new();
    public List<Worn> Items { get; internal set; } = [];

    public Worn? At(Part part) { foreach (var w in Items) if (w.Item.Part == part) return w; return null; }

    public Appearance Copy()
    {
        var a = new Appearance { Body = Body };
        foreach (var w in Items) a.Items.Add(new Worn { Id = w.Id, Wear = w.Wear });
        return a;
    }

    /// <summary>Short words for the black book: "tall, thin, tweed jacket, false beard".</summary>
    public string Words
    {
        get
        {
            string s = Body.Words;
            foreach (var w in Items) if (w.Item.Part is not (Part.Accent or Part.Walk)) s += ", " + w.Item.Name.ToLowerInvariant();
            return s;
        }
    }
}

/// <summary>The price list, how alike two people look, and what makes a room turn round.</summary>
public static class Disguises
{
    public static readonly IReadOnlyList<DisguiseItem> All =
    [
        // Clothes
        new("own_clothes", Part.Clothes, "Your own jacket", 0, 0.30, 0.00, Style.Plain, Weak.None, 999, "It knows your elbows."),
        new("grey_suit", Part.Clothes, "Grey suit", 320, 0.75, 0.00, Style.Smart, Weak.None, 60, "Nobody ever described a man in a grey suit."),
        new("tweed", Part.Clothes, "Tweed jacket", 180, 0.75, 0.05, Style.Old, Weak.Warmth, 50, "Comes with a pipe burn and opinions."),
        new("holiday_shirt", Part.Clothes, "Holiday shirt", 45, 0.70, 0.15, Style.Holiday, Weak.None, 40, "Parrots. People look at the parrots."),
        new("tracksuit", Part.Clothes, "Tracksuit", 60, 0.70, 0.10, Style.Sport, Weak.None, 50, "You will not be asked to run. It just looks that way."),
        new("overalls", Part.Clothes, "Boiler suit", 90, 0.80, 0.05, Style.Work, Weak.None, 60, "Carry a spanner and every door is yours."),
        new("waiter_jacket", Part.Clothes, "Waiter's jacket", 240, 0.80, 0.00, Style.Work, Weak.None, 40, "One of ours. Guests will order from you. Guards will not see you.", true),
        new("gold_jacket", Part.Clothes, "Gold jacket", 480, 0.85, 0.45, Style.Flashy, Weak.None, 40, "They will remember the jacket. Only the jacket."),
        new("raincoat", Part.Clothes, "Long raincoat", 130, 0.75, 0.10, Style.Plain, Weak.Warmth, 60, "Very discreet. Outdoors."),
        new("cardigan", Part.Clothes, "Cardigan", 35, 0.65, 0.00, Style.Old, Weak.None, 50, "Smells of mints. Nobody has ever been afraid of a cardigan."),
        // Hair
        new("wig_grey", Part.Hair, "Grey wig", 140, 0.65, 0.05, Style.Old, Weak.Scuffle | Weak.Warmth, 9, "Adds twenty years. The knees you bring yourself."),
        new("wig_curls", Part.Hair, "Curly wig", 110, 0.75, 0.15, Style.Plain, Weak.Scuffle | Weak.Warmth, 9, "It has more personality than some guests."),
        new("wig_fringe", Part.Hair, "Dark wig with a fringe", 160, 0.75, 0.05, Style.Smart, Weak.Scuffle | Weak.Warmth, 11, "Real hair. Best not to ask whose."),
        new("dye_black", Part.Hair, "Black hair dye", 18, 0.45, 0.05, Style.Plain, Weak.Rain | Weak.Warmth, 14, "Permanent. Until it rains."),
        new("dye_red", Part.Hair, "Red hair dye", 18, 0.55, 0.15, Style.Plain, Weak.Rain | Weak.Warmth, 14, "Everybody will say 'the redhead'. Which you are not."),
        new("shaved", Part.Hair, "A shaved head", 12, 0.65, 0.05, Style.Plain, Weak.None, 30, "Cheapest wig in the world."),
        // Beards
        new("beard_full", Part.Beard, "Full beard", 120, 0.80, 0.10, Style.Plain, Weak.Warmth | Weak.Drink | Weak.Scuffle | Weak.Talk, 5, "Do not laugh. I mean it. The glue."),
        new("moustache", Part.Beard, "Moustache", 40, 0.45, 0.10, Style.Old, Weak.Warmth | Weak.Drink | Weak.Talk, 6, "Two in the box, in case one goes in the soup."),
        new("stubble", Part.Beard, "Painted stubble", 15, 0.25, 0.00, Style.Work, Weak.Rain | Weak.Warmth, 8, "Four days without shaving in four minutes."),
        new("goatee", Part.Beard, "Goatee", 65, 0.50, 0.10, Style.Smart, Weak.Warmth | Weak.Drink | Weak.Talk, 6, "Makes everything you say sound like jazz."),
        // Glasses
        new("glasses_thick", Part.Glasses, "Thick glasses", 30, 0.55, 0.05, Style.Old, Weak.Scuffle, 80, "You will not see much. Neither will they."),
        new("glasses_wire", Part.Glasses, "Wire glasses", 45, 0.40, 0.00, Style.Smart, Weak.Scuffle, 80, "Plus ten points at arithmetic."),
        new("sunglasses", Part.Glasses, "Sunglasses", 25, 0.60, 0.25, Style.Holiday, Weak.Scuffle, 80, "Hides the eyes. Tells the room you are hiding the eyes."),
        new("eyepatch", Part.Glasses, "Eye patch", 12, 0.60, 0.45, Style.Flashy, Weak.Scuffle, 80, "Remember which eye. You would be surprised."),
        // Hats
        new("cap", Part.Hat, "Baseball cap", 15, 0.45, 0.05, Style.Sport, Weak.Scuffle, 80, "Cameras hate it. Doormen too."),
        new("fedora", Part.Hat, "Fedora", 70, 0.50, 0.15, Style.Smart, Weak.Scuffle, 80, "In this place? Brave."),
        new("sun_hat", Part.Hat, "Wide sun hat", 30, 0.60, 0.25, Style.Holiday, Weak.Scuffle, 80, "Shade for three."),
        new("flat_cap", Part.Hat, "Flat cap", 25, 0.45, 0.00, Style.Old, Weak.Scuffle, 80, "Belongs to somebody's uncle. Everybody's, really."),
        new("cowboy_hat", Part.Hat, "Cowboy hat", 85, 0.55, 0.40, Style.Flashy, Weak.Scuffle, 80, "Do not say 'howdy'. You will want to. Do not."),
        // Walk
        new("limp", Part.Walk, "A limp", 0, 0.50, 0.05, Style.Old, Weak.Drink, 6, "Free. A pebble in the shoe helps you to remember the leg."),
        new("swagger", Part.Walk, "A swagger", 0, 0.45, 0.20, Style.Flashy, Weak.Drink, 6, "Walk as if you had been paid to arrive."),
        new("shuffle", Part.Walk, "A shuffle", 0, 0.50, 0.00, Style.Old, Weak.Drink, 6, "Small steps. The bus will wait."),
        new("lifts", Part.Walk, "Shoes with lifts", 210, 0.60, 0.05, Style.Smart, Weak.Drink | Weak.Scuffle, 10, "Two inches. You will look down on people for the first time."),
        // Bags
        new("shopping", Part.Bag, "Shopping bags", 8, 0.35, 0.00, Style.Old, Weak.None, 40, "A leek on top. The leek is the secret."),
        new("camera_bag", Part.Bag, "Camera round the neck", 60, 0.40, 0.10, Style.Holiday, Weak.None, 80, "Tourists photograph carpets. Point it at the carpet."),
        new("tool_box", Part.Bag, "Tool box", 45, 0.45, 0.00, Style.Work, Weak.None, 80, "Empty. Money fits in it, I am told."),
        new("briefcase", Part.Bag, "Briefcase", 90, 0.40, 0.05, Style.Smart, Weak.None, 80, "Hold it as if it were boring."),
        new("gym_bag", Part.Bag, "Gym bag", 30, 0.35, 0.05, Style.Sport, Weak.None, 60, "The socks inside are part of the disguise. Nobody opens it twice."),
        // Accents
        new("posh", Part.Accent, "A posh voice", 0, 0.60, 0.05, Style.Smart, Weak.Drink | Weak.Talk, 5, "Speak as if every sentence were a favour."),
        new("mumble", Part.Accent, "A mumble", 0, 0.50, 0.00, Style.Plain, Weak.Talk, 8, "Nobody can repeat what nobody understood."),
        new("hoarse", Part.Accent, "A lost voice", 6, 0.55, 0.05, Style.Plain, Weak.Talk, 5, "Throat sweets included. Point at things."),
        new("showman", Part.Accent, "A showman's voice", 0, 0.60, 0.30, Style.Flashy, Weak.Drink | Weak.Talk, 5, "Ladies and gentlemen, a terrible idea."),
    ];

    /// <summary>Sets that belong together: the house sees a type, not a person.</summary>
    public static readonly IReadOnlyList<(string Name, string[] Items, double Bonus, string Line)> Costumes =
    [
        ("The plumber", ["overalls", "tool_box"], 0.12, "Somebody must have called one."),
        ("The accountant", ["grey_suit", "glasses_wire", "briefcase"], 0.18, "You have never looked so much like nobody."),
        ("Somebody's grandparent", ["cardigan", "shopping", "shuffle"], 0.16, "Two people have already offered you a chair."),
        ("The tourist", ["holiday_shirt", "camera_bag"], 0.12, "A waitress explains the carpet to you."),
        ("The late show", ["gold_jacket", "showman", "swagger"], 0.10, "People ask when you are on. Say eleven."),
        ("The professor", ["tweed", "glasses_thick", "moustache"], 0.12, "You look like a person who has lost a book in every room."),
        ("The staff", ["waiter_jacket"], 0.15, "Table nine wants two gin fizzes. Nod."),
        ("Second place", ["tracksuit", "cap", "gym_bag"], 0.12, "You look like the runner-up of something small."),
    ];

    private static readonly Dictionary<string, DisguiseItem> ById = Index();
    private static Dictionary<string, DisguiseItem> Index() { var d = new Dictionary<string, DisguiseItem>(); foreach (var i in All) d[i.Id] = i; return d; }

    public static DisguiseItem Item(string id) => ById.TryGetValue(id, out var i) ? i : throw new ArgumentException("There is no such piece: " + id);
    public static bool Exists(string id) => ById.ContainsKey(id);

    /// <summary>How much each part counts when somebody compares you with a sketch. Together 1.</summary>
    private static double Weight(Part p) => p switch
    {
        Part.Clothes => 0.18, Part.Hair => 0.15, Part.Beard => 0.12, Part.Glasses => 0.09, Part.Hat => 0.09, Part.Walk => 0.07, Part.Bag => 0.03, _ => 0.05,
    };
    private const double BodyWeight = 0.22;

    /// <summary>
    /// 0 (strangers) to 1 (the same person in the same clothes). <paramref name="tricks"/> are pieces the house has seen through
    /// before: they hide less every time.
    /// </summary>
    public static double Alike(Appearance a, Appearance b, bool heardVoice = false, IReadOnlyList<string>? tricks = null)
    {
        double sum = BodyWeight * a.Body.Like(b.Body), all = BodyWeight;
        for (var p = Part.Clothes; p <= Part.Accent; p++)
        {
            if (p == Part.Accent && !heardVoice) continue;
            double w = Weight(p);
            all += w;
            Worn? x = a.At(p), y = b.At(p);
            if (x?.Id == y?.Id) { sum += w; continue; }
            sum += w * (1 - Math.Max(Hide(x, tricks), Hide(y, tricks)));
        }
        double like = sum / all;
        // A set that makes a type hides the person inside it.
        if (CostumeOf(a) != CostumeOf(b)) like -= Math.Max(CostumeBonus(a), CostumeBonus(b));
        // Two strangers in the same grey suit are still two strangers.
        return Tools.Clamp01(like * (0.5 + 0.5 * a.Body.Like(b.Body)));
    }

    private static double Hide(Worn? w, IReadOnlyList<string>? tricks)
    {
        if (w is null) return 0;
        double h = w.Item.Hides * (1 - 0.6 * w.Wear / 100);
        if (tricks is not null) foreach (var t in tricks) if (t == w.Id) h *= 0.72;
        return h;
    }

    public static string? CostumeOf(Appearance a)
    {
        foreach (var c in Costumes) if (Array.TrueForAll(c.Items, id => Has(a, id))) return c.Name;
        return null;
    }

    public static string? CostumeLine(Appearance a)
    {
        foreach (var c in Costumes) if (c.Name == CostumeOf(a)) return c.Line;
        return null;
    }

    private static double CostumeBonus(Appearance a)
    {
        foreach (var c in Costumes) if (c.Name == CostumeOf(a)) return c.Bonus;
        return 0;
    }

    private static bool Has(Appearance a, string id) { foreach (var w in a.Items) if (w.Id == id) return true; return false; }

    /// <summary>0 (furniture) to 1 (a parade): how much this look makes a room turn round. Above 0.55 the house notices the outfit itself.</summary>
    public static double Loudness(Appearance a)
    {
        double loud = 0;
        bool smart = false, work = false, holiday = false, flashy = false, sport = false, old = false;
        foreach (var w in a.Items)
        {
            loud += w.Item.Loud;
            switch (w.Item.Style)
            {
                case Style.Smart: smart = true; break; case Style.Work: work = true; break; case Style.Holiday: holiday = true; break;
                case Style.Flashy: flashy = true; break; case Style.Sport: sport = true; break; case Style.Old: old = true; break;
            }
        }
        int worlds = (smart ? 1 : 0) + (work ? 1 : 0) + (holiday ? 1 : 0) + (flashy ? 1 : 0) + (sport ? 1 : 0) + (old ? 1 : 0);
        if (worlds > 2) loud += 0.18 * (worlds - 2);
        if (work && (flashy || smart || holiday)) loud += 0.15;
        // Glasses, hat and beard at once: the three wise monkeys of not being seen.
        if (a.At(Part.Glasses) is not null && a.At(Part.Hat) is not null && a.At(Part.Beard) is not null) loud += 0.15;
        return Tools.Clamp01(loud - (CostumeOf(a) is null ? 0 : 0.15));
    }

    /// <summary>What the room thinks of a silly mix. Null when there is nothing to laugh about.</summary>
    public static string? Remark(Appearance a)
    {
        if (Loudness(a) < 0.55) return null;
        foreach (var (x, y, line) in SillyPairs) if (Has(a, x) && Has(a, y)) return line;
        return "Nobody is sure what you are. Everybody is looking for the answer.";
    }

    private static readonly (string, string, string)[] SillyPairs =
    [
        ("eyepatch", "sunglasses", "One of these two is not needed."),
        ("cowboy_hat", "waiter_jacket", "Since when do the waiters have a ranch?"),
        ("cowboy_hat", "eyepatch", "Children think you are wonderful. There are no children in here. Everybody else looks."),
        ("eyepatch", "gold_jacket", "You look like a pirate who had a good year."),
        ("overalls", "fedora", "The best-dressed blocked drain in town."),
        ("overalls", "gold_jacket", "Two jackets, two jobs, no sense."),
        ("overalls", "cowboy_hat", "A plumber with a horse. The horse is a worry."),
        ("tracksuit", "fedora", "You look like a detective who missed the bus."),
        ("sun_hat", "sunglasses", "It is night. You are indoors. The hat has its own shadow."),
        ("sun_hat", "raincoat", "Prepared for all weather. There is no weather in a casino."),
        ("tweed", "cowboy_hat", "A lecture about cattle seems possible."),
        ("showman", "cardigan", "The loudest cardigan in the county."),
        ("limp", "swagger", "Pick one leg."),
    ];

    /// <summary>What it says when a piece gives up, by part.</summary>
    internal static IReadOnlyList<string> SlipLines(Part p) => p switch
    {
        Part.Beard => ["Your beard has moved to your collar.", "One end of the beard is free, and curious.", "Something hairy is in your drink. It is yours."],
        Part.Hair => ["Your hair is facing the other way.", "A dark drop runs down your forehead. It is hair.", "You turned your head. The hair stayed."],
        Part.Accent => ["For one sentence you spoke like yourself.", "Your voice went home without you."],
        Part.Walk => ["You limped on the wrong leg.", "You forgot how you walk. Everybody knows how they walk."],
        Part.Hat => ["Your hat is on the floor, and the camera has your face.", "Somebody handed you your hat back. Friendly. Observant."],
        Part.Glasses => ["The glasses hang from one ear.", "You read the small print without the glasses. Oh dear."],
        _ => ["A seam gives up.", "The price tag was still on. It is now on show."],
    };

    /// <summary>A stranger's normal clothes: no false parts, just what people wear. For guests of the computer.</summary>
    internal static Appearance Everyday(IRng rng)
    {
        var a = new Appearance { Body = Body.From(rng) };
        a.Items.Add(new Worn { Id = rng.Pick(new[] { "grey_suit", "tweed", "holiday_shirt", "tracksuit", "cardigan", "raincoat" }) });
        if (rng.Chance(0.3)) a.Items.Add(new Worn { Id = rng.Pick(new[] { "glasses_thick", "glasses_wire" }) });
        if (rng.Chance(0.2)) a.Items.Add(new Worn { Id = rng.Pick(new[] { "cap", "flat_cap" }) });
        return a;
    }

    /// <summary>A professional's disguise: three to five pieces that do not fight each other.</summary>
    internal static Appearance Professional(IRng rng, Body body)
    {
        Appearance best = null!;
        for (int i = 0; i < 12; i++)
        {
            var a = new Appearance { Body = body };
            for (var p = Part.Clothes; p <= Part.Accent; p++)
                if (p == Part.Clothes || rng.Chance(0.55))
                {
                    var choice = new List<DisguiseItem>();
                    foreach (var item in All) if (item.Part == p && item.Id != "own_clothes") choice.Add(item);
                    a.Items.Add(new Worn { Id = rng.Pick(choice).Id });
                }
            if (best is null || Loudness(a) < Loudness(best)) best = a;
        }
        return best;
    }
}
