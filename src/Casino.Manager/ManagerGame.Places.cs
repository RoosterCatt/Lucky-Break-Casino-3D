namespace Casino.Manager;

// Things that stand where the owner puts them: ordering, crates, placing, painting, and what a room feels like.
public sealed partial class ManagerGame
{
    /// <summary>Asked before a thing is put down. Null: only walls, rooms and other things count.</summary>
    public IWays? Ways { get; set; }
    /// <summary>Open minutes until a crate is at the back door. Before the doors open it comes at once.</summary>
    public double DeliveryMinutes { get; set; } = 20;
    /// <summary>A crate is at the back door: the id of what is in it.</summary>
    public event Action<string>? Delivered;
    /// <summary>A thing was put down, moved, picked up or sold (its id), or a room was painted (its area id).</summary>
    public event Action<string>? PlaceChanged;

    public IReadOnlyList<PlacedGood> OwnGoods => _s.Goods;
    public IReadOnlyList<RoomLook> Looks => _s.Looks;
    public PlacedGood? FindGood(string key) => key.Length > 1 && key[0] == 'g' && int.TryParse(key[1..], out int id) ? _s.Goods.Find(g => g.Id == id) : null;
    public RoomLook? LookOf(string area) => _s.Looks.Find(l => l.Area == area);

    public bool HasArrived(PlotState p) => p.ReadyAt <= Now;
    public bool HasArrived(PlacedGood g) => g.ReadyAt <= Now;

    private double Arrival() => _s.Phase == GamePhase.Open ? Now + DeliveryMinutes : 0;

    private void UpdateDeliveries()
    {
        double from = Now - 1;
        foreach (var p in _s.Plots) if (p.Stored && p.ReadyAt > from && p.ReadyAt <= Now) Here(p.Id, NameOf(p));
        foreach (var g in _s.Goods) if (g.Stored && g.ReadyAt > from && g.ReadyAt <= Now) Here(g.Key, Goods.Find(g.Good)?.Name ?? g.Good);

        void Here(string id, string name) { Tell(NewsKind.Info, $"A crate is at the back door: {name}."); Delivered?.Invoke(id); }
    }

    /// <summary>Everything that is on its way is here now (for the tutorial).</summary>
    public void DeliverNow()
    {
        foreach (var p in _s.Plots) if (p.Stored && !HasArrived(p)) { p.ReadyAt = Now; Delivered?.Invoke(p.Id); }
        foreach (var g in _s.Goods) if (g.Stored && !HasArrived(g)) { g.ReadyAt = Now; Delivered?.Invoke(g.Key); }
    }

    // ---- Buying ----

    /// <summary>May the house buy this kind of game now? The message is the reason if not.</summary>
    public CommandResult CanBuyGame(GameKind kind)
    {
        var info = Catalog.Game(kind);
        if (Locked(Levels.Of(kind), info.UnlockStars) is { Length: > 0 } why) return No(why);
        return _s.Finance.Cash < info.Price ? TooPoor(info.Price) : Yes("");
    }

    public CommandResult CanOrderGood(string good)
    {
        if (Goods.Find(good) is not { } info) return No("The shop does not have this.");
        if (info.IsSurface) return No("This is painted, not placed.");
        if (Locked(info.Level, info.NeedsStars) is { Length: > 0 } why) return No(why);
        return _s.Finance.Cash < info.Price ? TooPoor(info.Price) : Yes("");
    }

    public CommandResult CanBuyUpgrade(UpgradeKind kind)
    {
        int level = UpgradeLevel(kind);
        if (level >= Catalog.MaxUpgradeLevel) return No("This is the best there is.");
        if (Locked(Levels.Of(kind, level + 1), 0) is { Length: > 0 } why) return No(why);
        decimal price = NextUpgradePrice(kind);
        return _s.Finance.Cash < price ? TooPoor(price) : Yes("");
    }

    public CommandResult CanUpgradeGame(PlotState p)
    {
        if (!p.Owned) return NoGame;
        if (p.Level >= Catalog.MaxLevel) return No("This is the best there is.");
        if (Locked(Levels.OfGameStep(p.Level + 1), 0) is { Length: > 0 } why) return No(why);
        decimal price = UpgradePrice(p);
        return _s.Finance.Cash < price ? TooPoor(price) : Yes("");
    }

