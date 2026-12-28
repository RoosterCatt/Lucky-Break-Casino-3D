using Casino.Core;
using Casino.Core.Poker;

namespace Casino.Extra;

/// <summary>Hands of three cards, from low to high. Three of a kind beats a straight, a straight beats a flush.</summary>
public enum ThreeRank { HighCard, Pair, Flush, Straight, ThreeOfAKind, StraightFlush }

/// <summary>A hand of three cards in a form that can be compared: rank first, then the cards that decide.</summary>
public readonly record struct ThreeValue(ThreeRank Rank, int Score) : IComparable<ThreeValue>
{
    /// <summary>The cards that decide, the most important first (2 to 14).</summary>
    public int High => Score / 225; public int Middle => Score / 15 % 15; public int Low => Score % 15;
    public int CompareTo(ThreeValue o) => Rank != o.Rank ? Rank.CompareTo(o.Rank) : Score.CompareTo(o.Score);

    public static ThreeValue Of(Card a, Card b, Card c)
    {
        int x = (int)a.Rank, y = (int)b.Rank, z = (int)c.Rank; if (x < y) (x, y) = (y, x); if (y < z) (y, z) = (z, y); if (x < y) (x, y) = (y, x);
        bool flush = a.Suit == b.Suit && b.Suit == c.Suit, low = x == 14 && y == 3 && z == 2, straight = low || x == y + 1 && y == z + 1;
        if (straight && low) (x, y, z) = (3, 2, 1);
        if (x != y && y == z) (x, y, z) = (y, z, x); // the pair in front
        var rank = straight ? flush ? ThreeRank.StraightFlush : ThreeRank.Straight : flush ? ThreeRank.Flush : x == y && y == z ? ThreeRank.ThreeOfAKind : x == y ? ThreeRank.Pair : ThreeRank.HighCard;
        return new ThreeValue(rank, x * 225 + y * 15 + z);
    }
    public static ThreeValue Of(IReadOnlyList<Card> h) => Of(h[0], h[1], h[2]);
}

public enum ThreeState { Betting, Deciding, Done }

/// <summary>What one bet brought back, the stake included.</summary>
public readonly record struct ThreeBet(decimal Staked, decimal Returned) { public decimal Profit => Returned - Staked; }

public sealed record ThreeResult(ThreeValue Player, ThreeValue Dealer, bool DealerQualified, bool Folded, ThreeBet Ante, ThreeBet Play, ThreeBet Bonus, ThreeBet PairPlus)
{
    public decimal TotalStaked => Ante.Staked + Play.Staked + PairPlus.Staked;
    public decimal TotalReturned => Ante.Returned + Play.Returned + Bonus.Returned + PairPlus.Returned;
    public decimal NetProfit => TotalReturned - TotalStaked;
}

/// <summary>
/// Three Card Poker against the dealer. The dealer needs a queen or better. Ante bonus 1, 4, 5 and Pair Plus 1, 3, 6, 30, 40: common tables, see
/// wizardofodds.com/games/three-card-poker (Pair Plus table 8). The bonus is paid whatever the dealer has; Pair Plus is paid on the player's own hand.
/// </summary>
public sealed class ThreeCardGame
{
    private static readonly int LowestQualifying = 12 * 225; // any hand with a queen in front
    public ThreeState State { get; private set; } public decimal Ante { get; private set; } public decimal PairPlus { get; private set; } public decimal Play { get; private set; }
    public IReadOnlyList<Card> Player { get; private set; } = Array.Empty<Card>(); public IReadOnlyList<Card> Dealer { get; private set; } = Array.Empty<Card>();
    public decimal TotalWagered => Ante + PairPlus + Play;

    /// <summary>Extra pay "to 1" on the ante for a strong hand of the player.</summary>
    public static int BonusPays(ThreeRank r) => r switch { ThreeRank.StraightFlush => 5, ThreeRank.ThreeOfAKind => 4, ThreeRank.Straight => 1, _ => 0 };
    /// <summary>What Pair Plus pays "to 1", 0 = lost.</summary>
    public static int PairPlusPays(ThreeRank r) => r switch { ThreeRank.StraightFlush => 40, ThreeRank.ThreeOfAKind => 30, ThreeRank.Straight => 6, ThreeRank.Flush => 3, ThreeRank.Pair => 1, _ => 0 };
    public static bool Qualifies(ThreeValue dealer) => dealer.Rank > ThreeRank.HighCard || dealer.Score >= LowestQualifying;
    /// <summary>The best way to play: queen, six, four or better (worked out in ThreeCardTests).</summary>
    public static bool ShouldPlay(ThreeValue hand) => hand.Rank > ThreeRank.HighCard || hand.Score >= 12 * 225 + 6 * 15 + 4;

    public void Deal(decimal ante, decimal pairPlus, IRng rng)
    {
        if (State == ThreeState.Deciding) throw new InvalidOperationException("The hand is not over"); if (ante <= 0) throw new ArgumentOutOfRangeException(nameof(ante)); if (pairPlus < 0) throw new ArgumentOutOfRangeException(nameof(pairPlus));
        var deck = new Deck(); deck.Shuffle(rng); var six = deck.Deal(6); Player = new[] { six[0], six[2], six[4] }; Dealer = new[] { six[1], six[3], six[5] };
        Ante = ante; PairPlus = pairPlus; Play = 0; State = ThreeState.Deciding;
    }
    /// <summary>The play bet, always as high as the ante, or the hand is given up.</summary>
    public ThreeResult Decide(bool play)
    {
        if (State != ThreeState.Deciding) throw new InvalidOperationException("No hand to decide"); State = ThreeState.Done; if (play) Play = Ante;
        return Settle(ThreeValue.Of(Player), ThreeValue.Of(Dealer), !play, Ante, PairPlus);
    }

    public static ThreeResult Settle(ThreeValue you, ThreeValue dealer, bool folded, decimal ante, decimal pairPlus)
    {
        bool q = Qualifies(dealer); int c = you.CompareTo(dealer); var side = new ThreeBet(pairPlus, PairPlusPays(you.Rank) is var p && p > 0 ? pairPlus * (p + 1) : 0);
        if (folded) return new ThreeResult(you, dealer, q, true, new ThreeBet(ante, 0), default, default, side);
        decimal a = !q || c > 0 ? ante * 2 : c == 0 ? ante : 0, b = !q ? ante : c > 0 ? ante * 2 : c == 0 ? ante : 0;
        return new ThreeResult(you, dealer, q, false, new ThreeBet(ante, a), new ThreeBet(ante, b), new ThreeBet(0, ante * BonusPays(you.Rank)), side);
    }
}
