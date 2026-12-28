namespace Casino.Core.Training;

/// <summary>The kind of drill a curriculum stage runs. <see cref="None"/> is a teach-only stage.</summary>
public enum DrillType
{
    None,
    TagRecognition,
    RunningCount,
    Cancellation,
    DeckEstimation,
    TrueCount,
    Deviations,
    LiveTable,
    Certification,
}

/// <summary>
/// One rung of the locked training ladder: a teaching screen, then (for a graded stage) an ungraded
/// practice mode, then the graded test the player must pass — at most one mistake — to unlock the next
/// stage. <see cref="Graded"/> is false only for the teach-only concept stages.
/// </summary>
public sealed record CurriculumStage(
    int Order,
    string Id,
    string Title,
    string TeachSummary,
    DrillType Drill,
    bool Graded);

/// <summary>
/// The ordered, locked curriculum that takes a beginner to a competent Hi-Lo counter: teach → ungraded
/// practice → graded test, unlocking one stage at a time so no one is "thrown into the fire" (user
/// requirement 2026-09-16). The stages progress from recognising a single card's tag up to counting a
/// live dealt table. This is pure data; the UI drives it and the <see cref="Grader"/> gates each graded
/// stage.
/// </summary>
public static class Curriculum
{
    /// <summary>The nine stages in unlock order.</summary>
    public static readonly IReadOnlyList<CurriculumStage> Stages = new[]
    {
        new CurriculumStage(1, "concepts", "Concepts",
            "Why high cards favour the player, running vs. true count, and the bet-ramp intuition.",
            DrillType.None, Graded: false),
        new CurriculumStage(2, "tag-recognition", "Tag Recognition",
            "See one card, name its tag (+1 / 0 / −1). Build instant recognition before speed.",
            DrillType.TagRecognition, Graded: true),
        new CurriculumStage(3, "running-count-slow", "Running Count — Slow",
            "Keep a running count one card at a time at an adjustable speed; answer at checkpoints.",
            DrillType.RunningCount, Graded: true),
        new CurriculumStage(4, "cancellation", "Cancellation",
            "Cancel +1/−1 pairs on the fly to keep the count without arithmetic strain.",
            DrillType.Cancellation, Graded: true),
        new CurriculumStage(5, "running-count-fast", "Running Count — Full Speed",
            "A full shoe dealt fast; give the final running count.",
            DrillType.RunningCount, Graded: true),
        new CurriculumStage(6, "deck-estimation", "Deck Estimation",
            "Read the discard tray and estimate the decks remaining — the true-count denominator.",
            DrillType.DeckEstimation, Graded: true),
        new CurriculumStage(7, "true-count", "True Count",
            "Convert running count + decks remaining into the true count.",
            DrillType.TrueCount, Graded: true),
        new CurriculumStage(8, "deviations", "Deviations & Bet Ramp",
            "Given the true count and your hand, make the Illustrious 18 / Fab 4 play and size the bet.",
            DrillType.Deviations, Graded: true),
        new CurriculumStage(9, "live-table", "Live Table",
            "Count against a real dealt table, bet correctly, and survive random count checks.",
            DrillType.LiveTable, Graded: true),
        new CurriculumStage(10, "certification", "Certification",
            "The final exam — tags, running count, true count and a deviation in one flawless end-to-end run. No mistakes allowed.",
            DrillType.Certification, Graded: true),
    };

    /// <summary>The id of the flawless-required capstone stage.</summary>
    public const string CertificationStageId = "certification";

    /// <summary>Whether a stage must be run flawlessly (0 mistakes) regardless of the player's mistake
    /// allowance — true only for the <see cref="CertificationStageId"/> capstone.</summary>
    public static bool RequiresFlawless(CurriculumStage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        return stage.Id == CertificationStageId;
    }

    /// <summary>The first stage.</summary>
    public static CurriculumStage First => Stages[0];

    /// <summary>Look up a stage by id, or throw if unknown.</summary>
    public static CurriculumStage ById(string id) =>
        Stages.FirstOrDefault(s => s.Id == id) ?? throw new ArgumentException($"Unknown stage '{id}'.", nameof(id));

    /// <summary>The stage unlocked after <paramref name="stage"/>, or null if it is the capstone.</summary>
    public static CurriculumStage? Next(CurriculumStage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        int i = stage.Order; // Order is 1-based; the next stage sits at index Order.
        return i < Stages.Count ? Stages[i] : null;
    }
}