    /// <summary>Buys a game to be placed by hand. It comes in a crate; the result carries its id. Variant is the machine for a slot, the felt for a table.</summary>
    public CommandResult OrderGame(GameKind kind, int variant = 0, string? who = null) => Act(who, () =>
    {
        if (CanBuyGame(kind) is { Ok: false } no) return no;
        var info = Catalog.Game(kind);
        if (variant < 0 || kind == GameKind.Slot && variant >= RoundEngine.SlotKinds) return No("There is no such machine.");
        _s.Finance.Book(EntryKind.GameBought, -info.Price);
        string prefix = kind.ToString().ToLowerInvariant() + "-";
        int number = 1;
        foreach (var x in _s.Plots) if (x.Kind == kind && x.Id.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(x.Id[prefix.Length..], out int n)) number = Math.Max(number, n + 1);
        var p = new PlotState { Id = prefix + number, Kind = kind, Variant = variant, Seats = new int[info.Seats], Free = true, Stored = true, ReadyAt = Arrival() };
        MakeNew(p);
        _s.Plots.Add(p);
        _plotById[p.Id] = p;
        UpdateGoals();
        RefreshNumbers();
        return Yes((HasArrived(p) ? $"{NameOf(p)} is at the back door." : $"{NameOf(p)} is on its way.") + TonightNote()) with { Id = p.Id };
    });

    public CommandResult OrderGood(string good, string? who = null) => Act(who, () =>
    {
        if (CanOrderGood(good) is { Ok: false } no) return no;
        var info = Goods.Find(good)!;
        _s.Finance.Book(EntryKind.Goods, -info.Price);
        var g = new PlacedGood { Id = _s.NextId++, Good = good, ReadyAt = Arrival() };
        _s.Goods.Add(g);
        RefreshNumbers();
        return Yes((HasArrived(g) ? $"{info.Name} is at the back door." : $"{info.Name} is on its way.") + TonightNote()) with { Id = g.Key };
    });

    // ---- From above: buy and put down in one go, without a crate ----

    /// <summary>Green or red for a game that is not bought yet.</summary>
    public CommandResult CanBuildGame(GameKind kind, double x, double z, double yaw) =>
        CanBuyGame(kind) is { Ok: false } no ? no : Fits(new Footprint("", x, z, yaw, Goods.SizeOf(kind).Width, Goods.SizeOf(kind).Depth), true, false);

    /// <summary>Green or red for a good that is not bought yet.</summary>
    public CommandResult CanBuildGood(string good, double x, double z, double yaw)
    {
        if (CanOrderGood(good) is { Ok: false } no) return no;
        var info = Goods.Find(good)!;
        return Fits(new Footprint("", x, z, yaw, info.Width, info.Depth), false, info.OnWall);
    }

    /// <summary>Build mode: buys a game and puts it down at once. Nothing is paid when it does not fit.</summary>
    public CommandResult BuildGame(GameKind kind, int variant, double x, double z, double yaw, string? who = null) => Act(who, () =>
        CanBuildGame(kind, x, z, yaw) is { Ok: false } no ? no : PutDown(OrderGame(kind, variant), x, z, yaw));

    public CommandResult BuildGood(string good, double x, double z, double yaw, string? who = null) => Act(who, () =>
        CanBuildGood(good, x, z, yaw) is { Ok: false } no ? no : PutDown(OrderGood(good), x, z, yaw));

    private CommandResult PutDown(CommandResult bought, double x, double z, double yaw)
    {
        if (!bought.Ok) return bought;
        string id = bought.Id!;
        if (Plot(id) is { } p) p.ReadyAt = 0; else FindGood(id)!.ReadyAt = 0;
        var placed = Place(id, x, z, yaw);
        return placed with { Id = id, Message = placed.Message + TonightNote() };
    }

    private static void MakeNew(PlotState p)
    {
        var info = Catalog.Game(p.Kind);
        (p.Owned, p.Broken, p.Level, p.Condition, p.RepairMinutes, p.Rule) = (true, false, 1, 100, 0, HouseRule.Normal);
        (p.MinBet, p.MaxBet, p.PrivateLimit, p.Dark) = (info.MinBet, info.MaxBet, false, false);
        (p.StoppedBecause, p.StopMinutes) = (null, 0);
        (p.Total, p.Today, p.Week) = (new GameStats(), new GameStats(), []);
    }

    // ---- Placing ----

    /// <summary>The place a thing takes when it stands there.</summary>
    public Footprint? FootprintOf(string id, double x, double z, double yaw)
    {
        if (Plot(id) is { } p) { var (w, d) = Goods.SizeOf(p.Kind); return new Footprint(id, x, z, yaw, w, d); }
        return FindGood(id) is { } g && Goods.Find(g.Good) is { } info ? new Footprint(id, x, z, yaw, info.Width, info.Depth) : null;
    }

