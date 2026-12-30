using Casino.Core;
using Casino.Core.Poker;

namespace Casino.Extra;

/// <summary>Hands of Pai Gow Poker, from low to high.</summary>
public enum PaiRank { HighCard, Pair, TwoPair, ThreeOfAKind, Straight, Flush, FullHouse, FourOfAKind, StraightFlush, FiveAces }

/// <summary>A hand of two or five cards in a form that can be compared. The joker is an ace, or it completes a straight or a flush. A-2-3-4-5 is the second best straight.</summary>
public readonly record struct PaiValue(int Score) : IComparable<PaiValue>
{
    public PaiRank Rank => (PaiRank)(Score >> 20);
    /// <summary>The card that decides first (2 to 14). For straights see StraightTop.</summary>
    public int High => Score >> 16 & 15; public int Second => Score >> 12 & 15;
    /// <summary>The highest card of a straight; 5 for A-2-3-4-5.</summary>
    public int StraightTop => High == 15 ? 14 : High == 14 ? 5 : High;
    public int CompareTo(PaiValue o) => Score.CompareTo(o.Score);

    public static PaiValue Of(IReadOnlyList<Card> h)
    {
        if (h.Count != 2 && h.Count != 5) throw new ArgumentException("two or five cards"); Span<Card> c = stackalloc Card[5]; for (int i = 0; i < h.Count; i++) c[i] = h[i]; return Of(c[..h.Count]);
    }
    internal static PaiValue Of(ReadOnlySpan<Card> h)
    {
        Span<byte> count = stackalloc byte[15]; count.Clear(); int set = 0, first = -1; bool joker = false, suited = h.Length == 5;
        foreach (var c in h)
        {
            if (c.Rank == 0) { joker = true; continue; }
            int r = (int)c.Rank, s = (int)c.Suit; count[r]++; set |= 1 << r; if (first < 0) first = s; else if (s != first) suited = false;
        }
        if (h.Length == 5)
        {
            int distinct = 0; for (int r = 2; r <= 14; r++) if (count[r] > 0) distinct++;
            int top = distinct == (joker ? 4 : 5) ? Straight(set) : 0;
            if (suited && top > 0) return Make(PaiRank.StraightFlush, top << 16);
            if (suited) { if (joker) { int r = 14; while ((set & 1 << r) != 0) r--; set |= 1 << r; } return Make(PaiRank.Flush, Cards(set)); }
            if (top > 0) return Make(PaiRank.Straight, top << 16);
        }
        if (joker) count[14]++;
        // groups first (more of a kind before higher), then the single cards
        int score = 0, shift = 16, a = 0, b = 0; for (int n = 5; n >= 1; n--) for (int r = 14; r >= 2; r--) if (count[r] == n) { score |= r << shift; shift -= 4; if (a == 0) a = n; else if (b == 0) b = n; }
        var rank = a == 5 ? PaiRank.FiveAces : a == 4 ? PaiRank.FourOfAKind : a == 3 ? b == 2 ? PaiRank.FullHouse : PaiRank.ThreeOfAKind : a == 2 ? b == 2 ? PaiRank.TwoPair : PaiRank.Pair : PaiRank.HighCard;
        return Make(rank, score);
    }
    private static PaiValue Make(PaiRank r, int score) => new((int)r << 20 | score);
    private static int Cards(int set) { int s = 0, shift = 16; for (int r = 14; r >= 2; r--) if ((set & 1 << r) != 0) { s |= r << shift; shift -= 4; } return s; }
    /// <summary>The best straight these cards belong to (all of them must lie in it): 15 = ace high, 14 = ace to five, 13 = king high ... 0 = none.</summary>
    private static int Straight(int set)
    {
        if ((set & ~(31 << 10)) == 0) return 15; const int wheel = 1 << 14 | 1 << 2 | 1 << 3 | 1 << 4 | 1 << 5; if ((set & ~wheel) == 0) return 14;
        for (int top = 13; top >= 6; top--) if ((set & ~(31 << top - 4)) == 0) return top; return 0;
    }
}

/// <summary>Seven cards laid out: five for the high hand, two for the low hand.</summary>
public sealed record PaiHands(IReadOnlyList<Card> High, IReadOnlyList<Card> Low)
{
    public PaiValue HighValue { get; } = PaiValue.Of(High); public PaiValue LowValue { get; } = PaiValue.Of(Low);
    /// <summary>The high hand must beat the low hand.</summary>
    public bool Allowed => HighValue.CompareTo(LowValue) > 0;
}

