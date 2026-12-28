namespace Casino.Core.Pazaak;

/// <summary>What a Pazaak card is. The <b>main deck</b> is the house's shared pool of positive number
/// cards (1..10) drawn one per turn. Every other kind lives in a player's personal <b>side deck</b> and is
/// played, at most one per turn, onto that player's side of the table:
/// <list type="bullet">
/// <item><see cref="Plus"/> / <see cref="Minus"/> — a fixed +N or −N (N = 1..6).</item>
/// <item><see cref="Dual"/> — a ±N card whose sign the player chooses when playing it (N = 1..6).</item>
/// <item><see cref="Tiebreak"/> — a ±1 card that also wins a tied set for whoever played it.</item>
/// <item><see cref="Flip"/> — flips the sign of every card on your table currently showing one of two
/// values (the 2&amp;4 card or the 3&amp;6 card).</item>
/// <item><see cref="Double"/> — doubles the value of the last card placed on your table.</item>
/// <item><see cref="DualPair"/> — the KOTOR "1&amp;2" special: play it as +1, +2, −1 or −2 (you pick both
/// the sign and which of its two magnitudes).</item>
/// </list></summary>
// DualPair is appended last on purpose: PazaakKind is persisted by its numeric value in the side-deck JSON,
// so existing saved decks (kinds 0..6) must keep their values.
public enum PazaakKind { Main, Plus, Minus, Dual, Flip, Double, Tiebreak, DualPair }

/// <summary>
/// A single Pazaak card. <see cref="Value"/> is the magnitude (main 1..10; plus/minus/dual 1..6; tiebreak 1;
/// 0 for the modifiers and the dual-pair card). <see cref="FlipA"/>/<see cref="FlipB"/> carry either the two
/// ranks a <see cref="PazaakKind.Flip"/> card toggles (2 &amp; 4, or 3 &amp; 6) or the two magnitudes a
/// <see cref="PazaakKind.DualPair"/> card offers (1 &amp; 2); they are 0 for every other kind. The struct is a
/// plain immutable descriptor; the
/// live signed contribution a card makes once it is on the table is tracked separately on
/// <see cref="PazaakTableCard"/>, because flips and doubles mutate cards already in play.
/// </summary>
public readonly record struct PazaakCard(PazaakKind Kind, int Value, int FlipA = 0, int FlipB = 0)
{
    public bool IsMain => Kind == PazaakKind.Main;

    /// <summary>Flip and Double carry no value of their own — they only modify cards already on the table.</summary>
    public bool IsModifier => Kind is PazaakKind.Flip or PazaakKind.Double;

    /// <summary>Dual, Tiebreak and DualPair cards let the player pick + or − at play time; every other card's
    /// sign is fixed.</summary>
    public bool ChoosesSign => Kind is PazaakKind.Dual or PazaakKind.Tiebreak or PazaakKind.DualPair;

    /// <summary>The dual-pair card additionally lets the player pick <b>which magnitude</b> (its
    /// <see cref="FlipA"/> or <see cref="FlipB"/>) to play — four choices in all (+A, +B, −A, −B).</summary>
    public bool ChoosesValue => Kind == PazaakKind.DualPair;

    /// <summary>A short face label like "+3", "−5", "±2", "±1T", "2&amp;4" or "D".</summary>
    public string Label => Kind switch
    {
        PazaakKind.Main => Value.ToString(),
        PazaakKind.Plus => $"+{Value}",
        PazaakKind.Minus => $"−{Value}",
        PazaakKind.Dual => $"±{Value}",
        PazaakKind.Tiebreak => $"±{Value}T",
        PazaakKind.Flip => $"{FlipA}&{FlipB}",
        PazaakKind.Double => "D",
        PazaakKind.DualPair => $"±{FlipA}/{FlipB}",
        _ => "?",
    };

    /// <summary>The signed contribution this card makes when played with the given sign choice (and, for a
    /// <see cref="PazaakKind.DualPair"/> card, the chosen magnitude). Sign is ignored for cards whose sign is
    /// fixed; <paramref name="magnitude"/> is ignored for every card but the dual-pair one, where a value
    /// other than <see cref="FlipB"/> selects <see cref="FlipA"/> (the default). Modifiers contribute 0.</summary>
    public int SignedValue(bool positive, int magnitude = 0) => Kind switch
    {
        PazaakKind.Plus => Value,
        PazaakKind.Minus => -Value,
        PazaakKind.Dual or PazaakKind.Tiebreak => positive ? Value : -Value,
        PazaakKind.DualPair => (positive ? 1 : -1) * (magnitude == FlipB ? FlipB : FlipA),
        PazaakKind.Main => Value,
        _ => 0,
    };

    public override string ToString() => Label;

    // Convenience constructors for the library / tests.
    public static PazaakCard Main(int v) => new(PazaakKind.Main, v);
    public static PazaakCard Plus(int v) => new(PazaakKind.Plus, v);
    public static PazaakCard Minus(int v) => new(PazaakKind.Minus, v);
    public static PazaakCard DualN(int v) => new(PazaakKind.Dual, v);
    public static PazaakCard Flip24 => new(PazaakKind.Flip, 0, 2, 4);
    public static PazaakCard Flip36 => new(PazaakKind.Flip, 0, 3, 6);
    public static PazaakCard DoubleCard => new(PazaakKind.Double, 0);
    public static PazaakCard TiebreakCard => new(PazaakKind.Tiebreak, 1);
    /// <summary>The KOTOR "1&amp;2" special: play as +1, +2, −1 or −2.</summary>
    public static PazaakCard DualPairCard => new(PazaakKind.DualPair, 0, 1, 2);
}

