using Casino.Core.Poker;

namespace Casino.Core.Blackjack;

/// <summary>
/// One blackjack hand — a betting box, or one of the hands a box has been split into. Holds the
/// cards dealt to it, its own bet, and the flags that decide how it settles. Card values follow
/// blackjack: face cards are 10, an ace is 11 unless that would bust, then 1. Reuses the shared
/// <see cref="Card"/> from the poker engine.
/// </summary>
public sealed class BlackjackHand
{
    private readonly List<Card> _cards = new(8);

    public BlackjackHand(decimal bet, int boxIndex, bool fromSplit = false)
    {
        if (bet < 0m) throw new ArgumentOutOfRangeException(nameof(bet));
        Bet = bet;
        BoxIndex = boxIndex;
        IsFromSplit = fromSplit;
    }

    /// <summary>The cards in this hand, in the order dealt.</summary>
    public IReadOnlyList<Card> Cards => _cards;

    /// <summary>Which betting box (0 or 1) this hand belongs to. Split hands inherit their box, so
    /// the per-box split limit (<see cref="BlackjackRules.MaxHands"/>) is counted within a box.</summary>
    public int BoxIndex { get; }

    /// <summary>The amount staked on this hand. Doubling adds the original bet again (so the box
    /// carries 2× its base), which is folded straight into this value.</summary>
    public decimal Bet { get; private set; }

    /// <summary>True when this hand came from splitting a pair — it can never be a "natural"
    /// blackjack (a two-card 21 after a split pays 1:1, not 3:2).</summary>
    public bool IsFromSplit { get; }

    public bool IsDoubled { get; private set; }
    public bool IsSurrendered { get; private set; }

    /// <summary>The player has finished acting on this hand (stood, doubled, busted, surrendered,
    /// or hit 21) — no more actions are offered.</summary>
    public bool IsResolved { get; set; }

    internal void Add(Card card) => _cards.Add(card);

    /// <summary>Double the stake on this hand (called when the player doubles down).</summary>
    internal void Double()
    {
        Bet *= 2m;
        IsDoubled = true;
    }

    internal void Surrender()
    {
        IsSurrendered = true;
        IsResolved = true;
    }

    /// <summary>The best (highest not-busting) total: aces count 11 until that would bust, then 1.</summary>
    public int Total
    {
        get
        {
            int total = 0, aces = 0;
            foreach (var c in _cards)
            {
                if (c.Rank == Rank.Ace) { total += 11; aces++; }
                else total += Math.Min((int)c.Rank, 10);
            }
            while (total > 21 && aces > 0) { total -= 10; aces--; }
            return total;
        }
    }

    /// <summary>True when an ace is still counted as 11 in the current best total (a "soft" hand),
    /// e.g. A-6 = soft 17. A hand with no ace, or one whose aces are all forced to 1, is hard.</summary>
    public bool IsSoft
    {
        get
        {
            int total = 0, aces = 0;
            foreach (var c in _cards)
            {
                if (c.Rank == Rank.Ace) { total += 11; aces++; }
                else total += Math.Min((int)c.Rank, 10);
            }
            while (total > 21 && aces > 0) { total -= 10; aces--; }
            return aces > 0;
        }
    }

    /// <summary>A natural blackjack: exactly two cards totalling 21, not on a split hand.</summary>
    public bool IsBlackjack => _cards.Count == 2 && Total == 21 && !IsFromSplit;

    public bool IsBust => Total > 21;

    /// <summary>Both cards share a blackjack value (a pair, or any two ten-valued cards) — the
    /// precondition for splitting.</summary>
    public bool IsPair =>
        _cards.Count == 2 && BlackjackValue(_cards[0]) == BlackjackValue(_cards[1]);

    /// <summary>The blackjack value of a single card (face cards 10, ace 11, else pips). Used for the
    /// pair check (an ace pair is two 11s; any two tens split) and to show the dealer's up-card value.</summary>
    public static int BlackjackValue(Card c) =>
        c.Rank == Rank.Ace ? 11 : Math.Min((int)c.Rank, 10);
}
