using Casino.Core;
using Casino.Core.Poker;
using Xunit.Abstractions;

namespace Casino.Extra.Tests;

public class PaiGowTests(ITestOutputHelper log)
{
    private static Card C(string x) => x == "**" ? PaiGowGame.Joker : new Card((Rank)"..23456789TJQKA".IndexOf(x[0]), (Suit)"cdhs".IndexOf(x[1]));
    private static List<Card> H(string s) => s.Split(' ').Select(C).ToList(); private static PaiValue V(string s) => PaiValue.Of(H(s));
    private static string Name(Card c) => PaiGowGame.IsJoker(c) ? "**" : "..23456789TJQKA"[(int)c.Rank] + "" + "cdhs"[(int)c.Suit];

    [Fact] public void Hands_rank_as_in_the_book()
    {
        string[] up = { "2c 3d 4h 5s 7c", "Kc Qd Jh 9s 8c", "** Qd Jh 9s 7c", "2c 2d 3h 4s 5c", "Ac ** Kh Qs 9c", "2c 2d 3h 3s 4c", "Ac ** Kh Ks 9c", "2c 2d 2h 3s 4c", "Ac Ad ** 3s 4c", "2c 3d 4h 5s 6c", "9c Td Jh Qs Kc", "Ac 2d 3h 4s 5c", "Tc Jd Qh Ks Ac", "2c 3c 4c 5c 7c", "Ac Kc Qc Jc 9c", "2c 2d 2h 3s 3c", "Ac Ad ** Ks Kc", "2c 2d 2h 2s 3c", "Ac Ad Ah ** Kc", "2c 3c 4c 5c 6c", "9c Tc Jc Qc Kc", "Ac 2c 3c 4c 5c", "Tc Jc Qc Kc Ac", "Ac Ad Ah As **" };
        for (int i = 1; i < up.Length; i++) Assert.True(V(up[i]).CompareTo(V(up[i - 1])) > 0, up[i] + " beats " + up[i - 1]);
        // the joker completes: the best straight, the missing high card of a flush, never a pair of anything but aces
        Assert.Equal(V("Tc Jd Qh Ks Ac"), V("Tc Jd Qh Ks **")); Assert.Equal(V("Ac 2d 3h 4s 5c"), V("** 2d 3h 4s 5c")); Assert.Equal(V("5c 6d 7h 8s 9c"), V("5c ** 7h 8s 9c")); Assert.Equal(V("6c 7d 8h 9s Tc"), V("6c 7d 8h 9s **")); Assert.Equal(V("Ac Kc 9c 5c 2c"), V("Ac ** 9c 5c 2c")); Assert.Equal(PaiRank.StraightFlush, V("Ac ** 3c 4c 5c").Rank);
        Assert.Equal(PaiRank.Pair, V("Kc Kd ** 3s 5c").Rank); Assert.Equal(PaiRank.Pair, V("** Ad").Rank); Assert.Equal(PaiRank.HighCard, V("** Kd").Rank); Assert.True(V("2c 2d").CompareTo(V("Ac Kd")) > 0);
    }

    /// <summary>All 2,598,960 hands of the 52 cards and all 270,725 hands with the joker, against the counts known from the books (pai gow poker, five cards out of 53).</summary>
    [Fact] public void All_hands_of_53_cards_are_counted()
    {
        var d = PaiGowGame.NewDeck(); var plain = new int[10]; var wild = new int[10]; var h = new Card[5]; int nut = 0;
        for (int a = 0; a < 53; a++) for (int b = a + 1; b < 53; b++) for (int c = b + 1; c < 53; c++) for (int e = c + 1; e < 53; e++) for (int f = e + 1; f < 53; f++) { h[0] = d[a]; h[1] = d[b]; h[2] = d[c]; h[3] = d[e]; h[4] = d[f]; var v = PaiValue.Of(h); (f == 52 ? wild : plain)[(int)v.Rank]++; if (v.Rank == PaiRank.StraightFlush && v.StraightTop == 14) nut++; }
        log.WriteLine("without joker " + string.Join(" ", plain) + "; with joker " + string.Join(" ", wild) + "; royal " + nut); Assert.Equal(new[] { 1302540, 1098240, 123552, 54912, 10200, 5108, 3744, 624, 40, 0 }, plain); Assert.Equal(270725, wild.Sum()); Assert.Equal(1, wild[9]); Assert.Equal(4 + 20, nut);
        // the published counts for five of 53 cards (wizardofodds.com/games/pai-gow-poker): nothing, pair, two pair, threes, straight, flush, full house, fours, straight flush with royal, five aces
        Assert.Equal(new[] { 1418964, 1215024, 138600, 63360, 20532, 7804, 4368, 828, 180 + 24, 1 }, plain.Zip(wild, (x, y) => x + y));
    }

