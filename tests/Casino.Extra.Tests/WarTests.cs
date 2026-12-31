using Casino.Core;
using Casino.Core.Poker;
using Xunit.Abstractions;

namespace Casino.Extra.Tests;

public class WarTests(ITestOutputHelper log)
{
    private static Card C(int rank, Suit suit = Suit.Clubs) => new((Rank)rank, suit);

    [Fact] public void Settle_pays_each_ending()
    {
        void Is(int you, int dealer, bool war, int you2, int dealer2, WarEnd end, decimal staked, decimal main, decimal raise, decimal tie)
        {
            var r = WarGame.Settle(C(you), C(dealer, Suit.Hearts), war, C(you2), C(dealer2), 10, 5); Assert.Equal(end, r.End);
            Assert.Equal(main, r.Main.Profit); Assert.Equal(raise, r.Raise.Profit); Assert.Equal(tie, r.Tie.Profit); Assert.Equal(staked, r.TotalStaked); Assert.Equal(main + raise + tie, r.NetProfit);
        }
        Is(14, 13, false, 2, 2, WarEnd.Won, 15, 10, 0, -5); Is(13, 14, false, 2, 2, WarEnd.Lost, 15, -10, 0, -5); Is(2, 3, true, 14, 2, WarEnd.Lost, 15, -10, 0, -5); // no tie: no war
        Is(9, 9, false, 14, 2, WarEnd.GaveUp, 15, -5, 0, 50); Is(9, 9, true, 8, 7, WarEnd.WarWon, 25, 0, 10, 50); Is(9, 9, true, 7, 7, WarEnd.WarWon, 25, 0, 10, 50); Is(9, 9, true, 7, 14, WarEnd.WarLost, 25, -10, -10, 50);
        Assert.Equal(0, WarGame.Settle(C(9), C(9), true, C(3), C(2), 10, 0).Tie.Profit);
    }

    [Fact] public void The_round_goes_from_bet_to_tie_to_war()
    {
        int ties = 0, wars = 0; var rng = new SeededRng(3); for (int i = 0; i < 4000; i++)
        {
            var g = new WarGame(); Assert.Equal(WarState.Betting, g.State); Assert.Throws<InvalidOperationException>(() => g.Decide(true)); g.Deal(10, 2, rng); Assert.Equal(12, g.TotalWagered); bool tie = g.Player!.Value.Rank == g.Dealer!.Value.Rank; Assert.Null(g.WarPlayer); Assert.Empty(g.Burned);
            if (!tie) { Assert.Equal(WarState.Done, g.State); Assert.NotNull(g.Result); Assert.Throws<InvalidOperationException>(() => g.Decide(true)); continue; }
            ties++; Assert.Equal(WarState.Tie, g.State); Assert.Null(g.Result); Assert.Throws<InvalidOperationException>(() => g.Deal(10, 0, rng)); bool war = i % 2 == 0; var r = g.Decide(war); Assert.Same(r, g.Result); Assert.Equal(WarState.Done, g.State); Assert.Equal(r.TotalStaked, g.TotalWagered);
            if (!war) { Assert.Null(g.WarPlayer); Assert.Equal(WarEnd.GaveUp, r.End); continue; } wars++; Assert.Equal(3, g.Burned.Count); Assert.Equal(g.WarPlayer!.Value.Rank >= g.WarDealer!.Value.Rank ? WarEnd.WarWon : WarEnd.WarLost, r.End); Assert.Equal(22, g.TotalWagered);
        }
        Assert.InRange(ties, 220, 380); Assert.True(wars > 90); Assert.Throws<ArgumentOutOfRangeException>(() => new WarGame().Deal(0, 5, rng)); Assert.Throws<ArgumentOutOfRangeException>(() => new WarGame().Deal(5, -1, rng));
    }

    /// <summary>Gives the smallest or largest number that is allowed, so that the same place of the shoe is asked for again and again.</summary>
    private sealed class Edge(bool high) : IRng { public int Next(int a, int b) => high ? b - 1 : a; public double NextDouble() => 0; }
    [Fact] public void The_shoe_holds_six_decks_and_gives_no_card_twice()
    {
        var shoe = WarGame.Shoe; Assert.Equal(312, shoe.Count); Assert.All(shoe.GroupBy(c => c), g => Assert.Equal(6, g.Count())); Assert.Equal(52, shoe.Distinct().Count());
        foreach (bool high in new[] { false, true }) { var at = WarGame.Draw(7, new Edge(high)); Assert.Equal(7, at.Distinct().Count()); Assert.All(at, i => Assert.InRange(i, 0, 311)); }
        var seen = new int[7, 312]; var rng = new SeededRng(8); const int n = 312 * 400; for (int i = 0; i < n; i++) { var at = WarGame.Draw(7, rng); Assert.Equal(7, at.Distinct().Count()); for (int k = 0; k < 7; k++) seen[k, at[k]]++; }
        for (int k = 0; k < 7; k++) { double chi = 0; for (int i = 0; i < 312; i++) chi += (seen[k, i] - 400.0) * (seen[k, i] - 400) / 400; Assert.InRange(chi, 311 - 125, 311 + 125); } // about 5 standard deviations
    }