    /// <summary>All things that stand on the floor. Things on walls are left out unless asked for.</summary>
    public List<Footprint> Footprints(bool onWalls = false, string except = "")
    {
        var all = new List<Footprint>();
        if (!onWalls) foreach (var p in _s.Plots) if (p is { Owned: true, Stored: false } && p.Id != except) all.Add(FootprintOf(p.Id, p.X, p.Z, p.Yaw)!.Value);
        foreach (var g in _s.Goods) if (!g.Stored && g.Key != except && Goods.Find(g.Good) is { } info && info.OnWall == onWalls) all.Add(new Footprint(g.Key, g.X, g.Z, g.Yaw, info.Width, info.Depth));
        return all;
    }

    /// <summary>Green or red: may the thing stand there? The message is the reason in about three words.</summary>
    public CommandResult CanPlace(string id, double x, double z, double yaw)
    {
        var plot = Plot(id);
        var good = FindGood(id);
        if (plot is not { Owned: true } && good is null) return No("You do not own this.");
        if (plot is { Stored: true } && !HasArrived(plot) || good is { Stored: true } && !HasArrived(good)) return No("Still on its way.");
        return Fits(FootprintOf(id, x, z, yaw)!.Value, plot is not null, good is not null && Goods.Find(good.Good)!.OnWall);
    }

    private CommandResult Fits(Footprint thing, bool game, bool onWall)
    {
        string area = _plan.AreaAt(thing.X, thing.Z);
        if (area.Length == 0) return No("Outside the walls.");
        if (game && area == "cage") return No("Not in the cashier.");
        if (_s.Second && Level < Levels.OfRoom(area)) return No($"Opens at level {Levels.OfRoom(area)}.");
        if (!onWall) foreach (var (cx, cz) in thing.Corners()) if (_plan.AreaAt(cx, cz).Length == 0) return No("Into the wall.");
        var others = Footprints(onWall, thing.Id);
        foreach (var o in others) if (o.Overlaps(thing)) return No($"Too close to {NameOfThing(o.Id)}.");
        return Ways?.Why(thing, others) is { Length: > 0 } why ? No(why) : Yes("Fits.");
    }

    private string NameOfThing(string id) => Plot(id) is { } p ? NameOf(p) : FindGood(id) is { } g ? (Goods.Find(g.Good)?.Name ?? "it").ToLowerInvariant() : id;

    /// <summary>Puts a thing down: out of its crate, or from another place. Guests at a game that moves stand up first.</summary>
    public CommandResult Place(string id, double x, double z, double yaw, string? who = null) => Act(who, () =>
    {
        yaw = (yaw % 360 + 360) % 360;
        if (CanPlace(id, x, z, yaw) is { Ok: false } no) return no;
        string area = _plan.AreaAt(x, z);
        if (Plot(id) is { } p)
        {
            if (!p.Stored) ClearTable(p);
            (p.X, p.Z, p.Yaw, p.Area, p.Stored) = (x, z, yaw, area, false);
            if (p.MaxBet > HighestLimit(p) && p.MaxBet > Catalog.Game(p.Kind).MaxBet) p.MaxBet = Math.Max(p.MinBet, HighestLimit(p));
            AssignDealers();
        }
        else if (FindGood(id) is { } g) (g.X, g.Z, g.Yaw, g.Area, g.Stored) = (x, z, yaw, area, false);
        CountRooms();
        RefreshNumbers();
        PlaceChanged?.Invoke(id);
        return Yes(Plot(id) is { } q && Catalog.Game(q.Kind).NeedsDealer && _s.Staff.Count(m => m.Role == StaffRole.Dealer) < Tables() ? "Placed. It needs a dealer." : "Placed.");
    });

    private int Tables() { int n = 0; foreach (var p in _s.Plots) if (p is { Owned: true, Stored: false } && Catalog.Game(p.Kind).NeedsDealer) n++; return n; }

    /// <summary>Back into its crate. It costs nothing, and it can be placed again at once.</summary>
    public CommandResult PickUp(string id, string? who = null) => Act(who, () =>
    {
        if (Plot(id) is { } p)
        {
            if (!p.Owned) return NoGame;
            if (p.Stored) return No("It is in its crate already.");
            if (p.RepairMinutes > 0) return No("Somebody is working on it.");
            ClearTable(p);
            p.Stored = true;
            p.Area = "";
            p.ReadyAt = 0;
            AssignDealers();
        }
        else if (FindGood(id) is { } g)
        {
            if (g.Stored) return No("It is in its crate already.");
            (g.Stored, g.Area, g.ReadyAt) = (true, "", 0);
        }
        else return No("You do not own this.");
        CountRooms();
        RefreshNumbers();
        PlaceChanged?.Invoke(id);
        return Yes("Packed up.");
    });

