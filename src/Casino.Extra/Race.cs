using Casino.Core;

namespace Casino.Extra;

/// <summary>One bet on the race: a horse to win (<paramref name="Second"/> = -1), or two horses for the first two places in any order.</summary>
public readonly record struct RaceBet(int First, int Second = -1) { public bool IsPair => Second >= 0; }

/// <summary>A race that has been drawn: the horses in the order in which they come in, and a number from which every screen works out the same run.</summary>
public sealed record RaceResult(IReadOnlyList<int> Order, int Seed) { public int Winner => Order[0]; public int RunnerUp => Order[1]; }

/// <summary>
/// The horse race machine "The Lucky Furlong" (own design). Six horses with fixed chances. The winner is drawn by weight, then the second
/// from the rest by weight, and so on. Bets: one horse to win, or the first two in any order. The edge of all 21 bets is counted in RaceTests.
/// </summary>
public static class Race
{
    public const int Horses = 6, Pairs = 15, MostSeed = 250;
    /// <summary>Chances of winning in percent.</summary>
    public static readonly IReadOnlyList<int> Weights = new[] { 31, 22, 18, 13, 9, 7 };
    public static readonly IReadOnlyList<string> Names = new[] { "Midnight Mary", "Copper Jack", "Lady Moonlight", "Tin Whistle", "Old Thunder", "Slow Molasses" };
    private static readonly int[] WinPays = { 2, 3, 4, 6, 9, 12 };
    private static readonly int[] PairPays = { 4, 5, 8, 12, 16, 8, 12, 19, 25, 16, 24, 31, 35, 45, 68 };

    /// <summary>The pair with this number: 0 = horses 0 and 1, 1 = 0 and 2 ... 14 = 4 and 5.</summary>
    public static RaceBet PairOf(int number)
    {
        if (number < 0 || number >= Pairs) throw new ArgumentOutOfRangeException(nameof(number));
        for (int a = 0; ; a++) { int row = Horses - 1 - a; if (number < row) return new RaceBet(a, a + 1 + number); number -= row; }
    }
    public static int PairNumber(int a, int b) { if (a > b) (a, b) = (b, a); if (a < 0 || b >= Horses || a == b) throw new ArgumentOutOfRangeException(nameof(a)); return a * (2 * Horses - a - 1) / 2 + b - a - 1; }

    /// <summary>What a bet pays "to 1".</summary>
    public static int Pays(RaceBet b) => b.IsPair ? PairPays[PairNumber(b.First, b.Second)] : WinPays[b.First];
    public static bool Wins(RaceBet b, RaceResult r) => b.IsPair ? b.First == r.Winner && b.Second == r.RunnerUp || b.First == r.RunnerUp && b.Second == r.Winner : b.First == r.Winner;
    /// <summary>What comes back for a stake, the stake included; 0 when it is lost.</summary>
    public static decimal Returned(RaceBet b, RaceResult r, decimal stake) => Wins(b, r) ? stake * (Pays(b) + 1) : 0;

    /// <summary>The exact chance of a bet.</summary>
    public static double Chance(RaceBet b)
    {
        double p = Weights[b.First] / 100.0; if (!b.IsPair) return p; double q = Weights[b.Second] / 100.0; return p * q / (1 - p) + q * p / (1 - q);
    }
    /// <summary>The house's share of the stake.</summary>
    public static double Edge(RaceBet b) => 1 - Chance(b) * (Pays(b) + 1);

    public static RaceResult Draw(IRng rng)
    {
        var left = Enumerable.Range(0, Horses).ToList(); var order = new List<int>();
        while (left.Count > 0) { int at = rng.Next(0, left.Sum(h => Weights[h])); int i = 0; while (at >= Weights[left[i]]) at -= Weights[left[i++]]; order.Add(left[i]); left.RemoveAt(i); }
        return new RaceResult(order, rng.Next(0, MostSeed));
    }
}

/// <summary>
/// The run that belongs to a result, for the eye only: how far each horse is at a moment, 0 = start, 1 = finishing line. The lead changes on the
/// way, but the horses cross the line in the drawn order. The same result gives the same run on every screen.
/// </summary>
public sealed class RaceRun
{
    public const double Seconds = 19; // until the winner is at the line
    private const double Swing = .021, Start = .07; private readonly double[] _gap = new double[Race.Horses]; private readonly double[,] _size = new double[Race.Horses, 3], _phase = new double[Race.Horses, 3]; private uint _n;
    private double Any() { _n = _n * 1664525 + 1013904223; return ((_n >> 8) & 0xFFFF) / 65536.0; }

    public RaceRun(RaceResult r)
    {
        _n = (uint)r.Seed * 7919 + 17; foreach (int h in r.Order) _n = _n * 31 + (uint)h; for (int i = 0; i < 5; i++) Any();
        double gap = 0; for (int k = 0; k < Race.Horses; k++) { int h = r.Order[k]; if (k > 0) gap += k == 1 ? .0045 + .006 * Any() : .006 + .010 * Any(); _gap[h] = gap; for (int m = 0; m < 3; m++) { _size[h, m] = (.5 + .5 * Any()) / (1 + m * .55); _phase[h, m] = Any() * 2 * Math.PI; } }
    }

    /// <summary>Where a horse is so many seconds after the start. Goes on behind the line until everybody has slowed down.</summary>
    public double At(int horse, double seconds)
    {
        if (seconds <= 0) return 0; double u = Clock(seconds / Seconds); double wave = 0; if (u < 1) for (int m = 0; m < 3; m++) wave += _size[horse, m] * Math.Sin((m + 1) * 2 * Math.PI * u + _phase[horse, m]);
        double open = u >= 1 ? 0 : Math.Min(1, u / .22) * Math.Min(1, (1 - u) / .20); double behind = u >= 1 ? 1 : u * u * u; return Math.Max(0, u - _gap[horse] * behind + Swing * open * wave);
    }
    /// <summary>Slow out of the gate, even speed, and behind the line a soft end: 1 = the winner is at the line.</summary>
    private static double Clock(double t) { const double v = 1 / (1 - Start / 2); if (t < Start) return v * t * t / (2 * Start); if (t <= 1.05) return v * (t - Start / 2); double over = Math.Min(t - 1.05, .12); return v * (1.05 - Start / 2) + v * (over - over * over / .24); }
    public static double End => Seconds * 1.17;
    public int Leader(double seconds) { int best = 0; double far = -1; for (int h = 0; h < Race.Horses; h++) { double x = At(h, seconds); if (x > far) { far = x; best = h; } } return best; }
}
