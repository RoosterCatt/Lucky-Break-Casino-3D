namespace Casino.Mob;

public enum TeamStyle { Careful, Greedy, Clumsy }

/// <summary>What the one with the money does next.</summary>
public enum BigMove { Wait, Come, Play, Cover, Leave, GoHome }

/// <summary>
/// How a team of the computer plays: spotters who bet little and count, one who is called to a good table and bets big. Only decisions; who walks
/// where, and the cards, are the caller's business. The house looks at them with the same <see cref="HouseEye"/> and <see cref="TeamBook"/> as at players.
/// </summary>
public sealed class ComputerTeam(TeamStyle style, decimal least, decimal most, Casino.Core.IRng rng)
{
    public TeamStyle Style { get; } = style;
    private double _cover;
    /// <summary>Gestures: the careful ones are small and need a friend who stands near.</summary>
    public bool Clear => Style != TeamStyle.Careful;
    /// <summary>They walk in together, and they go when one of them has to.</summary>
    public bool Together => Style == TeamStyle.Clumsy;
    public double CallAt => Style switch { TeamStyle.Careful => 1.5, TeamStyle.Greedy => 1.5, _ => 1 };
    private double LeaveAt => Style == TeamStyle.Clumsy ? 0 : 1;
    /// <summary>Minutes between a call and the big bet: a call that is answered at once looks like one.</summary>
    public double Delay => Style switch { TeamStyle.Careful => rng.Range(1.5, 3), TeamStyle.Greedy => 0.75, _ => 0 };
    /// <summary>Minutes until the code is changed in the car park, 0 for never.</summary>
    public double CodeLasts => Style switch { TeamStyle.Careful => 60, TeamStyle.Greedy => 120, _ => 0 };
    /// <summary>Chance per minute that somebody says it aloud.</summary>
    public double Slip => Style switch { TeamStyle.Careful => 0, TeamStyle.Greedy => 0.004, _ => 0.03 };

    public decimal SpotterBet => least;

    /// <summary>What a spotter shows now, null for nothing.</summary>
    public Signal? Spot(double count, bool bigHere) => !bigHere && count >= CallAt ? Signal.ComeBetBig : bigHere && count < LeaveAt ? Signal.Leave : null;

    /// <summary>One bet for a good shoe: the careful one bets the same each time, the others follow the count, which the house can see.</summary>
    public decimal BigBet(double count)
    {
        decimal b = Style switch
        {
            TeamStyle.Careful => most * 0.8m,
            TeamStyle.Greedy => most * (count >= 3 ? 1 : count >= 2 ? 0.7m : count >= 1 ? 0.4m : 0.2m),
            _ => count >= 1 ? most : most * 0.25m,
        };
        return Math.Max(least, Math.Round(b / least) * least);
    }

    /// <summary>The next step of the big one. <paramref name="tie"/>: the strongest tie as the player feels it, 0..100.</summary>
    public BigMove Next(Stage stage, double danger, double tie, bool seated, bool called, double dt)
    {
        _cover += dt;
        var limit = Style switch { TeamStyle.Careful => 58, TeamStyle.Greedy => 64, _ => 999 };
        if (danger >= limit || tie >= limit + 20) return BigMove.GoHome;
        if (Style == TeamStyle.Careful && (danger >= 15 && _cover >= 5 || _cover >= 12)) { _cover = 0; return BigMove.Cover; }
        if (seated) return BigMove.Play;
        return called && (Style != TeamStyle.Careful || danger < 42) ? BigMove.Come : BigMove.Wait;
    }
}
