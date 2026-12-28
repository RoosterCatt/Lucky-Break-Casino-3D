namespace Casino.Core.Poker;

/// <summary>
/// A standard 52-card deck that deals off the top. Shuffling is an unbiased
/// Fisher–Yates driven by the injected <see cref="IRng"/>, so a <see cref="SeededRng"/>
/// makes a deal fully reproducible in tests and a <see cref="SecureRng"/> makes it fair
/// in play. The deck never news-up its own randomness.
/// </summary>
public sealed class Deck
{
    private readonly List<Card> _cards = new(52);
    private int _next; // index of the next card to deal

    /// <summary>Builds an ordered 52-card deck (unshuffled). Call <see cref="Shuffle"/> first.</summary>
    public Deck()
    {
        Reset();
    }

    /// <summary>Cards not yet dealt.</summary>
    public int Remaining => _cards.Count - _next;

    /// <summary>Rebuild the full ordered deck and rewind the deal pointer.</summary>
    public void Reset()
    {
        _cards.Clear();
        foreach (Suit suit in Enum.GetValues<Suit>())
            foreach (Rank rank in Enum.GetValues<Rank>())
                _cards.Add(new Card(rank, suit));
        _next = 0;
    }

    /// <summary>Unbiased Fisher–Yates shuffle over the whole deck, then rewind to the top.</summary>
    public void Shuffle(IRng rng)
    {
        for (int i = _cards.Count - 1; i > 0; i--)
        {
            int j = rng.Next(0, i + 1);
            (_cards[i], _cards[j]) = (_cards[j], _cards[i]);
        }
        _next = 0;
    }

    /// <summary>Deal one card off the top.</summary>
    public Card Deal()
    {
        if (Remaining <= 0)
            throw new InvalidOperationException("The deck is out of cards.");
        return _cards[_next++];
    }

    /// <summary>Deal <paramref name="count"/> cards off the top.</summary>
    public IReadOnlyList<Card> Deal(int count)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        var dealt = new List<Card>(count);
        for (int i = 0; i < count; i++) dealt.Add(Deal());
        return dealt;
    }

    /// <summary>Burn one card (deal it into the muck, discarding it) — the casino ritual
    /// before the flop, turn and river. Purely cosmetic here but keeps deal counts honest.</summary>
    public void Burn() => Deal();
}
