namespace Casino.Core.Poker;

/// <summary>The nine poker hand categories, ordered weakest to strongest so the enum value
/// is itself the primary comparison key. (Royal flush is just the top straight flush.)</summary>
public enum HandCategory
{
    HighCard = 0,
    OnePair = 1,
    TwoPair = 2,
    ThreeOfAKind = 3,
    Straight = 4,
    Flush = 5,
    FullHouse = 6,
    FourOfAKind = 7,
    StraightFlush = 8
}

/// <summary>
/// The strength of a poker hand: its <see cref="Category"/> plus an ordered list of
/// tiebreak ranks (most significant first) that settle two hands of the same category.
/// Directly comparable — a larger <see cref="HandValue"/> is the stronger hand, and equal
/// values are a genuine tie (a split pot). Tiebreak ranks use the same 2..14 scale as
/// <see cref="Rank"/> (Ace = 14; the wheel straight reports its high card as 5).
/// </summary>
public readonly struct HandValue : IComparable<HandValue>, IEquatable<HandValue>
{
    public HandCategory Category { get; }

    /// <summary>Tiebreak ranks, most significant first. Its meaning depends on the category
    /// (e.g. quad rank then kicker for four of a kind; five descending ranks for a flush).</summary>
    public IReadOnlyList<int> Tiebreak { get; }

    public HandValue(HandCategory category, IReadOnlyList<int> tiebreak)
    {
        Category = category;
        Tiebreak = tiebreak;
    }

    public int CompareTo(HandValue other)
    {
        if (Category != other.Category)
            return Category.CompareTo(other.Category);
        int n = Math.Max(Tiebreak.Count, other.Tiebreak.Count);
        for (int i = 0; i < n; i++)
        {
            int a = i < Tiebreak.Count ? Tiebreak[i] : 0;
            int b = i < other.Tiebreak.Count ? other.Tiebreak[i] : 0;
            if (a != b) return a.CompareTo(b);
        }
        return 0;
    }

    public bool Equals(HandValue other) => CompareTo(other) == 0;
    public override bool Equals(object? obj) => obj is HandValue v && Equals(v);
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Category);
        foreach (int t in Tiebreak) hash.Add(t);
        return hash.ToHashCode();
    }

    public static bool operator >(HandValue a, HandValue b) => a.CompareTo(b) > 0;
    public static bool operator <(HandValue a, HandValue b) => a.CompareTo(b) < 0;
    public static bool operator >=(HandValue a, HandValue b) => a.CompareTo(b) >= 0;
    public static bool operator <=(HandValue a, HandValue b) => a.CompareTo(b) <= 0;
    public static bool operator ==(HandValue a, HandValue b) => a.CompareTo(b) == 0;
    public static bool operator !=(HandValue a, HandValue b) => a.CompareTo(b) != 0;

    public override string ToString() =>
        $"{Category} [{string.Join(",", Tiebreak)}]";
}

/// <summary>
/// Evaluates the strongest five-card poker hand out of five, six, or seven cards and
/// yields a comparable <see cref="HandValue"/>. The public entry enumerates every
/// five-card subset over a fast, self-contained five-card core, so the "best five of
/// seven" (hole cards + board) is unambiguously correct — including the wheel straight,
/// straight-flush precedence, and exact kicker tie-breaking.
/// </summary>
public static class HandEvaluator
{
    /// <summary>The best five-card <see cref="HandValue"/> obtainable from the given cards
    /// (5, 6 or 7 of them). Throws if fewer than five are supplied.</summary>
    public static HandValue Evaluate(IReadOnlyList<Card> cards)
    {
        if (cards.Count < 5)
            throw new ArgumentException("Need at least five cards to evaluate a poker hand.", nameof(cards));
        if (cards.Count == 5)
            return EvaluateFive(cards);

        HandValue best = default;
        bool have = false;
        var combo = new Card[5];
        // Enumerate every 5-card subset of the (<=7) cards and keep the strongest.
        int n = cards.Count;
        for (int a = 0; a < n - 4; a++)
        for (int b = a + 1; b < n - 3; b++)
        for (int c = b + 1; c < n - 2; c++)
        for (int d = c + 1; d < n - 1; d++)
        for (int e = d + 1; e < n; e++)
        {
            combo[0] = cards[a]; combo[1] = cards[b]; combo[2] = cards[c];
            combo[3] = cards[d]; combo[4] = cards[e];
            HandValue v = EvaluateFive(combo);
            if (!have || v > best) { best = v; have = true; }
        }
        return best;
    }

