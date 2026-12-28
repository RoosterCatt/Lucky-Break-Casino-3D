namespace Casino.Mob;

/// <summary>What a player can tell another one without a word.</summary>
public enum Signal { ComeBetBig, CountTwo, CountFour, CountSix, Leave, Careful, GetOut }

/// <param name="Wheel">On the signal wheel.</param>
/// <param name="Read">What a friend who sees it reads.</param>
public sealed record SignalDef(Signal Id, string Wheel, string Read);

/// <param name="Id">For the figure of the player.</param>
/// <param name="Text">What it looks like: "scratches an ear".</param>
public sealed record Gesture(string Id, string Text, bool Clear);

/// <summary>A friend who may see a signal. The app knows where that one looks, and whether something stands between.</summary>
public readonly record struct Viewer(int Player, double Yaw, bool Blocked);

/// <summary>What became of a signal.</summary>
public sealed class SignalSent
{
    public Signal What { get; internal set; }
    public Gesture Gesture { get; internal set; } = Signals.Small[0];
    /// <summary>Friends who saw it and know the code.</summary>
    public List<int> Read { get; internal set; } = [];
    /// <summary>Friends who saw a gesture, but have an old code: they only see <see cref="Gesture"/>.</summary>
    public List<int> Puzzled { get; internal set; } = [];
    /// <summary>0..1: how well the house saw it, and who.</summary>
    public double House { get; internal set; }
    public string By { get; internal set; } = "";
}

public static class Signals
{
    public const double SmallReach = 8, ClearReach = 18, SmallCone = 80, ClearCone = 130;
    public static readonly IReadOnlyList<SignalDef> All =
    [
        new(Signal.ComeBetBig, "Come here, bet big", "Come here and bet big."),
        new(Signal.CountTwo, "Count is about +2", "The count is about +2."),
        new(Signal.CountFour, "Count is about +4", "The count is about +4."),
        new(Signal.CountSix, "Count is +6 or more", "The count is +6 or more."),
        new(Signal.Leave, "Leave, it is cold", "Leave the table. It is cold."),
        new(Signal.Careful, "Careful, watched", "Careful. Somebody is watching."),
        new(Signal.GetOut, "Get out", "Get out. Now. Walk, do not run."),
    ];
    public static readonly IReadOnlyList<Gesture> Small =
    [
        new("ear", "scratches an ear", false), new("chin", "puts a hand on the chin", false), new("watch", "looks at the watch", false), new("collar", "straightens the collar", false),
        new("nose", "rubs the nose", false), new("ring", "turns a ring", false), new("sleeve", "pulls at a sleeve", false), new("neck", "rubs the neck", false), new("chip", "taps a chip twice", false),
    ];
    public static readonly IReadOnlyList<Gesture> Clear =
    [
        new("arms_folded", "folds both arms", true), new("hair", "runs a hand through the hair", true), new("stretch", "stretches both arms", true), new("hips", "puts both hands on the hips", true),
        new("behind_head", "puts both hands behind the head", true), new("jacket", "takes hold of the jacket", true), new("yawn", "yawns with a hand up", true), new("forehead", "wipes the forehead", true), new("fan", "fans some air", true),
    ];
    public static SignalDef Of(Signal s) => All[(int)s];

    /// <summary>The gesture for a signal in this code. Code 0 is the first one, everybody knows it.</summary>
    public static Gesture GestureOf(int code, Signal s, bool clear)
    {
        var list = new List<Gesture>(clear ? Clear : Small);
        // The same mixing on every computer: the friend's page can show the code without asking the host.
        uint x = (uint)code * 2654435761u + 12345;
        if (code > 0) for (int i = list.Count - 1; i > 0; i--) { x = x * 1664525 + 1013904223; int k = (int)((x >> 8) % (uint)(i + 1)); (list[i], list[k]) = (list[k], list[i]); }
        return list[(int)s];
    }

    /// <summary>Does a friend at (x, z) who looks along <paramref name="yaw"/> see a gesture made at (fromX, fromZ)?</summary>
    public static bool Sees(double x, double z, double yaw, double fromX, double fromZ, bool clear, bool blocked)
    {
        if (blocked) return false;
        double dx = fromX - x, dz = fromZ - z, d = Math.Sqrt(dx * dx + dz * dz);
        if (d > (clear ? ClearReach : SmallReach)) return false;
        if (d < 0.6) return true;
        double off = Math.Atan2(dx, dz) * 180 / Math.PI - yaw;
        return Math.Abs(((off + 540) % 360 + 360) % 360 - 180) <= (clear ? ClearCone : SmallCone) / 2;
    }
}
