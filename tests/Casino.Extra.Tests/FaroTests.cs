using Casino.Core;
using Casino.Core.Poker;
using Xunit.Abstractions;

namespace Casino.Extra.Tests;

public class FaroTests(ITestOutputHelper log)
{
    private static Card C(int rank, Suit suit = Suit.Clubs) => new((Rank)rank, suit);
    private static FaroBet On(int rank, bool copper = false, decimal amount = 10) => FaroBet.Card((Rank)rank, amount, copper);

    [Fact] public void A_card_bet_wins_loses_waits_or_is_split()
    {
        void Is(FaroBet b, int bank, int players, decimal? back) => Assert.Equal(back, FaroGame.Returned(b, C(bank), C(players, Suit.Hearts), null));
        Is(On(9), 4, 9, 20); Is(On(9), 9, 4, 0); Is(On(9), 4, 5, null); Is(On(9), 9, 9, 5); Is(On(9), 4, 4, null);
        Is(On(9, true), 4, 9, 0); Is(On(9, true), 9, 4, 20); Is(On(9, true), 4, 5, null); Is(On(9, true), 9, 9, 5);
    }

    [Fact] public void The_high_card_bet_is_decided_every_turn_and_the_ace_is_low()
    {
        void Is(bool copper, int bank, int players, decimal back) => Assert.Equal(back, FaroGame.Returned(FaroBet.High(10, copper), C(bank), C(players, Suit.Hearts), null));
        Is(false, 12, 13, 20); Is(false, 13, 12, 0); Is(false, 7, 7, 5); Is(false, 14, 2, 20); Is(false, 2, 14, 0); Is(false, 13, 14, 0); Is(true, 12, 13, 0); Is(true, 13, 12, 20); Is(true, 7, 7, 5); Is(true, 2, 14, 20);
    }

    [Fact] public void Calling_the_turn_pays_only_the_right_order()
    {
        var call = FaroBet.Call(C(13).Rank, C(5).Rank, C(9).Rank, 10); decimal? Back(FaroBet b, int x, int y, int z) => FaroGame.Returned(b, C(x), C(y), C(z));
        Assert.Equal(50, Back(call, 13, 5, 9)); Assert.Equal(0, Back(call, 5, 13, 9)); Assert.Equal(0, Back(call, 13, 9, 5)); Assert.Null(FaroGame.Returned(call, C(13), C(5), null));
        var cat = FaroBet.Call(C(5).Rank, C(9).Rank, C(5).Rank, 10); Assert.Equal(30, Back(cat, 5, 9, 5)); Assert.Equal(0, Back(cat, 5, 5, 9));
    }

    [Fact] public void A_deck_is_soda_then_25_turns_then_the_hock()
    {
        var rng = new SeededRng(5); for (int n = 0; n < 200; n++)
        {
            var g = new FaroGame(rng); var seen = new List<Card> { g.Soda }; Assert.Equal(51, g.Left.Count); Assert.DoesNotContain(g.Soda, g.Left);
            for (int t = 1; t <= 25; t++)
            {
                Assert.False(g.Over); Assert.Equal(t == 25, g.LastTurn); var r = g.Deal(Array.Empty<FaroBet>(), rng); Assert.Equal(t, g.Turns); seen.Add(r.Bank); seen.Add(r.Players); Assert.Equal(t == 25, r.Hock.HasValue); if (r.Hock is Card h) seen.Add(h);
                for (int k = 2; k <= 14; k++) Assert.Equal(4 - seen.Count(c => (int)c.Rank == k), g.LeftOf((Rank)k));
            }
            Assert.True(g.Over); Assert.Equal(52, seen.Distinct().Count()); Assert.Throws<InvalidOperationException>(() => g.Deal(Array.Empty<FaroBet>(), rng));
        }
    }

    [Fact] public void A_turn_books_only_what_it_decides()
    {
        var rng = new SeededRng(9); for (int n = 0; n < 500; n++)
        {
            var g = new FaroGame(rng); var bets = Enumerable.Range(2, 13).Select(k => On(k, k % 2 == 0)).Append(FaroBet.High(4)).ToList(); var r = g.Deal(bets, rng); int ranks = r.Bank.Rank == r.Players.Rank ? 1 : 2;
            Assert.Equal(bets.Count, r.Returned.Count); Assert.Equal(ranks + 1, r.Returned.Count(x => x.HasValue)); Assert.Equal(ranks * 10 + 4, r.TotalStaked); Assert.Equal(r.Returned.Sum(x => x ?? 0), r.TotalReturned);
            for (int i = 0; i < bets.Count; i++) Assert.Equal(FaroGame.Returned(bets[i], r.Bank, r.Players, r.Hock), r.Returned[i]);
        }
    }

