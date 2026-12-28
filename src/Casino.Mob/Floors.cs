namespace Casino.Mob;

/// <param name="Price">Own money (pocket + boot - everything borrowed) that opens it, once and for good.</param>
/// <param name="Factor">Every raise of the danger bar is multiplied by it.</param>
/// <param name="Warnings">With this one the guards show somebody out.</param>
public sealed record FloorDef(int Number, string Name, decimal Price, double Factor, int Warnings, decimal MaxBet, string Text);

/// <summary>One guest of the lift.</summary>
public sealed class FloorGuest
{
    public int Player { get; internal set; }
    public int Floor { get; internal set; } = 1;
    /// <summary>The highest floor this guest has been on. The first ride to a new one is free, even with a bar at "Watched".</summary>
    public int Been { get; internal set; } = 1;
    /// <summary>Own money as the app reported it last.</summary>
    public decimal Own { get; internal set; }
    /// <summary>Somebody from outside: what he had when he came (Start) does not count as earned here.</summary>
    public bool Visitor { get; internal set; }
    public bool Counted { get; internal set; }
    public decimal Start { get; internal set; }
}

internal sealed class FloorState
{
    public int Version { get; set; } = 1;
    public decimal Highest { get; set; }
    /// <summary>The most own money of a visitor who is here now: opens floors as long as the visit lasts.</summary>
    public decimal Visit { get; set; }
    public List<FloorGuest> Guests { get; set; } = [];
}

/// <summary>
/// Which floors are open and who is where. <see cref="GuestGame.Floors"/> has one; in a quiet house, where there is no GuestGame, the app keeps
/// one of its own: then money alone decides. One player opens a floor for everybody, and it stays open.
/// </summary>
public sealed class FloorBook
{
    public static readonly IReadOnlyList<FloorDef> All =
    [
        new(1, "Main Hall", 0, 1, 4, 500, "Everybody is welcome here. That is the business model."),
        new(2, "The Velvet Lounge", 10_000, 1.25, 4, 2_000, "A rope, a lift, a bar of its own. The light is soft, so that nobody sees the prices."),
        new(3, "The Gallery", 50_000, 1.5, 3, 5_000, "Art on the walls, and people who look at it to avoid each other."),
        new(4, "The Club", 100_000, 1.9, 3, 10_000, "Members only. Nobody remembers how one becomes one. They remember who is not."),
        new(5, "The Counting Floor", 500_000, 2.4, 2, 50_000, "Offices, cameras, a long corridor. Hardly any guests, and that includes you."),
        new(6, "The Penthouse", 1_000_000, 3, 1, 100_000, "Mr. Sunday's floor. There is nothing above it but weather."),
    ];
    private readonly FloorState _s;

    internal FloorBook(FloorState s) => _s = s;
    public static FloorBook New() => new(new FloorState());
    public static FloorBook Load(string json) => new(SaveText.Read<FloorState>(json));
    public string Save() => SaveText.Write(_s);

    /// <summary>The most own money anybody here ever had.</summary>
    public decimal Highest => _s.Highest;
    /// <summary>What the shared pot is worth now: it opens floors for as long as it is there. Not saved.</summary>
    public decimal Pot { get; set; }
    /// <summary>Number of the highest open floor.</summary>
    public int Open { get { int n = 1; foreach (var f in All) if (Math.Max(Math.Max(_s.Highest, _s.Visit), Pot) >= f.Price) n = f.Number; return n; } }
    /// <summary>The next one to earn, null when all are open.</summary>
    public FloorDef? Next => Open < All.Count ? All[Open] : null;

    private FloorGuest Of(int player)
    {
        foreach (var g in _s.Guests) if (g.Player == player) return g;
        var n = new FloorGuest { Player = player }; _s.Guests.Add(n); return n;
    }

    /// <summary>The floor this player is on.</summary>
    public FloorDef FloorOf(int player) { foreach (var g in _s.Guests) if (g.Player == player) return All[g.Floor - 1]; return All[0]; }

    /// <summary>Own money of a player: pocket + boot - everything borrowed. Returns how many floors it has just opened (mostly 0).</summary>
    public int Own(int player, decimal amount)
    {
        int was = Open;
        var g = Of(player);
        if (g.Visitor && !g.Counted) { g.Counted = true; g.Start = amount; }
        g.Own = amount; if (g.Visitor) _s.Visit = Math.Max(_s.Visit, amount);
        _s.Highest = Math.Max(_s.Highest, g.Visitor ? amount - g.Start : amount);
        return Open - was;
    }

    /// <summary>For another book of the same people (the house was quiet and is not any more, or the other way round).</summary>
    public void Take(decimal highest) => _s.Highest = Math.Max(_s.Highest, highest);

    /// <summary>May this player take the lift there? Down always; up only to open floors, and with a bar below "Watched" (see <see cref="First"/>).</summary>
    public Reply CanRide(int player, int floor, Stage stage = Stage.Nobody)
    {
        int now = FloorOf(player).Number;
        if (floor < 1 || floor > All.Count) return Reply.No("The lift has no button for that.");
        if (floor == now) return Reply.No("You are already there. The lift is too polite to say so.");
        if (floor < now) return Reply.Yes();
        if (floor > Open) return Reply.No($"{All[floor - 1].Name} opens at {Tools.Money(All[floor - 1].Price)} of your own. The lift man can count.");
        if (stage >= Stage.Watched && !First(player, floor, stage)) return Reply.No("\"Perhaps later,\" says the lift man. He has a small photograph in his cap. It is of you.");
        return Reply.Yes();
    }

    /// <summary>Earned and never seen: the win that opens a floor is mostly the one that makes them look, so "Watched" does not count the first time.</summary>
    internal bool First(int player, int floor, Stage stage) { if (stage > Stage.Watched) return false; foreach (var g in _s.Guests) if (g.Player == player) return floor > g.Been; return floor > 1; }

    public Reply Ride(int player, int floor, Stage stage = Stage.Nobody)
    {
        var r = CanRide(player, floor, stage);
        if (!r.Ok) return r;
        Put(player, floor);
        return Reply.Yes($"{All[floor - 1].Name}. {All[floor - 1].Text}");
    }

    /// <summary>Back in the hall without the lift: thrown out, gone home, brought down.</summary>
    public void Down(int player) { if (FloorOf(player).Number > 1) Of(player).Floor = 1; }
    internal void Put(int player, int floor) { var g = Of(player); g.Floor = floor; g.Been = Math.Max(g.Been, floor); }
    public void Forget(int player) { _s.Guests.RemoveAll(g => g.Player == player); _s.Visit = 0; foreach (var g in _s.Guests) if (g.Visitor) _s.Visit = Math.Max(_s.Visit, g.Own); }
    /// <summary>This player is a guest of the house: only what is earned here opens floors for good, the money brought along counts for the visit.</summary>
    public void Visitor(int player) => Of(player).Visitor = true;
}
