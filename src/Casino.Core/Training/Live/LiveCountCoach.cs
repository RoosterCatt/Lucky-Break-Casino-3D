using System.Globalization;

namespace Casino.Core.Training.Live;

/// <summary>What a live quiz asks for.</summary>
public enum LiveQuizKind
{
    /// <summary>"What's the running count?"</summary>
    RunningCount,
    /// <summary>"What's the true count?" (only for systems that use it).</summary>
    TrueCount,
}

/// <summary>
/// A quiz popped mid-play at a hand break: the question, the correct answer as the player would say it, and
/// the <see cref="CountSnapshot"/> it was pinned to (so the answer never drifts if more cards arrive while
/// the player is thinking). Grade it with <see cref="Grade"/>, which reuses the trainer's <see cref="Grader"/>.
/// </summary>
public readonly record struct LiveQuizPrompt(
    LiveQuizKind Kind, string Question, string CorrectAnswer, CountSnapshot At)
{
    /// <summary>Turn the player's spoken/typed answer into a gradable <see cref="DrillAnswer"/>.</summary>
    public DrillAnswer Grade(string userAnswer) => new(Question, userAnswer, CorrectAnswer);
}

/// <summary>
/// Decides when a quiz should pop: at each hand break there is a per-hand chance, subject to a minimum gap
/// so the player is not quizzed on consecutive hands. RNG-injected, so a seeded run is reproducible and the
/// "random points" the user asked for are deterministic under test.
/// </summary>
public sealed class LiveQuizPolicy
{
    private readonly IRng _rng;
    private int _handsSinceQuiz;

    /// <param name="rng">Randomness source.</param>
    /// <param name="probabilityPerHand">Chance in [0,1] that an eligible hand break triggers a quiz.</param>
    /// <param name="minHandsBetween">Hands that must pass since the last quiz before another is eligible.</param>
    public LiveQuizPolicy(IRng rng, double probabilityPerHand = 0.35, int minHandsBetween = 1)
    {
        ArgumentNullException.ThrowIfNull(rng);
        if (probabilityPerHand < 0 || probabilityPerHand > 1)
            throw new ArgumentOutOfRangeException(nameof(probabilityPerHand));
        if (minHandsBetween < 0) throw new ArgumentOutOfRangeException(nameof(minHandsBetween));
        _rng = rng;
        ProbabilityPerHand = probabilityPerHand;
        MinHandsBetween = minHandsBetween;
    }

    /// <summary>Chance an eligible hand break triggers a quiz.</summary>
    public double ProbabilityPerHand { get; }

    /// <summary>Hands that must pass since the last quiz before another is eligible.</summary>
    public int MinHandsBetween { get; }

    /// <summary>
    /// Call once at each hand break. Returns whether to quiz now. Rolls only after the minimum gap has
    /// passed; a fired quiz resets the gap counter.
    /// </summary>
    public bool ShouldQuizAfterHand()
    {
        _handsSinceQuiz++;
        if (_handsSinceQuiz < MinHandsBetween) return false;
        if (_rng.NextDouble() >= ProbabilityPerHand) return false;
        _handsSinceQuiz = 0;
        return true;
    }
}

/// <summary>
/// Builds the live quizzes and the "here's what you got wrong" feedback. Correct answers are formatted the
/// same way the graded trainer formats them (leading "+" on positives, halves kept, "0" for zero), and
/// grading goes through the shared <see cref="Grader"/>, so a live answer is judged exactly like a drill.
/// </summary>
public static class LiveCountCoach
{
    /// <summary>A running-count quiz pinned to the session's current state.</summary>
    public static LiveQuizPrompt RunningCountPrompt(LiveCountSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return new LiveQuizPrompt(
            LiveQuizKind.RunningCount, "What's the running count?",
            Fmt(session.RunningCount), session.Snapshot());
    }

    /// <summary>A true-count quiz pinned to the session's current state (the integer a player calls).</summary>
    public static LiveQuizPrompt TrueCountPrompt(LiveCountSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return new LiveQuizPrompt(
            LiveQuizKind.TrueCount, "What's the true count?",
            Fmt(session.TrueCountRounded), session.Snapshot());
    }

    /// <summary>
    /// Pick a quiz appropriate to the system: running count always, true count only when the system uses it
    /// (KO, for instance, plays off the running count against its pivot). When both apply, choose randomly.
    /// </summary>
    public static LiveQuizPrompt NextQuiz(LiveCountSession session, IRng rng)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(rng);
        bool askTrue = session.System.UsesTrueCount && rng.NextDouble() < 0.5;
        return askTrue ? TrueCountPrompt(session) : RunningCountPrompt(session);
    }

    /// <summary>
    /// Explain a graded answer for the review panel. Correct answers get a short confirmation; misses show
    /// the correct value and, for the true count, the running ÷ decks arithmetic that produced it — so the
    /// player learns the step they fumbled, not just that they were wrong.
    /// </summary>
    public static string Explain(LiveQuizPrompt prompt, string userAnswer)
    {
        var answer = prompt.Grade(userAnswer);
        var at = prompt.At;
        if (answer.IsCorrect)
        {
            return prompt.Kind == LiveQuizKind.TrueCount
                ? $"Correct — true count {prompt.CorrectAnswer} after {at.CardsSeen} cards."
                : $"Correct — running count {prompt.CorrectAnswer} after {at.CardsSeen} cards.";
        }

        string said = string.IsNullOrWhiteSpace(userAnswer) ? "(nothing)" : userAnswer.Trim();
        return prompt.Kind switch
        {
            LiveQuizKind.TrueCount =>
                $"You said {said}; the true count is {prompt.CorrectAnswer}. " +
                $"Running {Fmt(at.RunningCount)} ÷ {FmtDecks(at.DecksRemaining)} decks ≈ {at.TrueCount.ToString("0.0", CultureInfo.InvariantCulture)}, " +
                $"which rounds to {prompt.CorrectAnswer}.",
            _ =>
                $"You said {said}; the running count is {prompt.CorrectAnswer} after {at.CardsSeen} cards.",
        };
    }

    // ---- formatting: mirrors Casino.App's trainer so a live answer reads and grades identically ----

    private static string Fmt(double v)
    {
        if (Math.Abs(v) < 1e-9) return "0";
        string s = v.ToString("0.#", CultureInfo.InvariantCulture);
        return v > 0 ? "+" + s : s;
    }

    private static string FmtDecks(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
}