    [Fact] public void Bets_that_can_not_be_decided_are_refused()
    {
        var g = FaroGame.Of(new[] { C(13), C(5), C(5, Suit.Hearts) }); var rng = new SeededRng(1); Assert.True(g.LastTurn); Assert.True(g.Takes(On(13))); Assert.False(g.Takes(On(9))); Assert.False(g.Takes(On(13, false, 0))); Assert.False(g.Takes(On(13, false, -1)));
        Assert.True(g.Takes(FaroBet.Call(Rank.Five, C(13).Rank, Rank.Five, 1))); Assert.False(g.Takes(FaroBet.Call(C(13).Rank, C(13).Rank, Rank.Five, 1))); Assert.False(g.Takes(FaroBet.Call(C(14).Rank, C(13).Rank, Rank.Five, 1))); Assert.Throws<ArgumentException>(() => g.Deal(new[] { On(9) }, rng));
        Assert.False(new FaroGame(rng).Takes(FaroBet.Call(Rank.Two, Rank.Three, Rank.Four, 1))); // only before the last turn
        var same = FaroGame.Of(new[] { C(5), C(5, Suit.Hearts), C(5, Suit.Spades) }); Assert.Empty(same.Calls()); Assert.False(same.Takes(FaroBet.Call(Rank.Five, Rank.Five, Rank.Five, 1)));
        Assert.Equal(3, g.Calls().Count); Assert.Equal(6, FaroGame.Of(new[] { C(2), C(3), C(4) }).Calls().Count); Assert.Empty(new FaroGame(rng).Calls()); Assert.All(g.Calls(), c => Assert.True(g.Takes(FaroBet.Call(c.Bank, c.Players, c.Hock, 1))));
    }

    [Fact] public void The_cards_left_go_through_a_short_text_for_friends()
    {
        var rng = new SeededRng(4); var g = new FaroGame(rng); for (int t = 0; t < 26; t++) { var h = FaroGame.Read(g.Write()); Assert.Equal(g.Left, h.Left); Assert.Equal(g.Turns, h.Turns); Assert.Equal(g.Soda, h.Soda); Assert.DoesNotContain(' ', g.Write()); Assert.True(g.Write().Length < 17); if (t < 25) { var a = g.Deal(Array.Empty<FaroBet>(), new SeededRng(t)); var b = h.Deal(Array.Empty<FaroBet>(), new SeededRng(t)); Assert.Equal((a.Bank, a.Players, a.Hock), (b.Bank, b.Players, b.Hock)); } }
        Assert.Throws<FormatException>(() => FaroGame.Read("nonsense")); Assert.Throws<FormatException>(() => FaroGame.Read("7-52")); Assert.Equal(3, FaroGame.Read(FaroGame.Of(new[] { C(2), C(3), C(4) }).Write()).Left.Count); Assert.Throws<FormatException>(() => FaroGame.Read("3")); // two cards left is no state of the game
    }

    [Fact] public void Every_two_cards_come_equally_often()
    {
        var cards = Enumerable.Range(2, 5).Select(k => C(k)).ToArray(); var n = new int[7, 7]; var rng = new SeededRng(2); const int each = 5000; for (int i = 0; i < 20 * each; i++) { var r = FaroGame.Of(cards).Deal(Array.Empty<FaroBet>(), rng); n[(int)r.Bank.Rank, (int)r.Players.Rank]++; }
        double chi = 0; for (int a = 2; a < 7; a++) for (int b = 2; b < 7; b++) if (a == b) Assert.Equal(0, n[a, b]); else chi += Math.Pow(n[a, b] - each, 2) / each; Assert.InRange(chi, 3, 50); // 19 degrees of freedom
    }

    // ---- the house edge, counted over all cases with the rules themselves

    /// <summary>Every order in which two cards can come out of these; what is lost of a bet of 1, how often it is decided.</summary>
    private static (decimal lost, decimal decided, long win, long lose, long half, long all) Count(IReadOnlyList<Card> left, FaroBet bet)
    {
        long win = 0, lose = 0, half = 0, all = 0; for (int i = 0; i < left.Count; i++) for (int j = 0; j < left.Count; j++) if (i != j) { all++; switch (FaroGame.Returned(bet, left[i], left[j], null)) { case null: break; case 2: win++; break; case 0: lose++; break; case .5m: half++; break; default: throw new Exception("strange pay"); } }
        return ((lose + half * .5m - win) / all, (decimal)(win + lose + half) / all, win, lose, half, all);
    }
    /// <summary>n cards of rank 9 and others up to size.</summary>
    private static List<Card> Pile(int n, int size) => Enumerable.Range(0, n).Select(i => C(9, (Suit)i)).Concat(FaroGame.Deck.Where(c => c.Rank != Rank.Nine).Take(size - n)).ToList();

