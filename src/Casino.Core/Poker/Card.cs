namespace Casino.Core.Poker;

/// <summary>Card rank, valued so an Ace is high (14). The wheel straight (A-2-3-4-5)
/// is handled by the evaluator, which treats the Ace as the low end there.</summary>
public enum Rank
{
    Two = 2, Three = 3, Four = 4, Five = 5, Six = 6, Seven = 7, Eight = 8,
    Nine = 9, Ten = 10, Jack = 11, Queen = 12, King = 13, Ace = 14
}

/// <summary>The four French suits. Colour is derived (Diamonds/Hearts are red).</summary>
public enum Suit { Clubs, Diamonds, Hearts, Spades }

/// <summary>
/// One immutable playing card. Value type so equality is by rank+suit and there is no
/// aliasing when cards move between deck, board and hands.
/// </summary>
public readonly record struct Card(Rank Rank, Suit Suit)
{
    /// <summary>True for the red suits (Diamonds, Hearts) — used only for display.</summary>
    public bool IsRed => Suit is Suit.Diamonds or Suit.Hearts;

    /// <summary>The single-glyph suit symbol (♣ ♦ ♥ ♠).</summary>
    public string SuitGlyph => Suit switch
    {
        Suit.Clubs => "♣",
        Suit.Diamonds => "♦",
        Suit.Hearts => "♥",
        _ => "♠"
    };

    /// <summary>The rank's short label: A, K, Q, J, 10, 9 … 2.</summary>
    public string RankLabel => Rank switch
    {
        Rank.Ace => "A",
        Rank.King => "K",
        Rank.Queen => "Q",
        Rank.Jack => "J",
        Rank.Ten => "10",
        _ => ((int)Rank).ToString()
    };

    /// <summary>Compact display like "A♠" or "10♦".</summary>
    public override string ToString() => $"{RankLabel}{SuitGlyph}";
}
