namespace Casino.Manager;

public enum GoodKind { Furniture, Plant, Picture, Statue, Screen, Bin, Bench, Sign, Lamp, Wallpaper, Floor, Ceiling, Neon }

/// <summary>The taste of a thing. Things that match lift a room, a wild mix does not.</summary>
public enum Taste { Plain, Classic, Modern, Garden, Vegas, Noir }

/// <summary>One thing from the shop that is not a game. Wallpapers, floors, ceilings and neon belong to a room; their price is for 100 square metres of it.
/// All others are put on the floor or hung on a wall and take Width x Depth metres.</summary>
public sealed record GoodInfo(string Id, GoodKind Kind, string Name, decimal Price, int Level, double NeedsStars, int Comfort, Taste Taste, double Width, double Depth, string Text)
{
    public bool IsSurface => Kind >= GoodKind.Wallpaper;
    /// <summary>Pictures and screens hang on a wall and take no floor.</summary>
    public bool OnWall => Kind is GoodKind.Picture or GoodKind.Screen;
}

/// <summary>Everything the shop sells besides games.</summary>
public static class Goods
{
    private const string Cosy = "Guests feel at home.", Green = "Fresh green. Guests feel better.", Lucky = "Winners touch it for luck and tip more.",
        Watch = "Waiting feels shorter.", Tidy = "Less dirt on the floor.", Rest = "Tired guests sit down and stay longer.", Show = "People find your games.", Glow = "Warm light for one corner.",
        Walls = "New walls for a room.", Ground = "A new floor for a room.", Above = "A new ceiling for a room.", Light = "Neon light for a room.";

