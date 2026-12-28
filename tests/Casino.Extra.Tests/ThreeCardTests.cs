using Casino.Core;
using Casino.Core.Poker;
using Xunit.Abstractions;

namespace Casino.Extra.Tests;

public class ThreeCardTests(ITestOutputHelper log)
{
    private static readonly Card[] Deck = Enumerable.Range(0, 52).Select(i => new Card((Rank)(i / 4 + 2), (Suit)(i % 4))).ToArray();
    private static ThreeValue V(string s) { var c = s.Split(' ').Select(x => new Card((Rank)("..23456789TJQKA".IndexOf(x[0])), (Suit)"cdhs".IndexOf(x[1]))).ToList(); return ThreeValue.Of(c); }

    [Fact] public void Hands_rank_as_in_the_book()
    {
        string[] up = { "2c 3d 5h", "Jc Td 8h", "Qc 2d 3h", "Qc 6d 3h", "Qc 6d 4h", "Ac Kd Jh", "2c 2d 3h", "2c 2d Ah", "3c 3d 2h", "Ac Ad Kh", "2c 3c 5c", "Ac Kc Jc", "Ac 2d 3h", "2c 3d 4h", "Ac Kd Qh", "2c 2d 2h", "Ac Ad Ah", "Ac 2c 3c", "Ac Kc Qc" };
        for (int i = 1; i < up.Length; i++) Assert.True(V(up[i]).CompareTo(V(up[i - 1])) > 0, up[i] + " beats " + up[i - 1]); Assert.Equal(0, V("Ac 7d 2h").CompareTo(V("2s 7h Ad")));
        Assert.False(ThreeCardGame.Qualifies(V("Jc Td 8h"))); Assert.True(ThreeCardGame.Qualifies(V("Qc 2d 3h"))); Assert.False(ThreeCardGame.ShouldPlay(V("Qc 6d 3h"))); Assert.True(ThreeCardGame.ShouldPlay(V("Qc 6d 4h")));
    }

    [Fact] public void Pair_plus_over_all_22100_hands()
    {
        var n = new int[6]; long back = 0, all = 0; for (int a = 0; a < 52; a++) for (int b = a + 1; b < 52; b++) for (int c = b + 1; c < 52; c++) { var r = ThreeValue.Of(Deck[c], Deck[a], Deck[b]).Rank; n[(int)r]++; all++; int p = ThreeCardGame.PairPlusPays(r); if (p > 0) back += p + 1; }
        Assert.Equal(new[] { 16440, 3744, 1096, 720, 52, 48 }, n); double edge = 1 - (double)back / all; log.WriteLine($"Pair Plus edge {edge:P4}"); Assert.Equal(.0728, edge, 4);
    }

    /// <summary>All 22,100 hands of the player against all 18,424 of the dealer (407 million cases), paid by the rules themselves.</summary>
    [Fact] public void Ante_and_play_with_the_best_strategy_over_all_cases()
    {
        var value = new ThreeValue[52 * 52 * 52]; var hands = new List<(int a, int b, int c)>(); for (int a = 0; a < 52; a++) for (int b = a + 1; b < 52; b++) for (int c = b + 1; c < 52; c++) { hands.Add((a, b, c)); value[(a * 52 + b) * 52 + c] = ThreeValue.Of(Deck[a], Deck[b], Deck[c]); }
        var v = hands.Select(h => value[(h.a * 52 + h.b) * 52 + h.c]).ToArray(); var mask = hands.Select(h => 1ul << h.a | 1ul << h.b | 1ul << h.c).ToArray(); var net = new long[hands.Count]; var wrong = 0; var squares = new long[hands.Count];
        // what one ante brings with the play bet, for the ways a hand can end: asked from Settle once per kind of ending and hand
        Parallel.For(0, hands.Count, i =>
        {
            long sum = 0, sq = 0, count = 0; var me = v[i]; long lose = 0, tie = 0, win = 0, no = 0; for (int j = 0; j < v.Length; j++) { if ((mask[i] & mask[j]) != 0) continue; count++; if (!ThreeCardGame.Qualifies(v[j])) no++; else { int c = me.CompareTo(v[j]); if (c > 0) win++; else if (c < 0) lose++; else tie++; } }
            long N(string d) => (long)ThreeCardGame.Settle(me, V(d), false, 1, 0).NetProfit; int bonus = ThreeCardGame.BonusPays(me.Rank); Assert.Equal(18424, count);
            void Add(long k, long x) { sum += k * x; sq += k * x * x; } Add(no, 1 + bonus); Add(win, 2 + bonus); Add(tie, bonus); Add(lose, -2 + bonus); if (no > 0 && N("2c 3d 5h") != 1 + bonus) throw new Exception("not qualified pays differently");
            net[i] = sum; squares[i] = sq; if (sum > -count != ThreeCardGame.ShouldPlay(me)) Interlocked.Increment(ref wrong);
        });
        Assert.Equal(0, wrong); double ev = 0, sq2 = 0, plays = 0; for (int i = 0; i < net.Length; i++) { bool play = net[i] > -18424; ev += play ? net[i] : -18424; sq2 += play ? squares[i] : 18424; if (play) plays++; }
        double all = 22100.0 * 18424; ev /= all; double staked = 1 + plays / 22100; log.WriteLine($"edge {-ev:P4} of the ante, {-ev / staked:P4} of all money bet, plays {plays / 22100:P2}, spread {Math.Sqrt(sq2 / all - ev * ev):0.000} per ante, {Math.Sqrt(sq2 / all - ev * ev) / staked:0.000} per unit bet"); Assert.Equal(.0337, -ev, 4); Assert.Equal(.0201, -ev / staked, 4);
    }

    [Fact] public void Settle_pays_each_ending()
    {
        void Is(string you, string dealer, bool fold, decimal net) => Assert.Equal(net, ThreeCardGame.Settle(V(you), V(dealer), fold, 10, 5).NetProfit);
        Is("Qc 7d 4h", "Jc Td 8h", false, 10 - 5); Is("Qc 7d 4h", "Qd 5d 4c", false, 20 - 5); Is("Qc 7d 4h", "Kd 5d 4c", false, -20 - 5); Is("Qc 7d 4h", "Qd 7s 4c", false, -5); Is("Qc 7d 4h", "2d 3s 5c", true, -15);
        Is("9c 8c 7c", "Ac Kc Qc", false, -20 + 50 + 200); Is("9c 8d 7c", "2c 3s 5c", false, 10 + 10 + 30); Is("4c 4d 4h", "Kc Ks 5c", false, 20 + 40 + 150); Is("4c 4d 5h", "Kc Ks 5c", true, -10 + 5);
    }

    [Fact] public void Many_hands_of_the_game_come_near_the_exact_edge()
    {
        var rng = new SeededRng(11); var g = new ThreeCardGame(); decimal net = 0, side = 0; const int n = 400000; for (int i = 0; i < n; i++) { g.Deal(1, 1, rng); Assert.Equal(6, g.Player.Concat(g.Dealer).Distinct().Count()); var r = g.Decide(ThreeCardGame.ShouldPlay(ThreeValue.Of(g.Player))); side += r.PairPlus.Profit; net += r.NetProfit - r.PairPlus.Profit; Assert.Equal(g.TotalWagered, r.TotalStaked); }
        log.WriteLine($"simulated: ante {-net / n:P2}, Pair Plus {-side / n:P2}"); Assert.InRange((double)(-net / n), .0337 - .012, .0337 + .012); Assert.InRange((double)(-side / n), .0728 - .02, .0728 + .02);
    }
}
