using Casino.Core.Blackjack;
using Casino.Core.Poker;

namespace Casino.Core.Training;

/// <summary>One dealt card of a counting drill with every answer the trainer might quiz at that point,
/// precomputed so grading is a lookup, never a live recount. <see cref="CardsSeen"/> is 1-based (this card
/// included); <see cref="RunningCount"/> includes the system's Initial Running Count (so KO starts negative).</summary>
public readonly record struct CountStep(
    int Index,
    Card Card,
    double Tag,
    int CardsSeen,
    double RunningCount,
    double DecksRemaining,
    double TrueCount);

/// <summary>A generated counting drill: the system, the shoe size, and the recorded step-by-step answers.
/// A "checkpoint" is simply a chosen step index — every step already carries its correct running/true
/// count, so the UI can quiz at any point and the <see cref="Grader"/> compares to the recorded value.</summary>
public sealed record CountDrill(CountSystem System, int DeckCount, IReadOnlyList<CountStep> Steps)
{
    /// <summary>The final dealt step (the whole-shoe or end-of-penetration answer).</summary>
    public CountStep Last => Steps[^1];

    /// <summary>The running count after the last dealt card.</summary>
    public double FinalRunningCount => Last.RunningCount;

    /// <summary>The true count after the last dealt card, rounded to the integer a player would call.</summary>
    public int FinalTrueCountRounded => CountMath.TrueCountRounded(Last.RunningCount, Last.DecksRemaining);
}

/// <summary>One tag-recognition prompt: a single card and its correct point tag under the chosen system.</summary>
public readonly record struct TagPrompt(Card Card, double Tag);

/// <summary>
/// Builds the deterministic card sequences the drills are graded against. It deals off the reused
/// blackjack <see cref="Shoe"/> (a fresh unbiased shuffle from the injected <see cref="IRng"/>) and records
/// the correct running and true count at every index, so a <see cref="SeededRng"/> makes any drill exactly
/// reproducible — the same seed always yields the same cards and the same answers.
/// </summary>
public static class DrillGenerator
{
    /// <summary>Deal <paramref name="cardCount"/> cards off a freshly shuffled <paramref name="deckCount"/>-deck
    /// shoe and record the running/true count at each step. Throws if more cards are requested than the shoe
    /// holds.</summary>
    public static CountDrill RunningCountDrill(CountSystem system, int deckCount, int cardCount, IRng rng)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(rng);
        if (deckCount < 1) throw new ArgumentOutOfRangeException(nameof(deckCount));
        if (cardCount < 1 || cardCount > deckCount * 52)
            throw new ArgumentOutOfRangeException(nameof(cardCount));

        var shoe = new Shoe(deckCount, 0);
        shoe.Shuffle(rng);

        var steps = new List<CountStep>(cardCount);
        double running = system.InitialRunningCount(deckCount);
        for (int i = 0; i < cardCount; i++)
        {
            var card = shoe.Deal();
            double tag = system.TagFor(card);
            running += tag;
            int cardsSeen = i + 1;
            double decksRemaining = CountMath.DecksRemaining(deckCount, cardsSeen);
            double trueCount = CountMath.TrueCount(running, decksRemaining);
            steps.Add(new CountStep(i, card, tag, cardsSeen, running, decksRemaining, trueCount));
        }

        return new CountDrill(system, deckCount, steps);
    }

    /// <summary>Deal to a fraction of the shoe (<paramref name="penetration"/> in (0,1]) — e.g. 0.75 deals
    /// three-quarters of a shoe before asking for the count, matching a real cut-card depth.</summary>
    public static CountDrill RunningCountDrillByPenetration(
        CountSystem system, int deckCount, double penetration, IRng rng)
    {
        if (penetration <= 0 || penetration > 1)
            throw new ArgumentOutOfRangeException(nameof(penetration));
        int cardCount = Math.Max(1, (int)Math.Round(deckCount * 52 * penetration));
        return RunningCountDrill(system, deckCount, cardCount, rng);
    }

    /// <summary>A tag-recognition set: <paramref name="count"/> random cards (drawn off a shuffled shoe so
    /// the rank mix is realistic) each paired with its correct tag under the system.</summary>
    public static IReadOnlyList<TagPrompt> TagDrill(CountSystem system, int count, IRng rng)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(rng);
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));

        // A single deck holds 52 cards; size the shoe up if a long drill is requested.
        int deckCount = Math.Max(1, (count + 51) / 52);
        var shoe = new Shoe(deckCount, 0);
        shoe.Shuffle(rng);

        var prompts = new List<TagPrompt>(count);
        for (int i = 0; i < count; i++)
        {
            var card = shoe.Deal();
            prompts.Add(new TagPrompt(card, system.TagFor(card)));
        }
        return prompts;
    }
}