    public static IReadOnlyList<GoodInfo> All { get; } =
    [
        new("stool-red", GoodKind.Furniture, "Red bar stool", 60, 1, 0, 1, Taste.Vegas, .45, .45, Cosy),
        new("plant-fern", GoodKind.Plant, "Fern in a pot", 90, 1, 0, 2, Taste.Garden, .5, .5, Green),
        new("bin-steel", GoodKind.Bin, "Steel bin", 70, 1, 0, 0, Taste.Plain, .35, .35, Tidy),
        new("wall-cream", GoodKind.Wallpaper, "Cream stripes", 250, 1, 0, 2, Taste.Plain, 0, 0, Walls),
        new("bench-wood", GoodKind.Bench, "Wooden bench", 180, 2, 0, 1, Taste.Classic, 1.4, .5, Rest),
        new("floor-red", GoodKind.Floor, "Red carpet", 500, 2, 0, 3, Taste.Classic, 0, 0, Ground),
        new("wall-damask", GoodKind.Wallpaper, "Red damask", 400, 3, 0, 4, Taste.Classic, 0, 0, Walls),
        new("wall-leaves", GoodKind.Wallpaper, "Big leaves", 380, 3, 0, 4, Taste.Garden, 0, 0, Walls),
        new("wall-night", GoodKind.Wallpaper, "Midnight blue", 380, 3, 0, 4, Taste.Noir, 0, 0, Walls),
        new("neon-red", GoodKind.Neon, "Red neon", 300, 3, 0, 2, Taste.Vegas, 0, 0, Light),
        new("neon-blue", GoodKind.Neon, "Blue neon", 300, 4, 0, 2, Taste.Modern, 0, 0, Light),
        new("picture-ship", GoodKind.Picture, "Picture of a ship", 150, 4, 0, 2, Taste.Classic, 1.2, .1, Cosy),
        new("sign-slots", GoodKind.Sign, "Arrow sign", 220, 4, 0, 1, Taste.Vegas, .5, .4, Show),
        new("sofa-green", GoodKind.Furniture, "Green sofa", 420, 5, 0, 4, Taste.Garden, 1.8, .9, Cosy),
        new("screen-sport", GoodKind.Screen, "Sports screen", 700, 6, 0, 1, Taste.Modern, 1.6, .15, Watch),
        new("floor-oak", GoodKind.Floor, "Oak boards", 700, 6, 0, 4, Taste.Garden, 0, 0, Ground),
        new("neon-gold", GoodKind.Neon, "Gold neon", 350, 6, 0, 3, Taste.Classic, 0, 0, Light),
        new("wall-diamond", GoodKind.Wallpaper, "Gold diamonds", 500, 7, 0, 5, Taste.Vegas, 0, 0, Walls),
        new("lamp-floor", GoodKind.Lamp, "Floor lamp", 160, 7, 0, 2, Taste.Classic, .4, .4, Glow),
        new("ceiling-stucco", GoodKind.Ceiling, "White stucco", 450, 8, 0, 3, Taste.Classic, 0, 0, Above),
        new("palm-big", GoodKind.Plant, "Big palm", 260, 8, 0, 4, Taste.Garden, .9, .9, Green),
        new("floor-stars", GoodKind.Floor, "Star carpet", 650, 9, 0, 4, Taste.Vegas, 0, 0, Ground),
        new("wall-steel", GoodKind.Wallpaper, "Brushed steel", 550, 10, 0, 5, Taste.Modern, 0, 0, Walls),
        new("statue-cat", GoodKind.Statue, "Golden lucky cat", 900, 10, 1.5, 2, Taste.Vegas, .7, .7, Lucky),
        new("bin-brass", GoodKind.Bin, "Brass bin", 190, 12, 0, 1, Taste.Classic, .35, .35, Tidy),
        new("bench-velvet", GoodKind.Bench, "Velvet bench", 460, 12, 0, 3, Taste.Noir, 1.5, .6, Rest),
        new("neon-violet", GoodKind.Neon, "Violet neon", 400, 12, 0, 3, Taste.Noir, 0, 0, Light),
        new("floor-black", GoodKind.Floor, "Black and white tiles", 900, 13, 0, 5, Taste.Noir, 0, 0, Ground),
        new("wall-brick", GoodKind.Wallpaper, "Old brick", 450, 13, 0, 5, Taste.Noir, 0, 0, Walls),
        new("ceiling-mirror", GoodKind.Ceiling, "Mirror ceiling", 1200, 14, 0, 4, Taste.Vegas, 0, 0, Above),
        new("sofa-chrome", GoodKind.Furniture, "Chrome armchair", 380, 15, 0, 4, Taste.Modern, .9, .9, Cosy),
        new("picture-jazz", GoodKind.Picture, "Jazz poster", 240, 15, 0, 3, Taste.Noir, 1, .1, Cosy),
        new("wall-palms", GoodKind.Wallpaper, "Palm beach", 600, 16, 2, 6, Taste.Garden, 0, 0, Walls),
        new("neon-green", GoodKind.Neon, "Green neon", 350, 16, 0, 3, Taste.Garden, 0, 0, Light),
        new("screen-wall", GoodKind.Screen, "Giant screen", 2600, 18, 2, 3, Taste.Modern, 3.2, .2, Watch),
        new("floor-marble", GoodKind.Floor, "White marble", 1500, 18, 2, 6, Taste.Classic, 0, 0, Ground),
        new("wall-silk", GoodKind.Wallpaper, "Green silk", 900, 19, 2, 7, Taste.Classic, 0, 0, Walls),
        new("statue-lion", GoodKind.Statue, "Marble lion", 2400, 19, 2, 4, Taste.Classic, 1.2, .8, Lucky),
        new("lamp-tube", GoodKind.Lamp, "Light column", 420, 20, 0, 3, Taste.Modern, .4, .4, Glow),
        new("wall-circuit", GoodKind.Wallpaper, "Light lines", 850, 21, 2, 7, Taste.Modern, 0, 0, Walls),
        new("sign-big", GoodKind.Sign, "Moving light sign", 1100, 21, 2, 2, Taste.Vegas, 1, .5, Show),
        new("plant-orchid", GoodKind.Plant, "Orchid table", 520, 23, 2, 6, Taste.Garden, .8, .8, Green),
        new("ceiling-stars", GoodKind.Ceiling, "Night sky", 1800, 23, 2, 6, Taste.Noir, 0, 0, Above),
        new("floor-glass", GoodKind.Floor, "Lit glass floor", 2200, 25, 2.5, 7, Taste.Modern, 0, 0, Ground),
        new("picture-old", GoodKind.Picture, "Old master, a copy", 1500, 25, 2.5, 5, Taste.Classic, 1.6, .1, Cosy),
        new("sofa-leather", GoodKind.Furniture, "Leather sofa", 1300, 26, 2.5, 7, Taste.Noir, 2.1, .95, Cosy),
        new("wall-show", GoodKind.Wallpaper, "Show curtain", 1000, 26, 2.5, 8, Taste.Vegas, 0, 0, Walls),
        new("neon-white", GoodKind.Neon, "White neon", 600, 27, 0, 4, Taste.Modern, 0, 0, Light),
        new("statue-dice", GoodKind.Statue, "Giant dice", 3200, 27, 2.5, 5, Taste.Vegas, 1.4, 1.4, Lucky),
        new("floor-jade", GoodKind.Floor, "Jade tiles", 2400, 29, 3, 8, Taste.Garden, 0, 0, Ground),
        new("ceiling-glass", GoodKind.Ceiling, "Coloured glass dome", 3500, 30, 3, 8, Taste.Garden, 0, 0, Above),
        new("fountain", GoodKind.Statue, "Fountain", 7500, 31, 3, 9, Taste.Garden, 2.4, 2.4, Lucky),
        new("wall-leather", GoodKind.Wallpaper, "Buttoned leather", 1600, 33, 3, 9, Taste.Noir, 0, 0, Walls),
        new("aquarium", GoodKind.Furniture, "Aquarium", 5200, 34, 3, 9, Taste.Modern, 2.4, .7, Watch),
        new("floor-royal", GoodKind.Floor, "Royal carpet", 3000, 35, 3.5, 9, Taste.Classic, 0, 0, Ground),
        new("piano", GoodKind.Furniture, "Grand piano", 9500, 37, 3.5, 10, Taste.Noir, 1.6, 2.2, Cosy),
        new("lamp-crystal", GoodKind.Lamp, "Crystal tree of light", 8000, 38, 3.5, 10, Taste.Classic, 1.6, 1.6, Glow),
        new("statue-gold", GoodKind.Statue, "Your statue in gold", 25000, 39, 4, 10, Taste.Vegas, 1.2, 1.2, Lucky),
    ];

    private static readonly Dictionary<string, GoodInfo> ById = Index();
    private static Dictionary<string, GoodInfo> Index() { var d = new Dictionary<string, GoodInfo>(); foreach (var g in All) d.Add(g.Id, g); return d; }

    public static GoodInfo? Find(string id) => ById.TryGetValue(id, out var g) ? g : null;

    /// <summary>The floor a game takes with its dealer but without the chairs, in metres: width (left to right for a player) and depth.</summary>
    public static (double Width, double Depth) SizeOf(GameKind kind) => kind switch
    {
        GameKind.Slot => (.7, .7),
        GameKind.Roulette => (2.9, 2.0),
        GameKind.Craps => (3.4, 2.2),
        GameKind.Baccarat => (2.8, 2.0),
        GameKind.Poker => (2.7, 1.9),
        GameKind.MoneyWheel => (2.4, 1.2),
        GameKind.Keno or GameKind.Bingo => (2.4, 1.4),
        GameKind.Scoundrel or GameKind.Pazaak => (1.8, 1.6),
        _ => (2.3, 1.8), // blackjack, ultimate
    };
}
