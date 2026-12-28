using Casino.Core;

namespace Casino.Mob;

/// <summary>What a guard comes over for. Fight is warned inside the quarrel itself.</summary>
public enum Offence { Report, Running, Table, Fight, Bumping, Meddling, WalkedOff }
/// <summary>How the player took it.</summary>
public enum Manner { Plain, Sorry, Cheeky }
/// <summary>What somebody does who was pushed off a machine. Angry are all of them.</summary>
public enum AfterKick { Grumbles, Scene, Reports }
/// <summary>One warning: its number, the points for the danger bar, and whether the player is shown out.</summary>
public readonly record struct Verdict(int Number, double Points, bool Out);

/// <summary>What the guards know of one player.</summary>
public sealed class Slate
{
    public int Player { get; internal set; }
    public int Warnings { get; internal set; }
    /// <summary>Minutes until all warnings are forgotten.</summary>
    public double Left { get; internal set; }
    /// <summary>Minutes the door stays closed.</summary>
    public double Barred { get; internal set; }
    /// <summary>The warning with which somebody is shown out, and how closely the guards look: both depend on the floor.</summary>
    public int Most { get; internal set; } = 4;
    public double Strict { get; internal set; } = 1;
    internal int Kicks { get; set; }
    internal double KickLeft { get; set; }
    internal List<double> Seen { get; set; } = [];
    internal double SeenLeft { get; set; }
    internal ulong[] Rng { get; set; } = [];
}

internal sealed class SecurityState
{
    public int Version { get; set; } = 1;
    public List<Slate> Slates { get; set; } = [];
    public ulong[] Rng { get; set; } = [];
}

/// <summary>
/// The guards and their warnings, for every player alone. It works without the mob ("Quiet house"), so it is an object of its own;
/// the app passes <see cref="Verdict.Points"/> on to <see cref="GuestGame.Warned"/>. Minutes only pass inside the house.
/// </summary>
public sealed class Security
{
    public const double Memory = 10, Outside = 2;
    private static readonly double[] Points = [3, 7, 13, 20];
    /// <summary>How much has to be seen before a guard comes: reports, seconds of running, tables, fights, people bumped into, people disturbed at work, talks left.</summary>
    private static readonly double[] Need = [1, 2.5, 1, 1, 3, 1, 1];
    private readonly SecurityState _s;

    private Security(SecurityState s) => _s = s;
    public static Security New(IRng seed) => new(new SecurityState { Rng = new MobRng(seed).State });
    /// <summary>Saves from before the guards had a book have no text here: use <see cref="New"/>.</summary>
    public static Security Load(string json) => new(SaveText.Read<SecurityState>(json));
    public string Save() => SaveText.Write(_s);

    /// <summary>Everybody has an own source of chance, so nobody changes the luck of another.</summary>
    public Slate Of(int player)
    {
        foreach (var x in _s.Slates) if (x.Player == player) return x;
        var state = (ulong[])_s.Rng.Clone(); state[2] += (ulong)player * 0x9E3779B97F4A7C15UL; var own = new MobRng(state); for (int i = 0; i < 8; i++) own.NextDouble();
        var s = new Slate { Player = player, Rng = state }; _s.Slates.Add(s); return s;
    }

    /// <summary>Somebody lost the chair to this player. The more often lately, the more likely a guard hears of it.</summary>
    public AfterKick Kicked(int player)
    {
        var s = Of(player); s.Kicks = s.KickLeft > 0 ? s.Kicks + 1 : 1; s.KickLeft = 5; double r = new MobRng(s.Rng).NextDouble(), report = Math.Min(0.8, 0.3 + 0.15 * s.Kicks);
        return r < report ? AfterKick.Reports : r < report + (1 - report) * 0.45 ? AfterKick.Scene : AfterKick.Grumbles;
    }

    /// <summary>A guard saw it, or was told. True: that is enough, he comes over.</summary>
    public bool Saw(int player, Offence what, double amount = 1)
    {
        var s = Of(player); if (s.Barred > 0) return false; while (s.Seen.Count < Need.Length) s.Seen.Add(0);
        s.SeenLeft = 2; int i = (int)what; if ((s.Seen[i] += amount * s.Strict) < Need[i]) return false; s.Seen[i] = 0; return true;
    }

    /// <summary>The player is on this floor now: call it after every ride, every load, and when somebody is back in the hall.</summary>
    public void OnFloor(int player, FloorDef floor) { var s = Of(player); s.Most = floor.Warnings; s.Strict = floor.Factor; }

    /// <summary>The points a warning would have now. Where there are fewer warnings, they start higher; the last one is the same everywhere.</summary>
    public double Worth(int player, Manner tone) => Points[Math.Min(Of(player).Warnings + 4 - Of(player).Most, 3)] * (tone == Manner.Sorry ? 2 / 3.0 : tone == Manner.Cheeky ? 4 / 3.0 : 1);

    /// <summary>The talk is over: the next warning counts, and everything noticed before it is settled with it.</summary>
    public Verdict Warn(int player, Manner tone = Manner.Plain)
    {
        var s = Of(player); double points = Worth(player, tone); int number = Math.Min(s.Warnings + 1, s.Most); s.Seen.Clear(); s.Kicks = 0;
        if (number < s.Most) { s.Warnings = number; s.Left = Memory; return new Verdict(number, points, false); }
        s.Warnings = 0; s.Left = 0; s.Barred = Outside; return new Verdict(number, points, true);
    }

    /// <summary>Time goes by for one player. The timer only runs inside, the closed door only outside.</summary>
    public void Tick(int player, double minutes, bool inside)
    {
        var s = Of(player); if (!inside) { s.Barred = Math.Max(0, s.Barred - minutes); return; }
        if (s.Warnings > 0 && (s.Left -= minutes) <= 0) { s.Warnings = 0; s.Left = 0; }
        if (s.KickLeft > 0 && (s.KickLeft -= minutes) <= 0) s.Kicks = 0;
        if (s.SeenLeft > 0 && (s.SeenLeft -= minutes) <= 0) s.Seen.Clear();
    }
}
