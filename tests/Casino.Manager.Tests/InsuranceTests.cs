using Casino.Core;
using Xunit;

namespace Casino.Manager.Tests;

public class InsuranceTests
{
    private static ManagerGame House(int seed = 3) => ManagerGame.New(Strategies.Plan, new SeededRng(seed), Difficulty.Normal, secondVersion: true);

    /// <summary>LBC_TAIL=plays: the same for single bets of a fixed size, every game.</summary>
    [Fact]
    public void Measure_single_bets()
    {
        int plays = int.Parse(Environment.GetEnvironmentVariable("LBC_TAIL") ?? "0");
        if (plays == 0) return;
        var rng = new SeededRng(7); var engine = new RoundEngine(rng); string file = Environment.GetEnvironmentVariable("LBC_COVER_FILE")!;
        foreach (GameKind kind in Enum.GetValues<GameKind>())
        {
            if (kind is GameKind.Poker or GameKind.Keno) continue;
            foreach (decimal bet in kind == GameKind.Slot ? new[] { 500m } : new[] { 500m })
            {
                double above = 0, bets = 0; decimal most = 0; var tail = new SortedDictionary<decimal, int>(); int n = kind == GameKind.Slot ? RoundEngine.SlotKinds : 1;
                for (int v = 0; v < n; v++) for (int i = 0; i < plays; i++)
                {
                    engine.Begin(kind, Catalog.Rules(kind)[0].Rule); var r = engine.Bet(kind, Catalog.Rules(kind)[0].Rule, v, bet, 1_000_000, 500);
                    decimal net = r.Returned - r.Stake; bets += (double)r.Stake; most = Math.Max(most, net); if (net > 20 * r.Stake && kind != GameKind.Slot) tail[net / r.Stake] = tail.GetValueOrDefault(net / r.Stake) + 1; if (net > 10_000) above += (double)net - 10_000;
                }
                File.AppendAllText(file, $"{kind} bet {bet} (real {bets / plays / n:0.0}): most {most}, cents {above / bets * 100:0.0000} {string.Join(", ", tail.Select(t => $"{t.Key:0.#}: {t.Value / (double)plays:0.000000}"))}\n");
            }
        }
    }

    /// <summary>LBC_COVER=houses: thirty days of attentive owners with the insurance. What it cost and what it should pay in the long run.</summary>
    [Fact]
    public void Measure_houses()
    {
        int houses = int.Parse(Environment.GetEnvironmentVariable("LBC_COVER") ?? "0");
        if (houses == 0) return;
        double risk = 0; decimal cost = 0, paid = 0, most = 0; int days = 0; var single = new List<decimal>();
        for (int h = 0; h < houses; h++)
        {
            var t = new Trial(Owner.Attentive, 500 + h);
            t.G.RoundPlayed += (plot, _, stake, _) => risk += ManagerGame.WinRisk(t.G.Plot(plot)!.Kind, stake);
            t.G.SetWinCover(true); t.Run(30); days += t.Days.Count; cost += t.G.WinCoverCost; paid += t.G.WinCoverPaid; most = Math.Max(most, t.G.WinCoverPrice); single.Add(t.G.WinCoverPaid);
        }
        File.AppendAllText(Environment.GetEnvironmentVariable("LBC_COVER_FILE")!, $"{houses} houses, {days} days: cost {cost / days:0.00} a day, fair {risk / days:0.00}, really paid {paid / days:0.00}, dearest day {most}, houses with a payment {single.Count(x => x > 0)}\n");
    }

    [Fact]
    public void Chances_in_the_table_are_those_of_the_games()
    {
        foreach (var kind in new[] { GameKind.Keno, GameKind.Bingo, GameKind.Roulette, GameKind.MoneyWheel, GameKind.Scoundrel, GameKind.Baccarat, GameKind.Craps })
        {
            var engine = new RoundEngine(new SeededRng(21)); double sum = 0; const int Plays = 150_000; decimal bet = kind == GameKind.Keno ? 100 : 500;
            for (int i = 0; i < Plays; i++) { engine.Begin(kind, Catalog.Rules(kind)[0].Rule); var r = engine.Bet(kind, Catalog.Rules(kind)[0].Rule, 0, bet, 1_000_000, 500); sum += (double)Math.Max(0, r.Returned - r.Stake - ManagerGame.WinCoverFrom); }
            double table = ManagerGame.WinRisk(kind, bet);
            if (table == 0) Assert.Equal(0, sum); else Assert.InRange(sum / Plays / table, kind == GameKind.Keno ? 0.4 : 0.75, kind == GameKind.Keno ? 1.8 : 1.25);
        }
    }

    [Fact]
    public void Off_until_bought_then_paid_every_day()
    {
        var g = House(); Assert.False(g.WinCover); decimal cash = g.Finance.Cash;
        Assert.True(g.SetWinCover(true).Ok); Assert.Equal(cash - 5, g.Finance.Cash); Assert.True(g.WinCoverToday); Assert.Equal(-5, g.Finance.Today[EntryKind.Insurance]);
        Assert.False(g.SetWinCover(true).Ok); Assert.True(g.SetWinCover(false).Ok); Assert.True(g.WinCoverToday); Assert.True(g.SetWinCover(true).Ok); Assert.Equal(cash - 5, g.Finance.Cash);
        var back = ManagerGame.Load(g.Save(), Strategies.Plan); Assert.True(back.WinCover && back.WinCoverToday); Assert.Equal(5, back.WinCoverCost);
        Strategies.Setup(g); g.OpenDoors(); while (g.Phase == GamePhase.Open) g.Tick(1); g.StartNextDay(); Assert.True(g.WinCoverToday); Assert.True(g.WinCoverCost >= 10);
        var old = ManagerGame.New(Strategies.Plan, new SeededRng(3)); Assert.False(old.SetWinCover(true).Ok);
    }

    /// <summary>The same house with and without: the guests win the same, only the safe differs, by exactly what the insurance cost and paid.</summary>
    [Theory, InlineData(5)]
    public void Guests_get_everything_and_the_house_the_part_above(int from)
    {
        for (int seed = from; seed < 400; seed++)
        {
            var with = Play(seed, true, out decimal won, out decimal above, out int big); if (big == 0) continue;
            var without = Play(seed, false, out decimal won2, out _, out _);
            Assert.Equal(won2, won); Assert.Equal(above, with.WinCoverPaid);
            Assert.Equal(without.Finance.Cash + above - with.WinCoverCost, with.Finance.Cash);
            Assert.Contains(with.Messages, m => m.From == "Insurance"); return;
        }
        Assert.Fail("No big win in any of these houses.");
    }
    private static ManagerGame Play(int seed, bool insured, out decimal won, out decimal above, out int big)
    {
        var g = House(seed); decimal w = 0, a = 0; int n = 0; if (insured) g.SetWinCover(true);
        foreach (var kind in new[] { GameKind.Keno, GameKind.Keno }) { var p = g.Plots.First(x => x.Kind == GameKind.Keno); p.Owned = true; p.MinBet = 100; p.MaxBet = 500; }
        g.RoundPlayed += (_, _, stake, back) => { w += back - stake; if (back - stake > 10_000 && stake <= 500) { a += back - stake - 10_000; n++; } };
        g.OpenDoors(); while (g.Phase == GamePhase.Open) g.Tick(1);
        (won, above, big) = (w, a, n); return g;
    }
}