public enum PaiState { Betting, Setting, Done }
public enum PaiEnd { Lost, Push, Won }

public sealed record PaiResult(PaiHands Player, PaiHands Dealer, bool HighWon, bool LowWon, decimal Staked, decimal Returned, decimal Commission)
{
    public PaiEnd End => HighWon && LowWon ? PaiEnd.Won : HighWon || LowWon ? PaiEnd.Push : PaiEnd.Lost; public decimal NetProfit => Returned - Staked;
}

/// <summary>
/// Pai Gow Poker against the house, which always holds the bank: 53 cards, both hands must win, equal hands ("copies") go to the house, a win pays 1 to 1 less 5 %.
/// Rules: wizardofodds.com/games/pai-gow-poker. The dealer's way to lay out the cards is the one of a big Las Vegas house written down at
/// wizardofodds.com/games/pai-gow-poker/house-way/mgm (both read 2026-12-29). The published edge for a player who does the same is 2.72 %.
/// </summary>
public sealed class PaiGowGame
{
    public const decimal Commission = .05m;
    /// <summary>The joker: a card without rank.</summary>
    public static readonly Card Joker = default; public static bool IsJoker(Card c) => c.Rank == 0;
    public PaiState State { get; private set; } public decimal Bet { get; private set; }
    public IReadOnlyList<Card> Player { get; private set; } = Array.Empty<Card>(); public IReadOnlyList<Card> Dealer { get; private set; } = Array.Empty<Card>();
    public decimal TotalWagered => Bet;

    public static Card[] NewDeck() { var d = new Card[53]; for (int i = 0; i < 52; i++) d[i] = new Card((Rank)(i / 4 + 2), (Suit)(i % 4)); d[52] = Joker; return d; }

    /// <summary>Fourteen of the 53 cards, drawn one after the other.</summary>
    public void Deal(decimal bet, IRng rng)
    {
        if (State == PaiState.Setting) throw new InvalidOperationException("The hand is not over"); if (bet <= 0) throw new ArgumentOutOfRangeException(nameof(bet));
        var d = NewDeck(); for (int i = 0; i < 14; i++) { int k = rng.Next(i, 53); (d[i], d[k]) = (d[k], d[i]); }
        Player = Sort(d[..7]); Dealer = Sort(d[7..14]); Bet = bet; State = PaiState.Setting;
    }
    /// <summary>High cards first, the joker in front.</summary>
    public static Card[] Sort(IEnumerable<Card> cards) => cards.OrderByDescending(c => IsJoker(c) ? 15 : (int)c.Rank).ThenBy(c => c.Suit).ToArray();

    public PaiResult Set(IReadOnlyList<Card> low)
    {
        if (State != PaiState.Setting) throw new InvalidOperationException("No hand to set"); var mine = Split(Player, low); if (!mine.Allowed) throw new InvalidOperationException("The high hand must beat the low hand");
        State = PaiState.Done; return Settle(mine, HouseWay(Dealer), Bet);
    }
    /// <summary>The two cards of the low hand taken out of the seven.</summary>
    public static PaiHands Split(IReadOnlyList<Card> seven, IReadOnlyList<Card> low)
    {
        if (seven.Count != 7 || low.Count != 2 || low[0] == low[1] || !low.All(seven.Contains)) throw new ArgumentException("two of the seven cards"); return new PaiHands(seven.Where(c => !low.Contains(c)).ToArray(), low);
    }
    public static PaiResult Settle(PaiHands you, PaiHands dealer, decimal bet)
    {
        bool h = you.HighValue.CompareTo(dealer.HighValue) > 0, l = you.LowValue.CompareTo(dealer.LowValue) > 0; decimal fee = h && l ? bet * Commission : 0;
        return new PaiResult(you, dealer, h, l, bet, h && l ? bet * 2 - fee : h || l ? bet : 0, fee);
    }

