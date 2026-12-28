namespace Casino.Core.Training;

/// <summary>The play a deviation calls for. The counting player departs from basic strategy when the true
/// count crosses the index.</summary>
public enum DeviationAction { Hit, Stand, Double, Split, Surrender, TakeInsurance, NoInsurance }

/// <summary>
/// One indexed deviation for the Hi-Lo true count. When the true count is at or above <see cref="Index"/>
/// the player makes <see cref="AtOrAbove"/>; below it they make <see cref="Below"/> (basic strategy).
/// Player hands are labelled as their hard total, with "TT" for a pair of tens (the two splitting plays);
/// the dealer up-card is 2–10 with 11 for an ace. Insurance is a hand-independent entry keyed to the
/// dealer ace.
/// </summary>
public readonly record struct Deviation(
    int Order,
    string PlayerHand,
    int DealerUpcard,
    double Index,
    DeviationAction AtOrAbove,
    DeviationAction Below)
{
    /// <summary>The correct play at a given true count: the deviated action once the count reaches the
    /// index, otherwise the basic-strategy action.</summary>
    public DeviationAction CorrectAction(double trueCount) => trueCount >= Index ? AtOrAbove : Below;
}

/// <summary>
/// The <b>Illustrious 18</b> playing deviations and the <b>Fab 4</b> surrender deviations for the Hi-Lo
/// true count — the highest-value indices, which capture ~80–85% of the gain of a full index set in a
/// six-deck game. Figures are Don Schlesinger's (Blackjack Attack), verified 2026-09-16 against Wizard of
/// Odds; the rule is uniform: make the deviated play when <c>trueCount ≥ index</c>, else basic strategy
/// (for the Fab 4, surrender when <c>trueCount ≥ index</c>). Recorded in <c>questions_archive.md</c>.
/// </summary>
public static class Deviations
{
    /// <summary>Take insurance when the true count is +3 or higher (the single most valuable index).</summary>
    public const double InsuranceIndex = 3;

    /// <summary>The Illustrious 18, in Schlesinger's order of value (insurance first).</summary>
    public static readonly IReadOnlyList<Deviation> Illustrious18 = new[]
    {
        new Deviation(1,  "Insurance", 11,  3, DeviationAction.TakeInsurance, DeviationAction.NoInsurance),
        new Deviation(2,  "16",        10,  0, DeviationAction.Stand,  DeviationAction.Hit),
        new Deviation(3,  "15",        10,  4, DeviationAction.Stand,  DeviationAction.Hit),
        new Deviation(4,  "TT",         5,  5, DeviationAction.Split,  DeviationAction.Stand),
        new Deviation(5,  "TT",         6,  4, DeviationAction.Split,  DeviationAction.Stand),
        new Deviation(6,  "10",        10,  4, DeviationAction.Double, DeviationAction.Hit),
        new Deviation(7,  "12",         3,  2, DeviationAction.Stand,  DeviationAction.Hit),
        new Deviation(8,  "12",         2,  3, DeviationAction.Stand,  DeviationAction.Hit),
        new Deviation(9,  "11",        11,  1, DeviationAction.Double, DeviationAction.Hit),
        new Deviation(10, "9",          2,  1, DeviationAction.Double, DeviationAction.Hit),
        new Deviation(11, "10",        11,  4, DeviationAction.Double, DeviationAction.Hit),
        new Deviation(12, "9",          7,  3, DeviationAction.Double, DeviationAction.Hit),
        new Deviation(13, "16",         9,  5, DeviationAction.Stand,  DeviationAction.Hit),
        new Deviation(14, "13",         2, -1, DeviationAction.Stand,  DeviationAction.Hit),
        new Deviation(15, "12",         4,  0, DeviationAction.Stand,  DeviationAction.Hit),
        new Deviation(16, "12",         5, -2, DeviationAction.Stand,  DeviationAction.Hit),
        new Deviation(17, "12",         6, -1, DeviationAction.Stand,  DeviationAction.Hit),
        new Deviation(18, "13",         3, -2, DeviationAction.Stand,  DeviationAction.Hit),
    };

    /// <summary>The Fab 4 late-surrender deviations: surrender when the true count is at or above the index.</summary>
    public static readonly IReadOnlyList<Deviation> Fab4 = new[]
    {
        new Deviation(1, "14", 10, 3, DeviationAction.Surrender, DeviationAction.Hit),
        new Deviation(2, "15", 10, 0, DeviationAction.Surrender, DeviationAction.Hit),
        new Deviation(3, "15",  9, 2, DeviationAction.Surrender, DeviationAction.Hit),
        new Deviation(4, "15", 11, 1, DeviationAction.Surrender, DeviationAction.Hit),
    };

    /// <summary>Both index sets together (Illustrious 18 then Fab 4) — the advanced drill's pool.</summary>
    public static IReadOnlyList<Deviation> All { get; } = Illustrious18.Concat(Fab4).ToArray();

    /// <summary>Find a playing deviation for a hand vs. dealer up-card, or null if none is indexed.
    /// Matches within the Illustrious 18 (the Fab 4 surrenders are looked up via <see cref="Fab4"/>).</summary>
    public static Deviation? FindPlay(string playerHand, int dealerUpcard) =>
        Illustrious18.FirstOrDefault(d => d.PlayerHand == playerHand && d.DealerUpcard == dealerUpcard) is { Order: > 0 } d
            ? d
            : null;
}
