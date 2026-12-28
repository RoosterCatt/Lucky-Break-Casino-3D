using Casino.Core;
using Xunit.Abstractions;

namespace Casino.Mob.Tests;

public class OddsTests(ITestOutputHelper log)
{
    [Theory]
    [InlineData(Game.Blackjack)] [InlineData(Game.Baccarat)] [InlineData(Game.Craps)] [InlineData(Game.MoneyWheel)]
    [InlineData(Game.Keno)] [InlineData(Game.Bingo)] [InlineData(Game.Pazaak)] [InlineData(Game.Slot)]
    public void Averages_fit_the_real_games(Game game)
    {
        var t = new Tables(new SeededRng(5));
        double sum = 0, sq = 0, top = 0;
        const int n = 60000;
        for (int i = 0; i < n; i++)
        {
            var r = t.Play(game, 10);
            double x = (double)((r.Returned - r.Stake) / 10);
            sum += x; sq += x * x; top = Math.Max(top, x);
        }
        double mean = sum / n, spread = Math.Sqrt(sq / n - mean * mean);
        var o = Odds.Of(game);
        log.WriteLine($"{game}: edge {-mean:0.000} (table {o.Edge}), spread {spread:0.00} (table {o.Spread}), top {top:0}");
        Assert.InRange(o.Spread, spread * 0.8, spread * 1.6);
        Assert.InRange(o.Edge, -mean - 0.06, -mean + 0.06);
    }
}
