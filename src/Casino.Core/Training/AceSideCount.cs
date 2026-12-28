using Casino.Core.Poker;

namespace Casino.Core.Training;

/// <summary>How ace-rich the undealt shoe is relative to a normal distribution, judged from a side count.</summary>
public enum AceRichness { Poor, Neutral, Rich }

/// <summary>
/// The ace side count — a real advanced technique kept alongside the main count (chiefly for the
/// ace-neutral / level-2 systems, where the ace carries no running-count tag). A shoe holds four aces per
/// deck; a counter tracks how many have actually appeared and compares that to how many "should" have by
/// the current depth. Fewer aces dealt than expected means the aces are still to come — the shoe is
/// ace-rich, which favours the player (more blackjacks, paid 3:2). This is pure, deterministic arithmetic,
/// gated by tests, so the trainer's ace-side-count drills grade against a fixed correct answer.
/// </summary>
public static class AceSideCount
{
    /// <summary>Aces in one full <paramref name="deckCount"/>-deck shoe (four per deck).</summary>
    public static int TotalAces(int deckCount)
    {
        if (deckCount < 1) throw new ArgumentOutOfRangeException(nameof(deckCount));
        return 4 * deckCount;
    }

    /// <summary>How many aces a *normal* shoe would have shown after <paramref name="cardsSeen"/> cards:
    /// four aces per 52 cards dealt (exact, fractional — round for display).</summary>
    public static double ExpectedAcesSeen(int cardsSeen)
    {
        if (cardsSeen < 0) throw new ArgumentOutOfRangeException(nameof(cardsSeen));
        return 4.0 * cardsSeen / 52.0;
    }

    /// <summary>Aces still in the shoe: the total minus those already seen (never negative).</summary>
    public static int AcesRemaining(int deckCount, int acesSeen)
    {
        if (acesSeen < 0) throw new ArgumentOutOfRangeException(nameof(acesSeen));
        return Math.Max(0, TotalAces(deckCount) - acesSeen);
    }

    /// <summary>The ace surplus per remaining deck: how many *more* aces than normal are still undealt,
    /// spread over the decks left. Positive = ace-rich (favourable), negative = ace-poor. Undefined with no
    /// decks remaining, which returns 0.</summary>
    public static double SurplusPerRemainingDeck(int deckCount, int cardsSeen, int acesSeen)
    {
        double decksRemaining = CountMath.DecksRemaining(deckCount, cardsSeen);
        if (decksRemaining <= 0) return 0;
        // Aces expected to remain if the shoe were perfectly average vs. how many actually remain.
        double expectedRemaining = ExpectedAcesRemaining(deckCount, cardsSeen);
        double actualRemaining = AcesRemaining(deckCount, acesSeen);
        return (actualRemaining - expectedRemaining) / decksRemaining;
    }

    /// <summary>Aces a normal shoe would still hold at this depth (four per remaining deck).</summary>
    public static double ExpectedAcesRemaining(int deckCount, int cardsSeen) =>
        4.0 * CountMath.DecksRemaining(deckCount, cardsSeen);

    /// <summary>Read the side count into a rich / neutral / poor verdict. The threshold is half an extra ace
    /// per remaining deck either way — the point at which the betting adjustment a side-counter makes is
    /// worth a whole unit of true count.</summary>
    public static AceRichness Assess(int deckCount, int cardsSeen, int acesSeen)
    {
        double perDeck = SurplusPerRemainingDeck(deckCount, cardsSeen, acesSeen);
        if (perDeck >= 0.5) return AceRichness.Rich;
        if (perDeck <= -0.5) return AceRichness.Poor;
        return AceRichness.Neutral;
    }

    /// <summary>Count the aces in a dealt sequence — the number the side-counter should be holding.</summary>
    public static int AcesIn(IEnumerable<Card> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);
        return cards.Count(c => c.Rank == Rank.Ace);
    }
}
