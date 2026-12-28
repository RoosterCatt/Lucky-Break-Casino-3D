using System.Diagnostics;
using Casino.Core;
using Casino.Core.Poker;
using Xunit.Abstractions;

namespace Casino.Manager.Tests;

/// <summary>The edge of every game as our guests play it, measured against the number written in the Catalog.</summary>
public class RoundTests(ITestOutputHelper log)
{
    private static (double Edge, double Error, double Micros) Measure(GameKind kind, HouseRule rule, int rounds, int variant = 0, bool counter = false, decimal amount = 20)
    {
        var engine = new RoundEngine(new ManagerRng(new SeededRng(4711)));
        decimal staked = 0, back = 0;
        double squares = 0;
        var clock = Stopwatch.StartNew();
        for (int i = 0; i < rounds; i++)
        {
            engine.Begin(kind, rule);
            var r = engine.Bet(kind, rule, variant, amount, 100_000, 100_000, counter);
            Assert.True(r.Stake > 0 && r.Returned >= 0);
            staked += r.Stake;
            back += r.Returned;
            double net = (double)(r.Stake - r.Returned);
            squares += net * net;
        }
        double mean = (double)(staked / rounds);
        return (1 - (double)(back / staked), Math.Sqrt(squares / rounds) / Math.Sqrt(rounds) / mean, clock.Elapsed.TotalMicroseconds / rounds);
    }

    public static TheoryData<GameKind, HouseRule, int> Everything()
    {
        var data = new TheoryData<GameKind, HouseRule, int>();
        foreach (var info in Catalog.Games)
            if (info.Kind != GameKind.Poker)
                foreach (var rule in Catalog.Rules(info.Kind)) data.Add(info.Kind, rule.Rule, info.Kind == GameKind.Keno ? 300_000 : 200_000);
        return data;
    }

    [Theory, MemberData(nameof(Everything))]
    public void Measured_edge_matches_the_catalog(GameKind kind, HouseRule rule, int rounds)
    {
        var (edge, error, micros) = Measure(kind, rule, rounds);
        double written = Catalog.Rule(kind, rule).Edge;
        log.WriteLine($"{kind} {rule}: measured {edge:P2} +- {error:P2}, written {written:P2}, {micros:0.0} us a round");
        // Four standard errors, and 15 % of the number itself for rounding in the text.
        Assert.InRange(edge, written * 0.85 - 4 * error, written * 1.15 + 4 * error);
    }

    [Fact]
    public void All_slot_machines_keep_a_normal_edge()
    {
        for (int machine = 0; machine < 8; machine++)
        {
            var (edge, error, micros) = Measure(GameKind.Slot, HouseRule.Normal, 60_000, machine, amount: 2);
            log.WriteLine($"{RoundEngine.Machine(machine).Name}: {edge:P2} +- {error:P2}, {micros:0.0} us");
            Assert.InRange(edge, 0.04 - 3 * error, 0.08 + 3 * error);
        }
    }

    /// <summary>The same luck, so only the rule differs: friendly must cost the house, harsh must bring more.</summary>
    [Theory]
    [InlineData(GameKind.Roulette, 400_000), InlineData(GameKind.Blackjack, 250_000), InlineData(GameKind.Craps, 600_000), InlineData(GameKind.Slot, 400_000), InlineData(GameKind.Pazaak, 400_000)]
    public void House_rules_move_the_edge_the_way_they_say(GameKind kind, int rounds)
    {
        var edges = Catalog.Rules(kind).ToDictionary(r => r.Rule, r => Measure(kind, r.Rule, rounds).Edge);
        log.WriteLine(string.Join(", ", edges.Select(e => $"{e.Key} {e.Value:P2}")));
        if (edges.TryGetValue(HouseRule.Friendly, out double friendly)) Assert.True(friendly < edges[HouseRule.Normal]);
        if (edges.TryGetValue(HouseRule.Harsh, out double harsh)) Assert.True(harsh > edges[HouseRule.Normal]);
    }

    [Fact]
    public void A_card_counter_has_a_small_edge_over_the_house()
    {
        var (edge, error, micros) = Measure(GameKind.Blackjack, HouseRule.Normal, 500_000, counter: true);
        log.WriteLine($"Counter: house edge {edge:P2} +- {error:P2}, {micros:0.0} us");
        Assert.InRange(edge, -0.03, 0);
    }

    /// <summary>Plays the real Core game with the strategy of the 2D project's test and compares with our two chances.</summary>
    [Fact]
    public void Ultimate_numbers_match_the_core_game()
    {
        var rng = new ManagerRng(new SeededRng(1));
        decimal staked = 0, back = 0, wonStake = 0, wonBack = 0;
        int win = 0, push = 0;
        const int hands = 40_000;
        for (int i = 0; i < hands; i++)
        {
            var g = new UltimateHoldem();
            g.PlaceBets(1, 0, rng);
            var r = Play(g);
            staked += r.TotalStaked;
            back += r.TotalReturned;
            if (r.TotalReturned > r.TotalStaked) { win++; wonStake += r.TotalStaked; wonBack += r.TotalReturned; }
            else if (r.TotalReturned == r.TotalStaked) push++;
        }
        double edge = 1 - (double)(back / staked);
        log.WriteLine($"Core ultimate: edge {edge:P2}, win {win / (double)hands:P2}, push {push / (double)hands:P2}, a win returns {wonBack / wonStake:0.000}, {staked / hands:0.00} antes a hand");
        double ours = 1 - RoundEngine.UltimateWin * (double)RoundEngine.UltimateReturn - RoundEngine.UltimatePush;
        Assert.InRange(ours, edge - 0.012, edge + 0.012);
    }

    private static UltimateResult Play(UltimateHoldem g)
    {
        var hole = g.PlayerHole;
        if (hole[0].Rank == hole[1].Rank || hole[0].Rank == Rank.Ace || hole[1].Rank == Rank.Ace || hole[0].Rank >= Rank.Queen && hole[1].Rank >= Rank.Queen) return g.BetPreFlop(4);
        g.CheckPreFlop();
        if (HandEvaluator.Evaluate(hole.Concat(g.VisibleBoard).ToList()).Category >= HandCategory.OnePair) return g.BetFlop();
        g.CheckFlop();
        return HandEvaluator.Evaluate(hole.Concat(g.VisibleBoard).ToList()).Category >= HandCategory.OnePair ? g.BetRiver() : g.Fold();
    }

    [Fact]
    public void Rake_is_five_percent_up_to_five_dollars()
    {
        Assert.Equal(1m, RoundEngine.RakeFor(20));
        Assert.Equal(5m, RoundEngine.RakeFor(100));
        Assert.Equal(5m, RoundEngine.RakeFor(4000));
    }
}