    /// <summary>What a thing would bring now: half its price for goods, SellPrice for games.</summary>
    public decimal PriceIfSold(string id) => Plot(id) is { } p ? SellPrice(p) : FindGood(id) is { } g && Goods.Find(g.Good) is { } info ? Math.Floor(info.Price / 2) : 0;

    /// <summary>Sells a game or a good, on the floor or in its crate.</summary>
    public CommandResult Sell(string id, string? who = null)
    {
        if (Plot(id) is not null) return SellGame(id, who);
        return Act(who, () =>
        {
            if (FindGood(id) is not { } g) return No("You do not own this.");
            decimal price = PriceIfSold(id);
            _s.Finance.Book(EntryKind.GoodsSold, price);
            _s.Goods.Remove(g);
            CountRooms();
            RefreshNumbers();
            PlaceChanged?.Invoke(id);
            return Yes($"Sold for {Money(price)}.");
        });
    }

    /// <summary>After a sale: a game placed by hand is gone, a fixed plot of the building is for sale again at its own spot.</summary>
    private void EmptyPlace(PlotState p)
    {
        if (p.Free) { _s.Plots.Remove(p); _plotById.Remove(p.Id); }
        else foreach (var i in _plan.Plots) if (i.Id == p.Id) (p.X, p.Z, p.Yaw, p.Area) = (i.X, i.Z, i.Yaw, _plan.AreaAt(i.X, i.Z));
        p.Stored = false;
        CountRooms();
    }

    // ---- Walls, floors, ceilings, light ----

    public decimal PaintPrice(string area, string good, Wall wall = Wall.All)
    {
        if (_plan.Area(area) is not { } a || Goods.Find(good) is not { } info) return 0;
        decimal price = info.Price * (decimal)Math.Max(0.3, a.Size / 100);
        if (info.Kind == GoodKind.Wallpaper && wall != Wall.All) price *= 0.3m;
        return Math.Round(price / 10) * 10;
    }

    public CommandResult CanPaint(string area, string good, Wall wall = Wall.All)
    {
        if (_plan.Area(area) is null) return No("There is no such room.");
        if (Goods.Find(good) is not { IsSurface: true } info) return No("This is placed, not painted.");
        if (Locked(Math.Max(info.Level, Levels.OfRoom(area)), info.NeedsStars) is { Length: > 0 } why) return No(why);
        if (LookOf(area) is { } l && (info.Kind switch
            {
                GoodKind.Floor => l.Floor == good, GoodKind.Ceiling => l.Ceiling == good, GoodKind.Neon => l.Neon == good,
                _ => wall switch { Wall.North => l.North == good, Wall.East => l.East == good, Wall.South => l.South == good, Wall.West => l.West == good,
                    _ => l.North == good && l.East == good && l.South == good && l.West == good },
            })) return No("It is there already.");
        decimal price = PaintPrice(area, good, wall);
        return _s.Finance.Cash < price ? TooPoor(price) : Yes("");
    }

    /// <summary>Puts a wallpaper, floor, ceiling or neon colour into a room, at once. Wallpapers go on all walls or on one.</summary>
    public CommandResult Paint(string area, string good, Wall wall = Wall.All, string? who = null) => Act(who, () =>
    {
        if (CanPaint(area, good, wall) is { Ok: false } no) return no;
        var info = Goods.Find(good)!;
        _s.Finance.Book(EntryKind.Goods, -PaintPrice(area, good, wall));
        var l = LookOf(area);
        if (l is null) _s.Looks.Add(l = new RoomLook { Area = area });
        switch (info.Kind)
        {
            case GoodKind.Floor: l.Floor = good; break;
            case GoodKind.Ceiling: l.Ceiling = good; break;
            case GoodKind.Neon: l.Neon = good; break;
            default:
                if (wall is Wall.All or Wall.North) l.North = good;
                if (wall is Wall.All or Wall.East) l.East = good;
                if (wall is Wall.All or Wall.South) l.South = good;
                if (wall is Wall.All or Wall.West) l.West = good;
                break;
        }
        int before = RoomOf(area).Style;
        CountRooms();
        RefreshNumbers();
        PlaceChanged?.Invoke(area);
        int now = RoomOf(area).Style;
        return Yes($"{info.Name} in {_plan.Area(area)!.Name}. Style {before} to {now}." + TonightNote());
    });

    // ---- What a room feels like ----

