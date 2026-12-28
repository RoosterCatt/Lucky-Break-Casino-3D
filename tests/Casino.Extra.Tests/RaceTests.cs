using Casino.Core;
using Xunit.Abstractions;

namespace Casino.Extra.Tests;

public class RaceTests(ITestOutputHelper log)
{
    public static IEnumerable<RaceBet> All => Enumerable.Range(0, 6).Select(h => new RaceBet(h)).Concat(Enumerable.Range(0, 15).Select(Race.PairOf));
    /// <summary>Hands out every number the draw can ask for, so that all cases are counted, not worked out with the formula of the rules.</summary>
    private sealed class Given(params int[] n) : IRng { private int _i; public int Next(int a, int b) { Assert.InRange(n[_i], a, b - 1); return n[_i++]; } public double NextDouble() => 0; }

    [Fact] public void Pairs_are_numbered_both_ways() { for (int i = 0; i < 15; i++) { var b = Race.PairOf(i); Assert.True(b.First < b.Second); Assert.Equal(i, Race.PairNumber(b.Second, b.First)); } Assert.Equal(15, Enumerable.Range(0, 15).Select(Race.PairOf).Distinct().Count()); }

    [Fact] public void Edge_of_every_bet_counted_over_all_draws()
    {
        // first number 0..99, second 0..(what is left - 1): every case with its exact weight; the later places decide no bet
        var back = All.ToDictionary(b => b, _ => 0.0); double all = 0;
        for (int i = 0; i < 100; i++)
        {
            int w = 0, at = i; while (at >= Race.Weights[w]) at -= Race.Weights[w++]; int rest = 100 - Race.Weights[w];
            for (int j = 0; j < rest; j++) { var r = Race.Draw(new Given(i, j, 0, 0, 0, 0, 0)); Assert.Equal(w, r.Winner); double p = .01 / rest; all += p; foreach (var b in All) back[b] += p * (double)Race.Returned(b, r, 1); }
        }
        Assert.Equal(1, all, 9);
        foreach (var b in All) { double edge = 1 - back[b]; log.WriteLine($"{(b.IsPair ? $"{b.First + 1}+{b.Second + 1}" : $"win {b.First + 1}")}: chance {Race.Chance(b):P3} pays {Race.Pays(b)} to 1, edge {edge:P3}"); Assert.Equal(Race.Edge(b), edge, 9); Assert.InRange(edge, .05, .15); }
    }

    [Fact] public void Every_order_comes_in_as_drawn_on_every_run()
    {
        int runs = 0, changes = 0, late = 0; double closest = 1;
        foreach (var o in Orders(Enumerable.Range(0, 6).ToList())) for (int seed = runs % 7; seed < Race.MostSeed; seed += 7)
        {
            var run = new RaceRun(new RaceResult(o, seed)); runs++; var was = new double[6]; var over = new List<int>(); int lead = -1, n = 0;
            for (double t = 0; t <= RaceRun.End + .5; t += .04)
            {
                var now = new List<(double x, int h)>(); for (int h = 0; h < 6; h++) { double x = run.At(h, t); Assert.True(x >= was[h] - 1e-9, $"horse {h} runs back at {t}"); was[h] = x; if (x >= 1 && !over.Contains(h)) now.Add((x, h)); }
                over.AddRange(now.OrderByDescending(x => x.x).Select(x => x.h)); int l = run.Leader(t); if (t > 2 && t < 19 && l != lead) { if (lead >= 0) { n++; if (t > 13) late++; } lead = l; }
            }
            Assert.Equal(o, over); changes += n; closest = Math.Min(closest, was[o[0]] - was[o[1]]);
        }
        log.WriteLine($"{runs} runs, lead changes per run {(double)changes / runs:0.0}, of these in the last third {(double)late / runs:0.0}, closest finish {closest:0.0000} of the way"); Assert.True((double)changes / runs > 2);
    }
    [Fact] public void Draw_gives_every_horse_once() { var rng = new SeededRng(5); for (int i = 0; i < 5000; i++) { var r = Race.Draw(rng); Assert.Equal(6, r.Order.Distinct().Count()); Assert.InRange(r.Seed, 0, 249); } }
    private static IEnumerable<List<int>> Orders(List<int> l) => l.Count <= 1 ? new[] { l } : l.SelectMany(x => Orders(l.Where(y => y != x).ToList()).Select(r => r.Prepend(x).ToList()));
}
