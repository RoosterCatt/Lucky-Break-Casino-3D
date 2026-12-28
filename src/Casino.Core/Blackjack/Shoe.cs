using Casino.Core.Poker;

namespace Casino.Core.Blackjack;

/// <summary>
/// A blackjack shoe of <c>DeckCount × 52</c> cards, dealt off the top. Shuffling is the same
/// unbiased Fisher–Yates as the poker <see cref="Deck"/>, driven by the injected <see cref="IRng"/>,
/// so a <see cref="SeededRng"/> makes a whole session reproducible. The shoe never news-up its own
/// randomness. <see cref="NeedsReshuffle"/> models the cut card: a multi-deck shoe plays down to
/// ~25% penetration then reshuffles before the next round; a single deck reshuffles every round.
/// </summary>
public sealed class Shoe
{
    private readonly List<Card> _cards;
    private readonly int _reshuffleThreshold;
    private int _next;
    private bool _hasBeenShuffled;
    private bool _stacked;

    public Shoe(int deckCount, int reshuffleThreshold)
    {
        if (deckCount < 1) throw new ArgumentOutOfRangeException(nameof(deckCount));
        DeckCount = deckCount;
        _reshuffleThreshold = reshuffleThreshold;
        _cards = new List<Card>(deckCount * 52);
        Rebuild();
    }

    public int DeckCount { get; }

    /// <summary>Cards not yet dealt.</summary>
    public int Remaining => _cards.Count - _next;

    /// <summary>True when the shoe has passed its cut card and should be reshuffled before the next
    /// round (never mid-round). A single deck's threshold is effectively "always".</summary>
    public bool NeedsReshuffle => Remaining <= _reshuffleThreshold;

    /// <summary>Whether the caller should reshuffle before starting a new round: the very first use,
    /// or once the cut card is passed. A test-stacked shoe suppresses this until it is next shuffled.</summary>
    public bool ShouldShuffleForNewRound => !_stacked && (!_hasBeenShuffled || NeedsReshuffle);

    private void Rebuild()
    {
        _cards.Clear();
        for (int d = 0; d < DeckCount; d++)
            foreach (Suit suit in Enum.GetValues<Suit>())
                foreach (Rank rank in Enum.GetValues<Rank>())
                    _cards.Add(new Card(rank, suit));
        _next = 0;
    }

    /// <summary>Rebuild the full shoe and shuffle it with an unbiased Fisher–Yates.</summary>
    public void Shuffle(IRng rng)
    {
        Rebuild();
        for (int i = _cards.Count - 1; i > 0; i--)
        {
            int j = rng.Next(0, i + 1);
            (_cards[i], _cards[j]) = (_cards[j], _cards[i]);
        }
        _next = 0;
        _hasBeenShuffled = true;
        _stacked = false;
    }

    /// <summary>Test-only: stack an exact sequence of cards to be dealt next (in the given order),
    /// backed by a fresh ordered shoe so a scripted round never runs dry. Suppresses the next
    /// auto-reshuffle so <see cref="ShouldShuffleForNewRound"/> leaves the stack intact.</summary>
    internal void StackForTest(params Card[] topCards)
    {
        Rebuild();
        _cards.InsertRange(0, topCards);
        _next = 0;
        _hasBeenShuffled = true;
        _stacked = true;
    }

    /// <summary>Deal one card off the top.</summary>
    public Card Deal()
    {
        if (Remaining <= 0)
            throw new InvalidOperationException("The shoe is out of cards.");
        return _cards[_next++];
    }
}