    /// <summary>Evaluate exactly five cards.</summary>
    private static HandValue EvaluateFive(IReadOnlyList<Card> five)
    {
        // Rank counts (index by 2..14) and the suit of every card.
        Span<int> counts = stackalloc int[15];
        Span<int> suitCounts = stackalloc int[4];
        for (int i = 0; i < 5; i++)
        {
            counts[(int)five[i].Rank]++;
            suitCounts[(int)five[i].Suit]++;
        }

        bool isFlush = false;
        for (int s = 0; s < 4; s++) if (suitCounts[s] == 5) { isFlush = true; break; }

        // Straight detection over the distinct ranks present, high card of the run returned
        // (0 = no straight). Ace plays low for the wheel A-2-3-4-5 (high card 5).
        int straightHigh = StraightHigh(counts);

        if (straightHigh > 0 && isFlush)
            return new HandValue(HandCategory.StraightFlush, new[] { straightHigh });

        // Determine group shape.
        int quad = 0, trips = 0;
        // pairs and singles collected high-to-low
        var pairs = new List<int>();
        var singles = new List<int>();
        for (int r = 14; r >= 2; r--)
        {
            switch (counts[r])
            {
                case 4: quad = r; break;
                case 3: trips = r; break;
                case 2: pairs.Add(r); break;
                case 1: singles.Add(r); break;
            }
        }

        if (quad > 0)
        {
            int kicker = HighestExcept(counts, quad);
            return new HandValue(HandCategory.FourOfAKind, new[] { quad, kicker });
        }

        if (trips > 0 && pairs.Count > 0)
            return new HandValue(HandCategory.FullHouse, new[] { trips, pairs[0] });

        if (isFlush)
            return new HandValue(HandCategory.Flush, DescendingRanks(counts));

        if (straightHigh > 0)
            return new HandValue(HandCategory.Straight, new[] { straightHigh });

        if (trips > 0)
        {
            var tb = new List<int> { trips };
            tb.AddRange(singles); // two kickers, already high-to-low
            return new HandValue(HandCategory.ThreeOfAKind, tb);
        }

        if (pairs.Count >= 2)
        {
            int kicker = singles.Count > 0 ? singles[0] : 0;
            return new HandValue(HandCategory.TwoPair, new[] { pairs[0], pairs[1], kicker });
        }

        if (pairs.Count == 1)
        {
            var tb = new List<int> { pairs[0] };
            tb.AddRange(singles); // three kickers high-to-low
            return new HandValue(HandCategory.OnePair, tb);
        }

        return new HandValue(HandCategory.HighCard, DescendingRanks(counts));
    }

    /// <summary>High card of the best straight present in the rank-count map, or 0 if none.
    /// Handles the wheel (A-2-3-4-5) by reporting a high of 5.</summary>
    private static int StraightHigh(ReadOnlySpan<int> counts)
    {
        // Normal straights: five consecutive ranks all present, checked from the top.
        for (int high = 14; high >= 6; high--)
        {
            bool run = true;
            for (int r = high; r > high - 5; r--) if (counts[r] == 0) { run = false; break; }
            if (run) return high;
        }
        // Wheel: A-2-3-4-5 (Ace counts as low). High card is the 5.
        if (counts[14] > 0 && counts[2] > 0 && counts[3] > 0 && counts[4] > 0 && counts[5] > 0)
            return 5;
        return 0;
    }

    /// <summary>The highest rank present that isn't <paramref name="except"/>.</summary>
    private static int HighestExcept(ReadOnlySpan<int> counts, int except)
    {
        for (int r = 14; r >= 2; r--) if (r != except && counts[r] > 0) return r;
        return 0;
    }

    /// <summary>All present ranks, each repeated by its count, high-to-low — the tiebreak list
    /// for flushes and high-card hands (five entries for a 5-card hand).</summary>
    private static int[] DescendingRanks(ReadOnlySpan<int> counts)
    {
        var list = new List<int>(5);
        for (int r = 14; r >= 2; r--)
            for (int c = 0; c < counts[r]; c++) list.Add(r);
        return list.ToArray();
    }
}