    /// <summary>How the house lays out seven cards. "Front" is the low hand, "back" the high hand.</summary>
    public static PaiHands HouseWay(IReadOnlyList<Card> seven)
    {
        if (seven.Count != 7) throw new ArgumentException("seven cards"); Span<Card> all = stackalloc Card[7]; for (int i = 0; i < 7; i++) all[i] = seven[i]; Span<int> hi = stackalloc int[21], lo = stackalloc int[21];
        Span<Card> back = stackalloc Card[5], front = stackalloc Card[2]; int k = 0; Span<byte> n = stackalloc byte[15]; n.Clear(); foreach (var c in all) n[IsJoker(c) ? 14 : (int)c.Rank]++;
        for (int i = 0; i < 7; i++) for (int j = i + 1; j < 7; j++, k++) { int q = 0; for (int m = 0; m < 7; m++) if (m != i && m != j) back[q++] = all[m]; front[0] = all[i]; front[1] = all[j]; hi[k] = PaiValue.Of(back).Score; lo[k] = PaiValue.Of(front).Score; }
        int best = Choose(hi, lo, n); k = 0; for (int i = 0; i < 7; i++) for (int j = i + 1; j < 7; j++) if (k++ == best) return Split(seven, new[] { seven[i], seven[j] }); throw new InvalidOperationException();
    }

    private static int Choose(ReadOnlySpan<int> hi, ReadOnlySpan<int> lo, ReadOnlySpan<byte> n)
    {
        int four = 0, three = 0, three2 = 0, p1 = 0, p2 = 0, p3 = 0, s1 = 0, s2 = 0; for (int r = 14; r >= 2; r--) if (n[r] >= 4) four = r; else if (n[r] == 3) { if (three == 0) three = r; else three2 = r; } else if (n[r] == 2) { if (p1 == 0) p1 = r; else if (p2 == 0) p2 = r; else p3 = r; } else if (n[r] == 1) { if (s1 == 0) s1 = r; else if (s2 == 0) s2 = r; }
        if (n[14] == 5) return Front(hi, lo, Two(p1 == 13 ? 13 : 14)); // five aces: only a pair of kings in front keeps them together
        if (four > 0)
        {
            if (four == 14) return Front(hi, lo, Two(p1 == 13 ? 13 : 14)); int other = Math.Max(three, p1); if (other > 0) return Front(hi, lo, Two(other));
            bool keep = four <= 6 || four <= 10 && s1 == 14; return Front(hi, lo, keep ? One(s1, s2) : Two(four));
        }
        if (three2 > 0) return Front(hi, lo, Two(three)); // two threes: a pair of the higher one in front
        if (three > 0 && p1 > 0) return Front(hi, lo, p2 == 0 && p1 == 2 && s1 == 14 && s2 == 13 ? One(14, 13) : Two(p1));
        int made = Made(hi, lo, 0), madePair = Made(hi, lo, 1 << 20);
        if (three > 0) return madePair >= 0 ? madePair : made >= 0 ? made : Front(hi, lo, three == 14 ? One(14, s1) : One(s1, s2));
        if (p3 > 0) return Front(hi, lo, Two(p1));
        if (p2 > 0)
        {
            if (p1 <= 6) return s1 == 14 || made < 0 ? Front(hi, lo, One(s1, s2)) : made; // two low pairs stay together
            bool keep = s1 == 14 && p2 <= 10 && !(p1 >= 11 && p2 >= 7); return Front(hi, lo, keep ? One(s1, s2) : Two(p2));
        }
        if (p1 > 0)
        {
            if (madePair >= 0) return madePair; if (made < 0) return Front(hi, lo, One(s1, s2));
            if (s1 == 14 && p1 >= 10) { int ace = Made(hi, lo, 14 << 16); return ace >= 0 ? ace : Front(hi, lo, One(s1, s2)); } return made;
        }
        if (made >= 0) return made; int third = 0; for (int r = s2 - 1; r >= 2 && third == 0; r--) if (n[r] == 1) third = r; return Front(hi, lo, One(s2, third));
    }
    private static int Two(int r) => 1 << 20 | r << 16; private static int One(int a, int b) => a << 16 | b << 12;
    /// <summary>The layout with exactly this front and the best back.</summary>
    private static int Front(ReadOnlySpan<int> hi, ReadOnlySpan<int> lo, int front) { int at = -1; for (int i = 0; i < 21; i++) if (lo[i] == front && (at < 0 || hi[i] > hi[at])) at = i; return at >= 0 ? at : throw new InvalidOperationException("no such front hand"); }
    /// <summary>The layout with a straight or better in the back and the best front, at least this good; -1 = there is none.</summary>
    private static int Made(ReadOnlySpan<int> hi, ReadOnlySpan<int> lo, int least) { int at = -1; for (int i = 0; i < 21; i++) { int c = hi[i] >> 20; if (c != 4 && c != 5 && c != 8 || lo[i] < least || lo[i] >= hi[i]) continue; if (at < 0 || lo[i] > lo[at] || lo[i] == lo[at] && hi[i] > hi[at]) at = i; } return at; }
}
