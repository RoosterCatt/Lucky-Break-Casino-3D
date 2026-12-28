namespace Casino.Core.Training;

/// <summary>
/// The trainer's difficulty settings — persisted per player and applied to every drill. Plain mutable
/// properties so the settings panel can bind two-way and the whole object round-trips through
/// System.Text.Json. Defaults are the beginner-friendly baseline (Hi-Lo, six decks, slow deal, frequent
/// checkpoints, true count off) with the user's single-mistake rule.
/// </summary>
public sealed class TrainingSettings
{
    /// <summary>The counting system being trained (id into <see cref="CountSystem.All"/>).</summary>
    public string SystemId { get; set; } = CountSystem.Default.Id;

    /// <summary>Seconds each card is shown during a paced drill (≈3s beginner → ≈0.4s pro).</summary>
    public double SecondsPerCard { get; set; } = 2.0;

    /// <summary>Decks in the shoe: 1 / 2 / 6 / 8. Affects true-count division and estimation difficulty.</summary>
    public int DeckCount { get; set; } = 6;

    /// <summary>Fraction of the shoe dealt before the answer is asked (cut-card depth).</summary>
    public double Penetration { get; set; } = 0.75;

    /// <summary>Ask the count often (beginner) versus only at the end (pro).</summary>
    public bool FrequentCheckpoints { get; set; } = true;

    /// <summary>Require the true count (on) versus running count only (off, early stages).</summary>
    public bool TrueCountRequired { get; set; }

    /// <summary>Add real-table cognitive load (dealer patter, extra hands, chatter).</summary>
    public bool Distractions { get; set; }

    /// <summary>Keep a separate ace side count (advanced, for the level-2 systems).</summary>
    public bool AcesSideCount { get; set; }

    /// <summary>Include the Illustrious 18 / Fab 4 deviation content (user ruling 2026-09-16: on in v1).</summary>
    public bool DeviationsEnabled { get; set; } = true;

    /// <summary>Mistakes forgiven before a graded test fails (the user's rule: default 1).</summary>
    public int AllowedMistakes { get; set; } = Grader.DefaultMaxAllowedMistakes;

    /// <summary>"Perfectionist" difficulty — when on, a graded test must be flawless (0 mistakes),
    /// overriding <see cref="AllowedMistakes"/>.</summary>
    public bool Perfectionist { get; set; }

    /// <summary>The mistake allowance actually applied to a graded test.</summary>
    public int EffectiveAllowedMistakes => Perfectionist ? Grader.PerfectionistMaxAllowedMistakes : AllowedMistakes;

    /// <summary>The chosen counting system (falls back to the default if the stored id is unknown).</summary>
    public CountSystem System =>
        CountSystem.All.FirstOrDefault(s => s.Id == SystemId) ?? CountSystem.Default;

    /// <summary>A deep copy for editing without committing until the panel is saved.</summary>
    public TrainingSettings Clone() => (TrainingSettings)MemberwiseClone();
}