    private readonly Dictionary<string, RoomInfo> _rooms = [];
    private static readonly RoomInfo Nowhere = new();
    private double _tips;

    /// <summary>All rooms with their style value. The numbers are fresh after every command.</summary>
    public IEnumerable<RoomInfo> Rooms => _rooms.Values;
    public RoomInfo RoomOf(string area) => area.Length > 0 && _rooms.TryGetValue(area, out var r) ? r : Nowhere;

    private string AreaOf(Guest g) => g.Target switch
    {
        TargetKind.Plot => g.TargetPlotId is not null && Plot(g.TargetPlotId) is { } p ? p.Area : "",
        TargetKind.Bar => "bar",
        TargetKind.Cage => "cage",
        _ => "foyer",
    };

    private double LessDirt { get; set; } = 1;

    private static double Enough(double n, double half) => 1 - Math.Pow(0.5, n / half); // the first helps most

    private void CountRooms()
    {
        double bins = 0, luck = 0;
        Span<double> tastes = stackalloc double[6];
        foreach (var a in _plan.Areas)
        {
            if (!_rooms.TryGetValue(a.Id, out var r)) _rooms[a.Id] = r = new RoomInfo { Area = a.Id, Name = a.Name, Level = Levels.OfRoom(a.Id) };
            tastes.Clear();
            double comfort = 0, benches = 0, screens = 0, signs = 0;
            bool walls = false;
            if (LookOf(a.Id) is { } l)
            {
                // What covers a whole room counts five times as much as one thing in it.
                foreach (string w in new[] { l.North, l.East, l.South, l.West }) { Count(w, 1.25, tastes, ref comfort); walls |= w.Length > 0; }
                foreach (string s in new[] { l.Floor, l.Ceiling, l.Neon }) Count(s, 5, tastes, ref comfort);
            }
            foreach (var g in _s.Goods)
            {
                if (g.Stored || g.Area != a.Id || Goods.Find(g.Good) is not { } info) continue;
                Count(g.Good, 1, tastes, ref comfort);
                double power = 1 + info.Comfort / 5.0;
                switch (info.Kind)
                {
                    case GoodKind.Bin: bins += power; break;
                    case GoodKind.Statue: luck += power; break;
                    case GoodKind.Bench: benches += power; break;
                    case GoodKind.Screen: screens += power; break;
                    case GoodKind.Sign: signs += power; break;
                }
                if (info.Id == "aquarium") screens += power;
            }
            double known = 0, best = 0;
            int main = 0;
            for (int i = 1; i < tastes.Length; i++) { known += tastes[i]; if (tastes[i] > best) (best, main) = (tastes[i], i); }
            r.Match = known > 0 ? best / known : 1;
            r.Taste = (Taste)main;
            r.Comfort = (int)Math.Round(comfort);
            double full = 1 - Math.Exp(-comfort / (18 + a.Size / 14));
            r.Style = (int)Math.Round(Math.Clamp(30 + 70 * full * (0.35 + 0.65 * r.Match) - (known > 8 && r.Match < 0.45 ? 8 : 0), 0, 100));
            double nice = (r.Style - 30) / 70.0;
            r.Mood = 0.03 * nice;
            r.Pull = 1 + 0.2 * nice + 0.15 * Enough(signs, 2);
            r.Rest = 0.03 * Enough(benches, 3);
            r.Waiting = 1 - 0.5 * Enough(screens, 2);
            r.Hint = known > 8 && r.Match < 0.6 ? "The styles fight. Choose one and stay with it."
                : !walls ? "Bare walls. Start with a wallpaper."
                : LookOf(a.Id)!.Floor.Length == 0 ? "A matching floor would help."
                : r.Style < 60 ? "Plants, pictures and seats make it cosy." : r.Style < 85 ? "People like it here." : "A room to remember.";
        }
        LessDirt = 1 - 0.35 * Enough(bins, 5);
        _tips = Enough(luck, 4);

        static void Count(string good, double times, Span<double> tastes, ref double comfort)
        {
            if (good.Length == 0 || Goods.Find(good) is not { } info) return;
            comfort += info.Comfort * times;
            tastes[(int)info.Taste] += Math.Max(1, info.Comfort) * times;
        }
    }

    /// <summary>What the style of the rooms with games adds to the house, 0 to 0.22.</summary>
    private double RoomQuality()
    {
        double sum = 0;
        int n = 0;
        foreach (var p in _s.Plots) if (p.IsRunning) { sum += (RoomOf(p.Area).Style - 30) / 70.0; n++; }
        return n > 0 ? 0.22 * sum / n : 0;
    }
}
