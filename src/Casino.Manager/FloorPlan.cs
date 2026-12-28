using System.Text.Json;

namespace Casino.Manager;

/// <summary>The kinds of game a plot can hold. The names match "kind" in world.json (lower case there).</summary>
public enum GameKind { Roulette, Blackjack, Ultimate, Baccarat, Craps, MoneyWheel, Poker, Keno, Bingo, Scoundrel, Pazaak, Slot }

/// <summary>One marked place on the floor. Variant picks the machine for slots (index in SlotCatalog.All) or the felt colour.</summary>
public sealed record PlotInfo(string Id, GameKind Kind, double X, double Z, double Yaw = 0, int Variant = 0);

/// <summary>A point on the floor, in metres.</summary>
public readonly record struct Spot(double X, double Z)
{
    public double DistanceTo(Spot o) => Math.Sqrt((X - o.X) * (X - o.X) + (Z - o.Z) * (Z - o.Z));
}

/// <summary>One room of the house, a rectangle in metres.</summary>
public sealed record AreaInfo(string Id, string Name, double X0, double Z0, double X1, double Z1)
{
    public double Size => (X1 - X0) * (Z1 - Z0);
}

/// <summary>What the simulation has to know about the building: the plots, and where door, bar and cage are.</summary>
public sealed record FloorPlan(IReadOnlyList<PlotInfo> Plots, Spot Entrance, Spot Bar, Spot Cage)
{
    /// <summary>The rooms ("zones" in world.json). Things are placed inside one of them.</summary>
    public IReadOnlyList<AreaInfo> Areas { get; init; } = [];

    /// <summary>The id of the room at this point, "" outside.</summary>
    public string AreaAt(double x, double z)
    {
        foreach (var a in Areas) if (x >= a.X0 && x <= a.X1 && z >= a.Z0 && z <= a.Z1) return a.Id;
        return "";
    }

    public AreaInfo? Area(string id) { foreach (var a in Areas) if (a.Id == id) return a; return null; }

    /// <summary>Reads the plots and points from the text of assets/world.json.</summary>
    public static FloorPlan FromWorldJson(string json)
    {
        var world = JsonSerializer.Deserialize<WorldFile>(json) ?? throw new ArgumentException("Not a floor plan.");
        var plots = new List<PlotInfo>();
        foreach (var p in world.plots)
            if (Enum.TryParse(p.kind, true, out GameKind kind)) // games that only guests know (the horse race) are no business of the owner
                plots.Add(new PlotInfo(p.id, kind, p.x, p.z, p.yaw, p.variant));
        return new FloorPlan(plots, At("exit"), At("bar"), At("cage"))
        {
            Areas = world.zones.ConvertAll(z => new AreaInfo(z.id, z.name, z.rect[0], z.rect[1], z.rect[2], z.rect[3])),
        };

        Spot At(string name) => new(world.points[name].x, world.points[name].z);
    }
}

// The parts of world.json we read, with the names used in the file.
internal sealed class WorldFile
{
    public List<WorldPlace> plots { get; set; } = [];
    public List<WorldZone> zones { get; set; } = [];
    public Dictionary<string, WorldPlace> points { get; set; } = [];
}

internal sealed class WorldZone
{
    public string id { get; set; } = "";
    public string name { get; set; } = "";
    public double[] rect { get; set; } = new double[4];
}

internal sealed class WorldPlace
{
    public string id { get; set; } = "";
    public string kind { get; set; } = "";
    public double x { get; set; }
    public double z { get; set; }
    public double yaw { get; set; }
    public int variant { get; set; }
}
