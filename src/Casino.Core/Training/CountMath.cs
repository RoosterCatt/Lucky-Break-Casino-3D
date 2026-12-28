using Casino.Core.Poker;

namespace Casino.Core.Training;

/// <summary>
/// The exact, deterministic count arithmetic every drill is graded against: the running count over a card
/// sequence, decks-remaining estimation, and the true-count conversion. Pure and side-effect free — given
/// the same cards it always returns the same numbers, so a drill's "correct answer" is never in doubt.
/// </summary>
public static class CountMath
{
    /// <summary>The sum of a system's tags over a card sequence (the change to the running count from a
    /// zero start). Balanced systems teach the running count from 0; this is that number.</summary>
    public static double RunningDelta(CountSystem system, IEnumerable<Card> cards)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(cards);
        double sum = 0;
        foreach (var card in cards) sum += system.TagFor(card);
        return sum;
    }

    /// <summary>
    /// The running count after seeing <paramref name="cards"/> in a <paramref name="deckCount"/>-deck shoe:
    /// the system's Initial Running Count plus the tag sum. For balanced systems the IRC is 0, so this is
    /// just the tag sum; for KO it starts at 4 − 4×decks.
    /// </summary>
    public static double RunningCount(CountSystem system, int deckCount, IEnumerable<Card> cards)
    {
        ArgumentNullException.ThrowIfNull(system);
        return system.InitialRunningCount(deckCount) + RunningDelta(system, cards);
    }

    /// <summary>Decks remaining after <paramref name="cardsSeen"/> cards of a <paramref name="deckCount"/>-deck
    /// shoe have been dealt (exact, fractional).</summary>
    public static double DecksRemaining(int deckCount, int cardsSeen)
    {
        if (deckCount < 1) throw new ArgumentOutOfRangeException(nameof(deckCount));
        if (cardsSeen < 0) throw new ArgumentOutOfRangeException(nameof(cardsSeen));
        double remaining = (deckCount * 52 - cardsSeen) / 52.0;
        return remaining < 0 ? 0 : remaining;
    }

    /// <summary>
    /// The true count: running count divided by the decks remaining. Undefined when no decks remain, so a
    /// non-positive <paramref name="decksRemaining"/> returns 0. This is the raw value; use
    /// <see cref="TrueCountRounded"/> for the integer a player would call.
    /// </summary>
    public static double TrueCount(double runningCount, double decksRemaining) =>
        decksRemaining <= 0 ? 0 : runningCount / decksRemaining;

    /// <summary>The true count rounded to the nearest integer (round half away from zero — the common
    /// "eyeball it" convention, e.g. 1.75 → 2, −1.5 → −2).</summary>
    public static int TrueCountRounded(double runningCount, double decksRemaining) =>
        (int)Math.Round(TrueCount(runningCount, decksRemaining), MidpointRounding.AwayFromZero);

    /// <summary>Convenience: the true count straight from the raw ingredients of a
    /// <paramref name="deckCount"/>-deck shoe with <paramref name="cardsSeen"/> cards gone.</summary>
    public static double TrueCount(CountSystem system, int deckCount, int cardsSeen, IEnumerable<Card> cards) =>
        TrueCount(RunningCount(system, deckCount, cards), DecksRemaining(deckCount, cardsSeen));
}
