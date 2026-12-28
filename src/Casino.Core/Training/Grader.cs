namespace Casino.Core.Training;

/// <summary>
/// One answered step of a graded drill: what the player was shown, what they answered, and the correct
/// answer. Comparison is lenient about surface form — leading "+", surrounding whitespace and case are
/// ignored — so "+2", " 2 " and "2" all match, and "Stand" matches "stand". Drills produce controlled
/// answer strings, so this normalisation only forgives formatting, never a wrong value.
/// </summary>
public readonly record struct DrillAnswer(string Prompt, string UserAnswer, string CorrectAnswer)
{
    /// <summary>Whether the player's answer matches the correct answer after normalisation.</summary>
    public bool IsCorrect =>
        string.Equals(Normalize(UserAnswer), Normalize(CorrectAnswer), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string? s)
    {
        s = (s ?? string.Empty).Trim();
        if (s.StartsWith('+')) s = s[1..];
        // Collapse "+0"/"-0"/"0" and trim once more after stripping the sign.
        return s.Trim();
    }
}

/// <summary>A single miss surfaced for the post-test review: the step index, what was shown, the player's
/// answer, and the correct value. The learning loop is built from these.</summary>
public readonly record struct Mistake(int Index, string Prompt, string UserAnswer, string CorrectAnswer);

/// <summary>The outcome of grading a drill attempt: pass/fail under the mistake rule, the tally, and the
/// exact list of misses so the UI can teach from them.</summary>
public readonly record struct GradeResult(
    bool Passed, int MistakeCount, int MaxAllowedMistakes, int Total, IReadOnlyList<Mistake> Mistakes)
{
    /// <summary>How many steps were answered correctly.</summary>
    public int Correct => Total - MistakeCount;
}

/// <summary>
/// Scores a graded drill against the user's hard rule (2026-09-16): a test passes only if the number of
/// mistakes is at or below <see cref="DefaultMaxAllowedMistakes"/> — a single mistake is forgiven, a
/// second is an immediate fail. The hardest difficulty ("Perfectionist") passes 0 to require a flawless
/// run. The grader always returns the full mistake list so every failure can show the player exactly
/// where it went wrong.
/// </summary>
public static class Grader
{
    /// <summary>The default allowance: one mistake forgiven, a second fails (the user's rule).</summary>
    public const int DefaultMaxAllowedMistakes = 1;

    /// <summary>"Perfectionist" difficulty: no mistakes allowed.</summary>
    public const int PerfectionistMaxAllowedMistakes = 0;

    /// <summary>Grade an attempt. Passes when <c>mistakes ≤ maxAllowedMistakes</c>.</summary>
    public static GradeResult Grade(
        IReadOnlyList<DrillAnswer> answers, int maxAllowedMistakes = DefaultMaxAllowedMistakes)
    {
        ArgumentNullException.ThrowIfNull(answers);
        if (maxAllowedMistakes < 0) throw new ArgumentOutOfRangeException(nameof(maxAllowedMistakes));

        var mistakes = new List<Mistake>();
        for (int i = 0; i < answers.Count; i++)
        {
            var a = answers[i];
            if (!a.IsCorrect)
                mistakes.Add(new Mistake(i, a.Prompt, a.UserAnswer, a.CorrectAnswer));
        }

        bool passed = mistakes.Count <= maxAllowedMistakes;
        return new GradeResult(passed, mistakes.Count, maxAllowedMistakes, answers.Count, mistakes);
    }
}
