using Casino.Core.Poker;

namespace Casino.Core.Training;

/// <summary>
/// One card-counting system as pure data: the per-rank point tags plus the properties that decide how
/// the count is used. This is the single source of truth the trainer teaches from and the tests gate —
/// adding a system is just adding a row to <see cref="All"/>.
///
/// Tags are keyed by <see cref="Rank"/>; the four ten-ranks (10/J/Q/K) always carry the same "ten" tag,
/// so <see cref="TagFor(Card)"/> reads straight off the card. Values are <see langword="double"/> so the
/// fractional systems (Wong Halves) are represented exactly; the integer systems use whole values.
///
/// Every table here was cross-checked (2026-09-16) against multiple authoritative references — Wizard of
/// Odds, QFIT/Norman Wattenberger (CVCX), Wikipedia, and, for KO's IRC/pivot, the Knock-Out Blackjack
/// sample and blackjack forums. See <c>questions_archive.md</c> (2026-09-16) for the recorded figures.
/// </summary>
public sealed record CountSystem(
    string Id,
    string Name,
    string Blurb,
    int Level,
    bool IsBalanced,
    bool UsesTrueCount,
    bool TracksAcesSeparately,
    IReadOnlyDictionary<Rank, double> Tags,
    int UnbalancedPerDeck,
    int Pivot)
{
    /// <summary>The point tag for a rank (10/J/Q/K share the ten tag).</summary>
    public double TagFor(Rank rank) => Tags[rank];

    /// <summary>The point tag for a dealt card.</summary>
    public double TagFor(Card card) => Tags[card.Rank];

    /// <summary>
    /// The running count a counter starts at for a <paramref name="deckCount"/>-deck shoe. Balanced
    /// systems start at 0. Unbalanced systems (KO) start at the Initial Running Count
    /// <c>Pivot − UnbalancedPerDeck × deckCount</c> (KO: 4 − 4×decks → 0/−4/−12/−20/−28 for
    /// 1/2/4/6/8 decks) so that dealing the whole shoe lands exactly on <see cref="Pivot"/> and the
    /// pivot is the same value at every deck count.
    /// </summary>
    public int InitialRunningCount(int deckCount)
    {
        if (deckCount < 1) throw new ArgumentOutOfRangeException(nameof(deckCount));
        return IsBalanced ? 0 : Pivot - UnbalancedPerDeck * deckCount;
    }

    // ---- Tag-table helper: values for 2..9, the ten-group, and the ace; ten-ranks expanded. ----
    private static Dictionary<Rank, double> Table(
        double two, double three, double four, double five, double six,
        double seven, double eight, double nine, double ten, double ace) => new()
    {
        [Rank.Two] = two, [Rank.Three] = three, [Rank.Four] = four, [Rank.Five] = five,
        [Rank.Six] = six, [Rank.Seven] = seven, [Rank.Eight] = eight, [Rank.Nine] = nine,
        [Rank.Ten] = ten, [Rank.Jack] = ten, [Rank.Queen] = ten, [Rank.King] = ten,
        [Rank.Ace] = ace,
    };

    /// <summary>Hi-Lo — the modern standard and the trainer's default. Level-1 balanced, uses the true
    /// count. 2–6 = +1, 7–9 = 0, 10–A = −1.</summary>
    public static readonly CountSystem HiLo = new(
        Id: "hi-lo", Name: "Hi-Lo", Blurb: "Level 1 · balanced · true count · the modern standard",
        Level: 1, IsBalanced: true, UsesTrueCount: true, TracksAcesSeparately: false,
        Tags: Table(1, 1, 1, 1, 1, 0, 0, 0, -1, -1), UnbalancedPerDeck: 0, Pivot: 0);

    /// <summary>KO (Knock-Out) — level-1 UNBALANCED; no true-count division. Like Hi-Lo but the 7 also
    /// counts +1, so a full deck sums to +4. Uses an Initial Running Count (4 − 4×decks) and a
    /// deck-independent pivot of +4.</summary>
    public static readonly CountSystem KnockOut = new(
        Id: "ko", Name: "KO (Knock-Out)", Blurb: "Level 1 · unbalanced · no true count · easier at the table",
        Level: 1, IsBalanced: false, UsesTrueCount: false, TracksAcesSeparately: false,
        Tags: Table(1, 1, 1, 1, 1, 1, 0, 0, -1, -1), UnbalancedPerDeck: 4, Pivot: 4);

    /// <summary>Hi-Opt I — level-1 balanced, ace-neutral (optional ace side count). 3–6 = +1, 10 = −1,
    /// everything else 0.</summary>
    public static readonly CountSystem HiOptI = new(
        Id: "hi-opt-1", Name: "Hi-Opt I", Blurb: "Level 1 · balanced · ace-neutral · optional ace side count",
        Level: 1, IsBalanced: true, UsesTrueCount: true, TracksAcesSeparately: false,
        Tags: Table(0, 1, 1, 1, 1, 0, 0, 0, -1, 0), UnbalancedPerDeck: 0, Pivot: 0);

    /// <summary>Hi-Opt II — level-2 balanced, ace side count. 2,3,6,7 = +1, 4,5 = +2, 10 = −2, others 0.</summary>
    public static readonly CountSystem HiOptII = new(
        Id: "hi-opt-2", Name: "Hi-Opt II", Blurb: "Level 2 · balanced · ace side count · higher accuracy",
        Level: 2, IsBalanced: true, UsesTrueCount: true, TracksAcesSeparately: true,
        Tags: Table(1, 1, 2, 2, 1, 1, 0, 0, -2, 0), UnbalancedPerDeck: 0, Pivot: 0);

    /// <summary>Omega II — level-2 balanced. 2,3,7 = +1, 4,5,6 = +2, 9 = −1, 10 = −2, 8 &amp; A = 0.</summary>
    public static readonly CountSystem OmegaII = new(
        Id: "omega-2", Name: "Omega II", Blurb: "Level 2 · balanced · strong playing efficiency",
        Level: 2, IsBalanced: true, UsesTrueCount: true, TracksAcesSeparately: false,
        Tags: Table(1, 1, 2, 2, 2, 1, 0, -1, -2, 0), UnbalancedPerDeck: 0, Pivot: 0);

    /// <summary>Wong Halves — level-3 balanced with fractional tags (the hardest). 3,4,6 = +1, 5 = +1½,
    /// 2,7 = +½, 9 = −½, 10 &amp; A = −1, 8 = 0. (Some players double every tag to avoid halves.)</summary>
    public static readonly CountSystem WongHalves = new(
        Id: "wong-halves", Name: "Wong Halves", Blurb: "Level 3 · balanced · fractional tags · the hardest",
        Level: 3, IsBalanced: true, UsesTrueCount: true, TracksAcesSeparately: false,
        Tags: Table(0.5, 1, 1, 1.5, 1, 0.5, 0, -0.5, -1, -1), UnbalancedPerDeck: 0, Pivot: 0);

    /// <summary>All systems in the trainer's difficulty order (easiest first).</summary>
    public static IReadOnlyList<CountSystem> All { get; } =
        new[] { HiLo, KnockOut, HiOptI, HiOptII, OmegaII, WongHalves };

    /// <summary>The primary/default system taught first (user ruling 2026-09-16).</summary>
    public static CountSystem Default => HiLo;

    /// <summary>Look up a system by id, or throw if unknown.</summary>
    public static CountSystem ById(string id) =>
        All.FirstOrDefault(s => s.Id == id) ?? throw new ArgumentException($"Unknown count system '{id}'.", nameof(id));
}