    /// <summary>
    /// Every case of the six decks, counted with whole numbers and paid by the rules themselves: the two cards, three burned ones, and the two cards of the war.
    /// Suits do not count, so cases are counted by rank with the number of cards that are left of it.
    /// </summary>
    [Fact] public void House_edges_over_all_cases()
    {
        var left = Enumerable.Repeat(24L, 13).ToArray(); decimal all = 312m * 311 * 310 * 309 * 308 * 307 * 306; const long Rest = 310L * 309 * 308 * 307 * 306;
        decimal war = 0, give = 0, tie = 0, cases = 0, staked = 0, sq = 0; // sums over all cases, for a bet of 1
        decimal mixNet = 0, mixSq = 0, mixStaked = 0; // the same with a tie bet of 1 beside it
        for (int a = 0; a < 13; a++) for (int b = 0; b < 13; b++)
        {
            long w = left[a]; left[a]--; w *= left[b]; left[b]--; void Add(decimal n, WarResult r, WarResult g)
            {
                cases += n; decimal x = r.Main.Profit + r.Raise.Profit; war += n * x; sq += n * x * x; staked += n * (r.Main.Staked + r.Raise.Staked); give += n * (g.Main.Profit + g.Raise.Profit); tie += n * r.Tie.Profit; mixNet += n * r.NetProfit; mixSq += n * r.NetProfit * r.NetProfit; mixStaked += n * r.TotalStaked;
            }
            if (a != b) { var r = WarGame.Settle(C(a + 2), C(b + 2), true, default, default, 1, 1); Add((decimal)w * Rest, r, r); }
            else
            {
                var n = new long[13, 13]; for (int x = 0; x < 13; x++) for (int y = 0; y < 13; y++) for (int z = 0; z < 13; z++) { long k = left[x]; left[x]--; k *= left[y]; left[y]--; k *= left[z]; left[z]--; for (int p = 0; p < 13; p++) { long q = k * left[p]; left[p]--; for (int d = 0; d < 13; d++) n[p, d] += q * left[d]; left[p]++; } left[z]++; left[y]++; left[x]++; }
                for (int p = 0; p < 13; p++) for (int d = 0; d < 13; d++) Add((decimal)w * n[p, d], WarGame.Settle(C(a + 2), C(b + 2), true, C(p + 2), C(d + 2), 1, 1), WarGame.Settle(C(a + 2), C(b + 2), false, default, default, 1, 1));
            }
            left[b]++; left[a]++;
        }
        Assert.Equal(all, cases); double e = (double)(-war / all), g2 = (double)(-give / all), t = (double)(-tie / all), risk = (double)(-war / staked), spread = Math.Sqrt((double)(sq / all) - e * e);
        log.WriteLine($"always war {e:P4} of the bet, {risk:P4} of all money bet, spread {spread:0.000}; always giving up {g2:P4}; tie bet {t:P4}");
        double per = (double)(staked / all), perMix = (double)(mixStaked / all); log.WriteLine($"per unit bet: alone edge {risk:0.0000} spread {spread / per:0.00} top {1 / per:0.0}; with an equal tie bet edge {(double)(-mixNet / mixStaked):0.0000} spread {Math.Sqrt((double)(mixSq / all) - Math.Pow((double)(mixNet / all), 2)) / perMix:0.00} top {11.0 / 3:0.0}");
        // published: wizardofodds.com/games/casino-war, six decks, no bonus
        Assert.Equal(.0288, e, 4); Assert.Equal(.0370, g2, 4); Assert.Equal(.1865, t, 4); Assert.Equal(1.05, spread, 2); Assert.True(e > 0 && g2 > e && t > 0, "no bet favours the player, and going to war is the better choice");
    }

    [Fact] public void Many_rounds_of_the_game_come_near_the_exact_edge()
    {
        var rng = new SeededRng(12); decimal net = 0, tie = 0; const int n = 1500000; for (int i = 0; i < n; i++) { var g = new WarGame(); g.Deal(1, 1, rng); if (g.State == WarState.Tie) g.Decide(true); var r = g.Result!; net += r.Main.Profit + r.Raise.Profit; tie += r.Tie.Profit; }
        log.WriteLine($"simulated: war {-net / n:P3}, tie bet {-tie / n:P3}"); Assert.InRange((double)(-net / n), .0288 - .0035, .0288 + .0035); Assert.InRange((double)(-tie / n), .1865 - .01, .1865 + .01);
    }
}
