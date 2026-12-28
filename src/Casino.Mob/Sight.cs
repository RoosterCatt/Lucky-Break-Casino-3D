namespace Casino.Mob;

/// <summary>Who or what can see something for the house. Machine: a slot machine that rings when it pays big.</summary>
public enum EyeKind { Dealer, PitBoss, Guard, Scout, Camera, Waiter, Doorman, Player, Machine }

/// <summary>
/// A pair of eyes. The app keeps the position and direction up to date. Yaw as in world.json: degrees, counter-clockwise
/// from above, 0 looks to +Z, 90 to +X.
/// </summary>
public sealed class Observer
{
    public int Id { get; internal set; }
    public EyeKind Kind { get; internal set; }
    public string Name { get; internal set; } = "";
    /// <summary>0 (asleep on his feet) to 1 (remembers your shoes from 1998).</summary>
    public double Skill { get; internal set; } = 0.5;
    /// <summary>0 to 1: how much of the mind is on the job now. Falls when chatting, rises when an order says "watch".</summary>
    public double Attention { get; internal set; } = 0.7;
    public double X { get; internal set; }
    public double Z { get; internal set; }
    public double Yaw { get; internal set; }
    /// <summary>Full opening of the view in degrees.</summary>
    public double Cone { get; internal set; } = 130;
    public double Range { get; internal set; } = 14;
    /// <summary>A camera without power, a guard at lunch.</summary>
    public bool Off { get; internal set; }
    /// <summary>The table this one stands at; the dealer there always sees the bets on it.</summary>
    public string? PlotId { get; internal set; }
    /// <summary>Works for the house, and also for you: sees, and forgets.</summary>
    public int BribedBy { get; internal set; }
    /// <summary>The goal the house gave this one. The app finds the way.</summary>
    public Goal Goal { get; internal set; } = new();

    public static Observer Make(EyeKind kind, string name, double skill, double x, double z, double yaw) => new()
    {
        Kind = kind, Name = name, Skill = skill, X = x, Z = z, Yaw = yaw,
        Cone = kind switch { EyeKind.Camera => 70, EyeKind.Dealer => 160, _ => 130 },
        Range = kind switch { EyeKind.Camera => 18, EyeKind.Dealer => 6, EyeKind.Waiter => 7, _ => 14 },
        Attention = kind switch { EyeKind.Camera => 0.6, EyeKind.Waiter => 0.35, _ => 0.7 },
    };
}

/// <summary>What eyes can make out. No walls here: the app sets <c>hidden</c> when something stands between.</summary>
public static class Sight
{
    /// <summary>0 (nothing) to 1 (every button). <paramref name="light"/> 0..1, <paramref name="crowd"/> 0 (alone) to 1 (in the thick of it).</summary>
    public static double Clarity(Observer o, double x, double z, double light, double crowd)
    {
        if (o.Off) return 0;
        double dx = x - o.X, dz = z - o.Z, d = Math.Sqrt(dx * dx + dz * dz);
        if (d >= o.Range) return 0;
        double cone = 1;
        if (d > 0.6)
        {
            double off = Math.Atan2(dx, dz) * 180 / Math.PI - o.Yaw;
            off = Math.Abs(((off + 540) % 360 + 360) % 360 - 180);
            double half = o.Cone / 2;
            cone = off <= half * 0.7 ? 1 : off >= half ? 0 : (half - off) / (half * 0.3);
        }
        // Cameras do not blink, but they see badly in the dark; people make up for it a little.
        double dark = o.Kind == EyeKind.Camera ? 0.1 + 0.9 * light : 0.3 + 0.7 * light;
        double near = 1 - d / o.Range;
        return Tools.Clamp01(cone * dark * (0.25 + 0.75 * near) * (1 - 0.6 * crowd) * (0.35 + 0.65 * o.Attention));
    }

    /// <summary>All eyes together: the chance-like sum of what each one sees.</summary>
    public static double Together(IEnumerable<Observer> eyes, double x, double z, double light, double crowd, out Observer? best)
    {
        double miss = 1, top = 0;
        best = null;
        foreach (var o in eyes)
        {
            if (o.BribedBy != 0) continue;
            double c = Clarity(o, x, z, light, crowd);
            miss *= 1 - c;
            if (c > top) { top = c; best = o; }
        }
        return 1 - miss;
    }

    /// <summary>Spots on a grid where no eye sees anything: for a map the player draws by casing the place.</summary>
    public static List<(double X, double Z)> BlindSpots(IReadOnlyList<Observer> eyes, double minX, double minZ, double maxX, double maxZ, double step)
    {
        var free = new List<(double, double)>();
        for (double x = minX; x <= maxX; x += step)
            for (double z = minZ; z <= maxZ; z += step)
                if (Together(eyes, x, z, 1, 0, out _) < 0.08) free.Add((x, z));
        return free;
    }
}
