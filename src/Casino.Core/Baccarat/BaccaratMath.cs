using Casino.Core.Poker;

namespace Casino.Core.Baccarat;

/// <summary>The three main baccarat wagers on a Punto Banco layout.</summary>
public enum BaccaratBet { Player, Banker, Tie }

/// <summary>Which side won a coup (or a tie).</summary>
public enum BaccaratOutcome { PlayerWin, BankerWin, Tie }

/// <summary>
/// The result of one dealt coup: both hands (2–3 cards each), their final point totals, the
/// outcome, and whether either side turned a natural (an 8 or 9 on the first two cards, which
/// stands both hands). Immutable — a settled record of what the tableau produced.
/// </summary>
public sealed record BaccaratCoup(
    IReadOnlyList<Card> PlayerCards,
    IReadOnlyList<Card> BankerCards,
    int PlayerTotal,
    int BankerTotal,
    BaccaratOutcome Outcome,
    bool PlayerNatural,
    bool BankerNatural);

/// <summary>
/// The pure rules of Punto Banco baccarat: card point values, the mod-10 hand total, the fixed
/// player/banker third-card tableau (no player decisions — the draws are compulsory and fully
/// determined by the totals), and bet settlement. Everything here is deterministic and side-effect
/// free; <see cref="BaccaratGame"/> drives a real shoe through it. Payouts follow standard US casino
/// play: Player pays 1:1, Banker pays 1:1 less a 5% commission (0.95:1), Tie pays 8:1, and a tie
/// pushes the Player/Banker bets.
/// </summary>
public static class BaccaratMath
{
    /// <summary>Standard commission taken on a winning Banker bet (5%).</summary>
    public const decimal BankerCommission = 0.05m;

    /// <summary>Tie payout, to one (8:1 — the dominant US table rule).</summary>
    public const int TiePayoutToOne = 8;

    /// <summary>
    /// A card's baccarat point value: Ace = 1, ten/J/Q/K = 0, pips 2–9 at face value. (Suits are
    /// irrelevant to scoring.)
    /// </summary>
    public static int PointValue(Card card) => card.Rank switch
    {
        Rank.Ace => 1,
        Rank.Ten or Rank.Jack or Rank.Queen or Rank.King => 0,
        _ => (int)card.Rank, // Two..Nine map to 2..9
    };

    /// <summary>A hand's baccarat total: the sum of its cards' point values, modulo 10 (so it is
    /// always 0–9 — the "natural" ceiling is 9).</summary>
    public static int HandTotal(IEnumerable<Card> cards)
    {
        int sum = 0;
        foreach (var c in cards) sum += PointValue(c);
        return sum % 10;
    }

    /// <summary>A two-card 8 or 9 — a natural. When either side has one, both hands stand and the
    /// coup is decided immediately.</summary>
    public static bool IsNatural(int total) => total is 8 or 9;

    /// <summary>
    /// The player's compulsory draw rule: with a two-card total of 0–5 the player draws a third
    /// card; on 6 or 7 the player stands. (Naturals are handled before this is consulted.)
    /// </summary>
    public static bool PlayerDraws(int playerTotal) => playerTotal <= 5;

    /// <summary>
    /// The banker's compulsory draw rule. If the player stood (<paramref name="playerDrew"/> false),
    /// the banker simply follows the player's rule (draw on 0–5, stand on 6–7). If the player drew,
    /// the banker's decision depends on the banker's total AND the point value of the player's third
    /// card — the classic baccarat tableau.
    /// </summary>
    /// <param name="bankerTotal">The banker's two-card total (0–7; 8–9 would be a natural, handled earlier).</param>
    /// <param name="playerThirdValue">The point value (0–9) of the player's third card; ignored when the player stood.</param>
    /// <param name="playerDrew">Whether the player took a third card.</param>
    public static bool BankerDraws(int bankerTotal, int playerThirdValue, bool playerDrew)
    {
        if (!playerDrew)
            return bankerTotal <= 5; // banker follows the player rule when the player stands

        return bankerTotal switch
        {
            <= 2 => true,                                   // 0,1,2 → always draw
            3 => playerThirdValue != 8,                     // 3 → draw unless player's third is 8
            4 => playerThirdValue is >= 2 and <= 7,         // 4 → draw on 2–7
            5 => playerThirdValue is >= 4 and <= 7,         // 5 → draw on 4–7
            6 => playerThirdValue is 6 or 7,                // 6 → draw on 6–7
            _ => false,                                     // 7 → stand
        };
    }

    /// <summary>Decide the coup from the two final totals.</summary>
    public static BaccaratOutcome DecideOutcome(int playerTotal, int bankerTotal)
    {
        if (playerTotal > bankerTotal) return BaccaratOutcome.PlayerWin;
        if (bankerTotal > playerTotal) return BaccaratOutcome.BankerWin;
        return BaccaratOutcome.Tie;
    }

    /// <summary>
    /// How much a settled bet returns to the player, given the coup outcome and the stake. Includes
    /// the stake on a win or a push and is zero on a loss. Banker wins pay 0.95× the stake plus the
    /// stake back (the 5% commission); Player wins pay 1:1; a Tie bet pays 8:1; and a tie pushes the
    /// Player and Banker bets (stake returned).
    /// </summary>
    public static decimal Returned(BaccaratBet bet, BaccaratOutcome outcome, decimal stake)
    {
        if (stake < 0m) throw new ArgumentOutOfRangeException(nameof(stake));
        switch (bet)
        {
            case BaccaratBet.Player:
                if (outcome == BaccaratOutcome.PlayerWin) return stake * 2m;   // 1:1 + stake
                if (outcome == BaccaratOutcome.Tie) return stake;              // push
                return 0m;
            case BaccaratBet.Banker:
                if (outcome == BaccaratOutcome.BankerWin)
                    return stake + Math.Round(stake * (1m - BankerCommission), 2, MidpointRounding.AwayFromZero);
                if (outcome == BaccaratOutcome.Tie) return stake;              // push
                return 0m;
            case BaccaratBet.Tie:
                return outcome == BaccaratOutcome.Tie ? stake * (TiePayoutToOne + 1) : 0m;
            default:
                throw new ArgumentOutOfRangeException(nameof(bet));
        }
    }
}