    /// <summary>Every rule of the house way once: seven cards and the two in front.</summary>
    [Theory]
    [InlineData("Ac Kd Th 8s 6c 4d 2h", "Kd Th")] [InlineData("** Kd Th 8s 6c 4d 2h", "Kd Th")] [InlineData("7c 7d Ah Ts 5c 4d 2h", "Ah Ts")] [InlineData("** Ad Kh Ts 5c 4d 2h", "Kh Ts")] // nothing, one pair
    [InlineData("6c 6d 3h 3s Kc Jd 9h", "Kc Jd")] [InlineData("6c 6d 3h 3s Ac Jd 9h", "Ac Jd")] [InlineData("9c 9d 3h 3s Kc Jd 5h", "3h 3s")] [InlineData("9c 9d 3h 3s Ac Jd 5h", "Ac Jd")] [InlineData("Tc Td 7h 7s Ac Jd 5h", "Ac Jd")] [InlineData("Kc Kd 3h 3s ** Jd 5h", "** Jd")] [InlineData("Kc Kd 7h 7s Ac Jd 5h", "7h 7s")] [InlineData("Kc Kd Jh Js Ac 9d 5h", "Jh Js")] [InlineData("Ac Ad 2h 2s Kc Jd 5h", "2h 2s")] [InlineData("Qc Qd 2h 2s Kc Jd 5h", "2h 2s")]
    [InlineData("9c 9d 3h 3s 6c 6d 5h", "9c 9d")] [InlineData("8c 8d 8h Ks Qc 4d 2h", "Ks Qc")] [InlineData("Ac Ad Ah Ks Qc 4d 2h", "Ac Ks")] [InlineData("8c 8d 8h 5s 5c 5d 2h", "8c 8d")] // three pair, threes
    [InlineData("8c 8d 8h 5s 5c Kd 2h", "5s 5c")] [InlineData("8c 8d 8h 2s 2c Kd Ah", "Kd Ah")] [InlineData("8c 8d 8h 2s 2c Kd Qh", "2s 2c")] [InlineData("8c 8d 8h 5s 5c Kd Kh", "Kd Kh")] // full houses
    [InlineData("5c 5d 5h 5s Kc Qd 9h", "Kc Qd")] [InlineData("9c 9d 9h 9s Kc Qd 4h", "9c 9d")] [InlineData("9c 9d 9h 9s Ac Qd 4h", "Ac Qd")] [InlineData("Jc Jd Jh Js Ac Qd 4h", "Jc Jd")] [InlineData("Jc Jd Jh Js 3c 3d 4h", "3c 3d")] [InlineData("Ac Ad Ah As Kc Qd 4h", "Ac Ad")] [InlineData("Ac Ad Ah As Kc Kd 4h", "Kc Kd")] [InlineData("Ac Ad Ah As ** Kd 4h", "Ac Ad")] [InlineData("Ac Ad Ah As ** Kd Kh", "Kd Kh")]
    [InlineData("4c 5d 6h 7s 8c Kd Jh", "Kd Jh")] [InlineData("2c 5c 6c 9c Jc Kc Ad", "Kc Ad")] [InlineData("4c 5d 6h 7s 8c 9d Th", "9d Th")] [InlineData("4c 5d 6h 7s 8c 8d Kh", "8c Kh")] [InlineData("4c 5d 6h 7s 8c Kd Kh", "Kd Kh")] [InlineData("4c 5d 6h 7s 8c 8d 8h", "8c 8d")] [InlineData("2c 3c 5c 6c 6d 9c 9d", "6c 6d")]
    [InlineData("2c 4c 6c Kc Ac Kd 9h", "Ac 9h")] // ace and a pair of kings: pair behind, ace in front
    public void The_house_way(string seven, string front)
    {
        var h = PaiGowGame.HouseWay(H(seven)); Assert.True(h.Allowed); Assert.Equal(V(front), h.LowValue); if (h.LowValue.Rank == PaiRank.HighCard) Assert.Equal(front.Split(' ').Select(x => x[0]).OrderBy(x => x), h.Low.Select(c => Name(c)[0]).OrderBy(x => x));
    }

