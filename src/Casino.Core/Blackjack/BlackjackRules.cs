namespace Casino.Core.Blackjack;

/// <summary>
/// The configurable rule set for a blackjack table. Immutable; the three casino tables are
/// the static presets below. The knobs that actually move the house edge — deck count, whether
/// the dealer hits soft 17, and the natural-blackjack payout — are first-class so the tested
/// per-variant edge bands are driven by real configuration, not hard-coded behaviour.
/// </summary>
public sealed record BlackjackRules(
    string Id,
    string Name,
    string Blurb,
    int DeckCount,
    bool DealerHitsSoft17,
    bool BlackjackPays3To2,
    bool SurrenderAllowed,
    bool DoubleAfterSplit,
    int MaxHands,
    bool ResplitAces,
    bool HitSplitAces)
{
    /// <summary>Payout multiple on the bet for a natural blackjack: 1.5 (3:2) or 1.2 (6:5).</summary>
    public decimal BlackjackPayoutMultiple => BlackjackPays3To2 ? 1.5m : 1.2m;

    /// <summary>How the natural pays, for display: "3:2" or "6:5".</summary>
    public string BlackjackPayoutLabel => BlackjackPays3To2 ? "3:2" : "6:5";

    /// <summary>Reshuffle when fewer than this many cards remain before a new round. A single deck
    /// reshuffles every round (there aren't enough cards to guarantee a full 2-box hand otherwise);
    /// a multi-deck shoe plays down to ~25% penetration first.</summary>
    public int ReshuffleThreshold => DeckCount == 1 ? int.MaxValue : (int)(DeckCount * 52 * 0.25);

    public void Validate()
    {
        if (DeckCount < 1) throw new ArgumentOutOfRangeException(nameof(DeckCount));
        if (MaxHands < 1) throw new ArgumentOutOfRangeException(nameof(MaxHands));
        if (string.IsNullOrWhiteSpace(Id)) throw new ArgumentException("Id required.", nameof(Id));
    }

    // ---- The three casino tables (user ruling 2026-09-14: "all 3") ----

    /// <summary>Player-friendly Strip rules: 6-deck shoe, dealer stands soft 17, blackjack pays 3:2,
    /// late surrender, double after split, split to four.</summary>
    public static readonly BlackjackRules VegasClassic = new(
        Id: "bj-vegas-classic", Name: "Vegas Classic", Blurb: "6 decks · dealer stands soft 17 · blackjack 3:2 · late surrender",
        DeckCount: 6, DealerHitsSoft17: false, BlackjackPays3To2: true, SurrenderAllowed: true,
        DoubleAfterSplit: true, MaxHands: 4, ResplitAces: false, HitSplitAces: false);

    /// <summary>Tighter modern-floor rules: 6-deck shoe, dealer hits soft 17, blackjack pays 6:5,
    /// no surrender.</summary>
    public static readonly BlackjackRules ModernFloor = new(
        Id: "bj-modern-floor", Name: "Modern Floor", Blurb: "6 decks · dealer hits soft 17 · blackjack 6:5 · no surrender",
        DeckCount: 6, DealerHitsSoft17: true, BlackjackPays3To2: false, SurrenderAllowed: false,
        DoubleAfterSplit: true, MaxHands: 4, ResplitAces: false, HitSplitAces: false);

    /// <summary>Classic single-deck: one deck reshuffled every round, dealer stands soft 17,
    /// blackjack pays 3:2, no surrender.</summary>
    public static readonly BlackjackRules SingleDeck = new(
        Id: "bj-single-deck", Name: "Single Deck", Blurb: "1 deck · dealer stands soft 17 · blackjack 3:2 · reshuffled each round",
        DeckCount: 1, DealerHitsSoft17: false, BlackjackPays3To2: true, SurrenderAllowed: false,
        DoubleAfterSplit: true, MaxHands: 4, ResplitAces: false, HitSplitAces: false);

    /// <summary>The three tables in lobby order.</summary>
    public static IReadOnlyList<BlackjackRules> Presets { get; } = new[] { VegasClassic, ModernFloor, SingleDeck };

    /// <summary>Look up a preset by id, or throw if unknown.</summary>
    public static BlackjackRules ById(string id) =>
        Presets.FirstOrDefault(r => r.Id == id) ?? throw new ArgumentException($"Unknown blackjack table '{id}'.", nameof(id));
}
