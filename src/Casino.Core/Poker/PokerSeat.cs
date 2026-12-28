namespace Casino.Core.Poker;

/// <summary>The betting streets of a Texas Hold'em hand.</summary>
public enum Street { Preflop, Flop, Turn, River, Showdown, HandComplete }

/// <summary>A player's decision when it is their turn to act.</summary>
public enum PokerActionType { Fold, Check, Call, Bet, Raise }

/// <summary>One action. For <see cref="PokerActionType.Bet"/> and <see cref="PokerActionType.Raise"/>,
/// <see cref="ToAmount"/> is the total this player wants their bet FOR THE STREET raised to (their
/// street contribution after the action). It is ignored for fold/check/call.</summary>
public readonly record struct PokerAction(PokerActionType Type, decimal ToAmount = 0m)
{
    public static PokerAction Fold => new(PokerActionType.Fold);
    public static PokerAction Check => new(PokerActionType.Check);
    public static PokerAction Call => new(PokerActionType.Call);
    public static PokerAction Bet(decimal to) => new(PokerActionType.Bet, to);
    public static PokerAction Raise(decimal to) => new(PokerActionType.Raise, to);
}

/// <summary>The legal choices for the player currently to act, with the amounts they involve.
/// A raise/bet must land in [<see cref="MinRaiseTo"/>, <see cref="MaxRaiseTo"/>] (a shove for the
/// whole stack is always allowed even if below a full raise).</summary>
public readonly record struct ActionOptions(
    bool CanFold, bool CanCheck, bool CanCall, decimal CallAmount,
    bool CanRaise, decimal MinRaiseTo, decimal MaxRaiseTo)
{
    /// <summary>The verb for a first voluntary wager on a street (Bet) vs increasing one (Raise).</summary>
    public bool IsOpeningBet => CallAmount == 0m;
}

/// <summary>
/// One seat at the Hold'em ring table: an identity, the chips in front of them, and their state
/// within the current hand. Bots and the human share this type; only <see cref="IsHuman"/> and the
/// AI wiring differ. Stacks persist between hands; per-hand fields are cleared by the table.
/// </summary>
public sealed class PokerSeat
{
    public PokerSeat(string name, decimal stack, bool isHuman)
    {
        Name = name;
        Stack = stack;
        IsHuman = isHuman;
    }

    public string Name { get; set; }
    public bool IsHuman { get; }

    /// <summary>Chips in front of the player (their remaining stack).</summary>
    public decimal Stack { get; internal set; }

    /// <summary>Set the seat's stack for a fresh buy-in or rebuy BETWEEN hands (e.g. syncing the
    /// human seat to their bankroll, or topping a busted bot back up). Not for mid-hand use — the
    /// betting engine owns the stack while a hand is live.</summary>
    public void BuyIn(decimal stack)
    {
        if (stack < 0m) throw new ArgumentOutOfRangeException(nameof(stack));
        Stack = stack;
    }

    /// <summary>The two hole cards for the current hand (empty between hands / when sitting out).</summary>
    public IReadOnlyList<Card> Hole { get; internal set; } = Array.Empty<Card>();

    /// <summary>Chips committed on the CURRENT street (reset each street).</summary>
    public decimal StreetBet { get; internal set; }

    /// <summary>Chips committed across ALL streets of the current hand (drives side-pot math).</summary>
    public decimal Committed { get; internal set; }

    public bool Folded { get; internal set; }
    public bool AllIn { get; internal set; }

    /// <summary>Whether this seat has been dealt into the current hand.</summary>
    public bool HasCards => Hole.Count == 2;

    /// <summary>Still contesting the pot: dealt in and not folded.</summary>
    public bool InHand => HasCards && !Folded;

    /// <summary>Can still make a betting decision (in the hand and not already all-in).</summary>
    public bool CanAct => InHand && !AllIn;

    /// <summary>Set while the current street's action still owes this seat a turn.</summary>
    internal bool NeedsToAct { get; set; }
}
