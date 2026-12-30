using Casino.Core;
using Xunit.Abstractions;

namespace Casino.Extra.Tests;

public class SicBoTests(ITestOutputHelper log)
{
    private static readonly SicThrow[] Throws = (from a in Enumerable.Range(1, 6) from b in Enumerable.Range(1, 6) from c in Enumerable.Range(1, 6) select new SicThrow(a, b, c)).ToArray();

    /// <summary>All 216 throws, paid by the rules; the expected sums (per 216 units bet) are written down from the published table, not computed.</summary>
    [Fact] public void Every_bet_over_all_216_throws()
    {
        Assert.Equal(216, Throws.Distinct().Count()); Assert.Equal(50, SicBet.All.Distinct().Count()); var published = new Dictionary<string, double> { ["Small"] = 2.78, ["Big"] = 2.78, ["AnyTriple"] = 13.89, ["Triple"] = 16.20, ["Double"] = 18.52, ["Pair"] = 16.67, ["Single"] = 7.87,
            ["4"] = 15.28, ["5"] = 13.89, ["6"] = 16.67, ["7"] = 9.72, ["8"] = 12.50, ["9"] = 18.98, ["10"] = 12.50, ["11"] = 12.50, ["12"] = 18.98, ["13"] = 12.50, ["14"] = 9.72, ["15"] = 16.67, ["16"] = 13.89, ["17"] = 15.28 };
        double sum = 0, spread = 0; foreach (var bet in SicBet.All)
        {
            decimal back = Throws.Sum(t => bet.Returned(1, t)); double edge = 1 - (double)back / 216, sq = Throws.Sum(t => Math.Pow((double)bet.Returned(1, t), 2)) / 216, sd = Math.Sqrt(sq - (1 - edge) * (1 - edge)); sum += edge; spread += sd * sd;
            string name = bet.Kind == SicKind.Total ? bet.A.ToString() : bet.Kind.ToString(); log.WriteLine($"{bet.Kind,-9} {bet.A} {bet.B}  back {back} of 216, edge {edge:P3}, spread {sd:0.00}"); Assert.True(edge > 0, name + " favours the player"); Assert.Equal(published[name], edge * 100, 2);
        }
        log.WriteLine($"mean of the 50 bets: edge {sum / 50:P2}, spread {Math.Sqrt(spread / 50):0.00}");
    }
    [Fact] public void Ends_of_single_bets()
    {
        void Is(SicBet b, int x, int y, int z, decimal back) => Assert.Equal(back, b.Returned(10, new SicThrow(x, y, z))); Is(new(SicKind.Small), 1, 1, 1, 0); Is(new(SicKind.Small), 1, 1, 2, 20); Is(new(SicKind.Small), 4, 4, 2, 20); Is(new(SicKind.Big), 4, 4, 3, 20); Is(new(SicKind.Big), 6, 6, 6, 0); Is(new(SicKind.Big), 4, 4, 2, 0);
        Is(new(SicKind.Single, 3), 3, 1, 3, 30); Is(new(SicKind.Single, 3), 3, 3, 3, 40); Is(new(SicKind.Single, 3), 1, 3, 2, 20); Is(new(SicKind.Double, 3), 3, 3, 3, 110); Is(new(SicKind.Triple, 3), 3, 3, 3, 1810); Is(new(SicKind.Triple, 3), 3, 3, 2, 0); Is(new(SicKind.Pair, 2, 5), 5, 5, 2, 60); Is(new(SicKind.Pair, 2, 5), 5, 5, 5, 0); Is(new(SicKind.AnyTriple), 2, 2, 2, 310); Is(new(SicKind.Total, 17), 6, 5, 6, 610);
    }
    [Fact] public void Dice_are_fair() { var r = new SeededRng(3); var n = new int[6]; for (int i = 0; i < 200000; i++) { var t = SicThrow.Roll(r); n[t.A - 1]++; n[t.B - 1]++; n[t.C - 1]++; } Assert.All(n, x => Assert.InRange(x, 98800, 101200)); }
}