/// <summary>A card sitting on one side of the table, with its <see cref="Effective"/> signed value — which a
/// later flip or double can mutate — kept alongside the immutable <see cref="Card"/> descriptor.</summary>
public sealed class PazaakTableCard
{
    public PazaakCard Card { get; }
    public int Effective { get; internal set; }

    public PazaakTableCard(PazaakCard card, int effective)
    {
        Card = card;
        Effective = effective;
    }

    /// <summary>What reads on the card as it lies on the felt: the modifier's own label (D, 2&amp;4), a bare
    /// number for a positive value, or a "−N" for a negative one (a card flipped negative, or a minus card).</summary>
    public string Label => Card.IsModifier
        ? Card.Label
        : (Effective < 0 ? "−" + Math.Abs(Effective) : Effective.ToString());

    public bool IsPositive => !Card.IsModifier && Effective > 0;
    public bool IsNegative => !Card.IsModifier && Effective < 0;
    public bool IsModifier => Card.IsModifier;
    public bool IsMainCard => Card.IsMain;
}

/// <summary>
/// The card libraries: the house main deck (four 1..10 suits = 40 cards, shuffled per set) and the catalog
/// of side-deck cards a player can pick from when building their ten-card side deck, plus sensible default
/// side decks for the player and the house dealer.
/// </summary>
public static class PazaakLibrary
{
    public const int SideDeckSize = 10;
    public const int HandSize = 4;
    public const int MaxTableCards = 9;
    public const int Target = 20;

    /// <summary>How many copies of any one distinct card a side deck may hold. Capped at two so neither the
    /// player nor the house can stack a deck with the same card over and over (a KOTOR-style collection limit).</summary>
    public const int MaxCopiesPerCard = 2;

    /// <summary>A fresh, shuffled 40-card main deck (four of each value 1..10) for one set.</summary>
    public static List<PazaakCard> MainShoe(IRng rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var cards = new List<PazaakCard>(40);
        for (int copy = 0; copy < 4; copy++)
            for (int v = 1; v <= 10; v++)
                cards.Add(PazaakCard.Main(v));
        for (int i = cards.Count - 1; i > 0; i--)
        {
            int j = rng.Next(0, i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
        return cards;
    }

    /// <summary>Every distinct side-deck card the player may put in their deck, in catalog order. Up to
    /// <see cref="MaxCopiesPerCard"/> copies of a card are allowed in a deck, so the builder lets a card be
    /// added more than once — but no more than twice.</summary>
    public static IReadOnlyList<PazaakCard> Catalog { get; } = BuildCatalog();

    private static List<PazaakCard> BuildCatalog()
    {
        var list = new List<PazaakCard>();
        for (int v = 1; v <= 6; v++) list.Add(PazaakCard.Plus(v));
        for (int v = 1; v <= 6; v++) list.Add(PazaakCard.Minus(v));
        for (int v = 1; v <= 6; v++) list.Add(PazaakCard.DualN(v));
        list.Add(PazaakCard.Flip24);
        list.Add(PazaakCard.Flip36);
        list.Add(PazaakCard.DoubleCard);
        list.Add(PazaakCard.TiebreakCard);
        list.Add(PazaakCard.DualPairCard);
        return list;
    }

    /// <summary>A balanced default player side deck: the flexible ±1..±6 spread (the classic staple), three
    /// low dual duplicates for fine control, and a tiebreaker. Ten cards.</summary>
    public static List<PazaakCard> DefaultPlayerDeck() => new()
    {
        PazaakCard.DualN(1), PazaakCard.DualN(2), PazaakCard.DualN(3),
        PazaakCard.DualN(4), PazaakCard.DualN(5), PazaakCard.DualN(6),
        PazaakCard.DualN(1), PazaakCard.DualN(2), PazaakCard.DualN(3),
        PazaakCard.TiebreakCard,
    };

    /// <summary>The house dealer's fixed side deck. It matches the strength of the default player deck (the
    /// flexible all-dual staple) on purpose: an equally-equipped house keeps the match near-even so the flat
    /// win payout — not a lopsided deck — is what carries the house edge. A player who sits down with a weaker
    /// custom deck simply faces a steeper edge.</summary>
    public static List<PazaakCard> DealerDeck() => DefaultPlayerDeck();

    /// <summary>Whether a list is a legal side deck: exactly ten cards, none of them main-deck cards, and no
    /// single distinct card appearing more than <see cref="MaxCopiesPerCard"/> times.</summary>
    public static bool IsLegalDeck(IReadOnlyList<PazaakCard> deck)
        => deck is { Count: SideDeckSize }
           && deck.All(c => c.Kind != PazaakKind.Main)
           && deck.GroupBy(c => c).All(g => g.Count() <= MaxCopiesPerCard);
}