    [Fact] public void House_edge_of_a_card_bet_for_every_number_of_cards()
    {
        for (int size = 3; size <= 51; size += 2) for (int n = 1; n <= Math.Min(4, size); n++) if (size - n <= 48 /* no more other cards in the deck */) foreach (bool copper in new[] { false, true })
        {
            var c = Count(Pile(n, size), On(9, copper, 1)); decimal exact = n * (n - 1) / 2m / (size * (size - 1m)); Assert.Equal(c.win, c.lose); Assert.Equal(exact, c.lost); Assert.Equal(n > 1, c.lost > 0);
            if (!copper && size is 51 or 25 or 5 or 3) log.WriteLine($"{size} cards left, {n} of the rank: house edge {c.lost:P3} of the bet a turn, {c.lost / c.decided:P3} of a decided bet");
        }
        // published: wizardofodds.com/games/faro. Whole deck 192 win, 192 lose, 12 half of 2652: 0.23 %; two cards left of the rank among 49, 21, 3
        var whole = Count(FaroGame.Deck, On(9, false, 1)); Assert.Equal((192, 192, 12, 2652), (whole.win, whole.lose, whole.half, whole.all)); Assert.Equal(.002262m, whole.lost, 6); Assert.Equal(.0152m, whole.lost / whole.decided, 4);
        Assert.Equal(.000425m, Count(Pile(2, 49), On(9, false, 1)).lost, 6); Assert.Equal(.002381m, Count(Pile(2, 21), On(9, false, 1)).lost, 6); Assert.Equal(.166667m, Count(Pile(2, 3), On(9, false, 1)).lost, 6);
    }

    [Fact] public void House_edge_of_the_high_card_bet()
    {
        foreach (bool copper in new[] { false, true }) { var c = Count(FaroGame.Deck, FaroBet.High(1, copper)); Assert.Equal((1248, 1248, 156, 2652), (c.win, c.lose, c.half, c.all)); Assert.Equal(.029412m, c.lost, 6); }
        var soda = Count(FaroGame.Deck.Skip(1).ToList(), FaroBet.High(1)); log.WriteLine($"high card, whole deck {Count(FaroGame.Deck, FaroBet.High(1)).lost:P3}, first turn {soda.lost:P3}");
    }

    [Fact] public void House_edge_of_calling_the_turn()
    {
        decimal Edge(params Card[] three) { var g = FaroGame.Of(three); decimal worst = -9, best = 9; foreach (var c in g.Calls()) { decimal back = 0; int all = 0; for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (i != j) { all++; back += FaroGame.Returned(FaroBet.Call(c.Bank, c.Players, c.Hock, 1), three[i], three[j], three[3 - i - j])!.Value; } decimal e = 1 - back / all; worst = Math.Max(worst, e); best = Math.Min(best, e); } Assert.Equal(worst, best); return best; }
        Assert.Equal(1 / 6m, Edge(C(2), C(9), C(13)), 10); Assert.Equal(0, Edge(C(5), C(5, Suit.Hearts), C(13)), 10); // published 16.7 % at 4 to 1, and fair at 2 to 1 with a pair
    }

    /// <summary>Somebody who watches the case keeper knows exactly these cards are left and nothing about their order. In 1500 such piles no bet has more winning than losing orders.</summary>
    [Fact] public void No_bet_ever_favours_a_player_who_watches_the_case_keeper()
    {
        var rng = new SeededRng(21); for (int deck = 0; deck < 60; deck++)
        {
            var g = new FaroGame(rng); while (!g.Over)
            {
                if (rng.Next(0, 25) != 0 || g.LastTurn) { for (int k = 2; k <= 14; k++) if (g.LeftOf((Rank)k) > 0) { foreach (bool copper in new[] { false, true }) { var c = Count(g.Left, On(k, copper, 1)); Assert.Equal(c.win, c.lose); Assert.Equal(g.LeftOf((Rank)k) == 1, c.half == 0); } } foreach (bool copper in new[] { false, true }) { var c = Count(g.Left, FaroBet.High(1, copper)); Assert.Equal(c.win, c.lose); } }
                g.Deal(Array.Empty<FaroBet>(), rng);
            }
        }
    }

    /// <summary>A card of any rank and the high card bet every turn, against the sum of the exact edges.</summary>
    [Fact] public void Many_decks_come_near_the_exact_edge()
    {
        var rng = new SeededRng(12); decimal expected = 0, decided = 0, net = 0, high = 0, highNet = 0; const int decks = 12000; for (int d = 0; d < decks; d++)
        {
            var g = new FaroGame(rng); while (!g.Over)
            {
                int k = rng.Next(2, 15); while (g.LeftOf((Rank)k) == 0) k = rng.Next(2, 15); int n = g.LeftOf((Rank)k), size = g.Left.Count; expected += n * (n - 1) / 2m / (size * (size - 1m)); bool copper = rng.Next(0, 2) == 0; var r = g.Deal(new[] { On(k, copper, 1), FaroBet.High(1, copper) }, rng);
                if (r.Returned[0] is decimal back) { decided++; net += back - 1; } high++; highNet += r.Returned[1]!.Value - 1;
            }
        }
        log.WriteLine($"card bet over whole decks: lost {-net / decided:P3} of decided money, exact {expected / decided:P3}; high card {-highNet / high:P3}"); Assert.InRange(-net - expected, -4 * (decimal)Math.Sqrt((double)decided), 4 * (decimal)Math.Sqrt((double)decided)); Assert.InRange(-highNet / high, .0294m - .008m, .0294m + .008m);
    }
}
