namespace Casino.Core.Training;

/// <summary>How well a player has done on one graded stage: whether they've passed it, how many attempts
/// they've made, and their best accuracy and streak — the numbers the dashboard shows as mastery.</summary>
public sealed class StageMastery
{
    public bool Passed { get; set; }
    public int Attempts { get; set; }
    public double BestAccuracy { get; set; }   // 0..1
    public int BestStreak { get; set; }
}

/// <summary>
/// A player's whole trainer state: their settings, per-stage mastery, and how far up the locked ladder
/// they've unlocked. The concept stage and the first graded stage are open from the start; passing a
/// graded stage unlocks the next. Plain properties so it serialises to <c>Data/training.json</c>.
/// </summary>
public sealed class TrainingProgress
{
    /// <summary>The order of the first stage always available (concepts is teach-only and always open;
    /// the first graded stage is open so a new player can begin).</summary>
    public const int FirstUnlockedOrder = 2;

    public TrainingSettings Settings { get; set; } = new();

    /// <summary>Per-stage mastery keyed by stage id.</summary>
    public Dictionary<string, StageMastery> Mastery { get; set; } = new();

    /// <summary>The highest stage <see cref="CurriculumStage.Order"/> the player has unlocked.</summary>
    public int HighestUnlockedOrder { get; set; } = FirstUnlockedOrder;

    /// <summary>The mastery record for a stage, created on first access.</summary>
    public StageMastery MasteryFor(string stageId)
    {
        if (!Mastery.TryGetValue(stageId, out var m))
            Mastery[stageId] = m = new StageMastery();
        return m;
    }

    /// <summary>Whether a stage is unlocked and playable.</summary>
    public bool IsUnlocked(CurriculumStage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        return stage.Order <= HighestUnlockedOrder;
    }

    /// <summary>Record a completed graded attempt. On a pass, mark the stage passed and unlock the next.
    /// Always updates the attempt count and best accuracy/streak.</summary>
    public void RecordAttempt(CurriculumStage stage, bool passed, double accuracy, int streak)
    {
        ArgumentNullException.ThrowIfNull(stage);
        var m = MasteryFor(stage.Id);
        m.Attempts++;
        if (accuracy > m.BestAccuracy) m.BestAccuracy = accuracy;
        if (streak > m.BestStreak) m.BestStreak = streak;
        if (passed)
        {
            m.Passed = true;
            if (stage.Order + 1 > HighestUnlockedOrder) HighestUnlockedOrder = stage.Order + 1;
        }
    }

    /// <summary>How many graded stages are passed — a headline progress number.</summary>
    public int PassedCount => Curriculum.Stages.Count(s => s.Graded && MasteryFor(s.Id).Passed);

    /// <summary>Whether the player has passed the flawless certification capstone — a fully certified counter.</summary>
    public bool IsCertified => MasteryFor(Curriculum.CertificationStageId).Passed;
}
