using Casino.Core.Poker;

namespace Casino.Core.Training.Live;

/// <summary>An immutable read-out of the live count at one moment, so the UI can bind a value and the coach
/// can pin a quiz's correct answer to the exact state the card landed on.</summary>
public readonly record struct CountSnapshot(
    int CardsSeen,
    int HandsSeen,
    double RunningCount,
    double DecksRemaining,
    double TrueCount,
    int TrueCountRounded);

/// <summary>
/// The pure spine of the live feed: a running count maintained one card at a time as an external source
/// (a webcam recogniser, or manual entry) reports the cards a real dealer puts on the table. It reuses the
/// same <see cref="CountMath"/> the graded drills are built on, so a live count is arithmetically identical
/// to a drill count — this class only adds the incremental, correctable bookkeeping a live stream needs.
///
/// Deliberately free of threading, events and devices: the host connects a sensor's card events to
/// <see cref="Observe(ObservedCard)"/>. That keeps the counting logic unit-testable and lets the camera be
/// built and swapped in without touching it.
/// </summary>
public sealed class LiveCountSession
{
    private readonly List<Rank> _seen = new();
    private double _delta;          // running sum of tags since the shoe started
    private int _handsSeen;         // completed hands (quiz breakpoints)
    private int _cardsThisHand;

    /// <param name="system">The count system in force (Hi-Lo, KO, …).</param>
    /// <param name="deckCount">Shoe size in decks (sets the KO initial running count and the true-count divisor).</param>
    public LiveCountSession(CountSystem system, int deckCount)
    {
        ArgumentNullException.ThrowIfNull(system);
        if (deckCount < 1) throw new ArgumentOutOfRangeException(nameof(deckCount));
        System = system;
        DeckCount = deckCount;
    }

    /// <summary>The count system being tracked.</summary>
    public CountSystem System { get; }

    /// <summary>The shoe size in decks.</summary>
    public int DeckCount { get; }

    /// <summary>Cards observed so far this shoe.</summary>
    public int CardsSeen => _seen.Count;

    /// <summary>Completed hands so far this shoe.</summary>
    public int HandsSeen => _handsSeen;

    /// <summary>Cards observed in the current (not-yet-ended) hand.</summary>
    public int CardsThisHand => _cardsThisHand;

    /// <summary>The observed ranks in order (for review and undo).</summary>
    public IReadOnlyList<Rank> Seen => _seen;

    /// <summary>The running count: the system's initial running count plus every tag seen this shoe.</summary>
    public double RunningCount => System.InitialRunningCount(DeckCount) + _delta;

    /// <summary>Decks left in the shoe (exact, fractional), clamped at 0.</summary>
    public double DecksRemaining => CountMath.DecksRemaining(DeckCount, CardsSeen);

    /// <summary>The raw true count (running ÷ decks remaining).</summary>
    public double TrueCount => CountMath.TrueCount(RunningCount, DecksRemaining);

    /// <summary>The true count rounded to the integer a player would call.</summary>
    public int TrueCountRounded => CountMath.TrueCountRounded(RunningCount, DecksRemaining);

    /// <summary>True once more cards have been seen than a shoe of this size holds — a hint the feed
    /// double-counted or the shoe was reshuffled without a <see cref="NewShoe"/>.</summary>
    public bool IsOverDealt => CardsSeen > DeckCount * 52;

    /// <summary>Feed one observed card (its rank is all that matters) and return the new state.</summary>
    public CountSnapshot Observe(Rank rank)
    {
        _seen.Add(rank);
        _delta += System.TagFor(rank);
        _cardsThisHand++;
        return Snapshot();
    }

    /// <summary>Feed one observed card.</summary>
    public CountSnapshot Observe(Card card) => Observe(card.Rank);

    /// <summary>Feed a sensor observation.</summary>
    public CountSnapshot Observe(ObservedCard card) => Observe(card.Rank);

    /// <summary>
    /// Undo the most recent observed card — the misread-correction path a live feed must have. Restores the
    /// running count exactly (tags are reversible) and steps the current-hand counter back. Returns
    /// <see langword="false"/> if there was nothing to undo.
    /// </summary>
    public bool Undo()
    {
        if (_seen.Count == 0) return false;
        var last = _seen[^1];
        _seen.RemoveAt(_seen.Count - 1);
        _delta -= System.TagFor(last);
        if (_cardsThisHand > 0) _cardsThisHand--;
        return true;
    }

    /// <summary>Mark the end of a hand — the natural point to pop a quiz. Does not change the count.</summary>
    public void EndHand()
    {
        _handsSeen++;
        _cardsThisHand = 0;
    }

    /// <summary>Reset for a fresh shoe: back to the system's initial running count, no cards or hands seen.</summary>
    public void NewShoe()
    {
        _seen.Clear();
        _delta = 0;
        _handsSeen = 0;
        _cardsThisHand = 0;
    }

    /// <summary>Capture the current state.</summary>
    public CountSnapshot Snapshot() => new(
        CardsSeen, _handsSeen, RunningCount, DecksRemaining, TrueCount, TrueCountRounded);
}