    [Fact] public void Settle_pays_each_ending()
    {
        PaiHands S(string high, string low) => new(H(high), H(low)); void Is(PaiHands you, PaiHands d, decimal net) => Assert.Equal(net, PaiGowGame.Settle(you, d, 20).NetProfit); var me = S("9c 9d 5h 4s 2c", "Ac Kd");
        Is(me, S("8c 8d 5h 4d 3c", "Ad Qd"), 19); Is(me, S("8c 8d 5h 4d 3c", "Ah Ks"), 0); /* copy of the low hand */ Is(me, S("9h 9s 5d 4d 2d", "Ah Qs"), 0); /* copy of the high hand */ Is(me, S("9h 9s 5d 4d 2d", "Ah Ks"), -20); Is(me, S("Th Ts 5d 4d 2d", "2h 2s"), -20); Is(me, S("Th Ts 5d 4d 2d", "Ah Qs"), 0);
        var g = new PaiGowGame(); g.Deal(10, new SeededRng(5)); var low = PaiGowGame.Split(g.Player, PaiGowGame.HouseWay(g.Player).Low); Assert.Throws<ArgumentException>(() => PaiGowGame.Split(g.Player, new[] { g.Player[0], g.Player[0] })); Assert.Throws<ArgumentException>(() => PaiGowGame.Split(g.Player, g.Dealer.Take(2).ToArray())); Assert.Equal(10, g.Set(low.Low).Staked); Assert.Equal(PaiState.Done, g.State);
        Assert.False(S("Kc Qd 9h 5s 3c", "Ac 2d").Allowed); Assert.False(S("2c 2d 9h 5s 3c", "3s 3d").Allowed); Assert.True(S("Ac Qd 9h 5s 3c", "Kc Qh").Allowed);
    }

    /// <summary>
    /// The edge is MEASURED, not counted: all deals would be 8 thousand million million. Both sides play the house way. LBC_PAIGOW = more deals (in millions).
    /// Published for the same rules: win 29.12, push 40.50, lose 30.38 percent, edge 2.72 percent.
    /// </summary>
    [Fact] public void Many_deals_come_near_the_published_edge()
    {
        int parts = int.TryParse(Environment.GetEnvironmentVariable("LBC_PAIGOW"), out var m) ? m * 4 : 16; const int each = 250000; long won = 0, lost = 0; int notAllowed = 0;
        Parallel.For(0, parts, p => { var rng = new SeededRng(1000 + p); var g = new PaiGowGame(); long w = 0, l = 0; for (int i = 0; i < each; i++) { g.Deal(1, rng); var mine = PaiGowGame.HouseWay(g.Player); if (!mine.Allowed) { Interlocked.Increment(ref notAllowed); break; } var r = g.Set(mine.Low); if (r.End == PaiEnd.Won) w++; else if (r.End == PaiEnd.Lost) l++; if (r.NetProfit != (r.End == PaiEnd.Won ? .95m : r.End == PaiEnd.Lost ? -1 : 0)) throw new Exception("money"); } Interlocked.Add(ref won, w); Interlocked.Add(ref lost, l); });
        double n = (double)parts * each, a = won / n, b = lost / n, edge = b - .95 * a, sd = Math.Sqrt(.95 * .95 * a + b - edge * edge); log.WriteLine($"{n:N0} deals: win {a:P2}, push {1 - a - b:P2}, lose {b:P2}, edge {edge:P3} (+- {2 * sd / Math.Sqrt(n):P3}), spread {sd:0.000}"); Assert.Equal(0, notAllowed); Assert.InRange(edge, .0272 - .0025, .0272 + .0025); Assert.InRange(a, .285, .297);
    }
}
