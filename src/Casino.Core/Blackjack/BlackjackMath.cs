namespace Casino.Core.Blackjack;

/// <summary>
/// The pure, RNG-free heart of blackjack: whether the dealer draws, and how a completed round
/// settles. Extracted so it can be unit-tested directly against hand-built hands (exact payouts,
/// no shoe) and so <see cref="BlackjackGame"/> has a single source of truth for both decisions.
/// </summary>
public static class BlackjackMath
{
    /// <summary>Whether the dealer must draw another card, given the table rule. The dealer hits any
    /// total under 17, and additionally hits a soft 17 when the rule says so (H17); otherwise stands.</summary>
    public static bool DealerShouldHit(BlackjackRules rules, int dealerTotal, bool dealerSoft)
    {
        if (dealerTotal < 17) return true;
        if (dealerTotal == 17 && dealerSoft && rules.DealerHitsSoft17) return true;
        return false;
    }

    /// <summary>Settle every player hand and the insurance side bet against the final dealer hand.
    /// Pure: the result is a function of the cards and the rules alone.</summary>
    public static RoundSettlement Settle(
        BlackjackRules rules,
        BlackjackHand dealer,
        IReadOnlyList<BlackjackHand> hands,
        bool insuranceTaken,
        decimal insuranceBet)
    {
        bool dealerNatural = dealer.Cards.Count == 2 && dealer.Total == 21;
        bool dealerBust = dealer.IsBust;
        int dealerTotal = dealer.Total;

        var results = new List<HandSettlement>(hands.Count);
        decimal staked = 0m, returned = 0m;

        foreach (var hand in hands)
        {
            staked += hand.Bet;
            HandOutcome outcome;
            decimal ret;

            if (hand.IsSurrendered)
            {
                outcome = HandOutcome.Surrender;
                ret = decimal.Round(hand.Bet * 0.5m, 2, MidpointRounding.AwayFromZero);
            }
            else if (hand.IsBust)
            {
                outcome = HandOutcome.Loss;
                ret = 0m;
            }
            else if (hand.IsBlackjack)
            {
                if (dealerNatural) { outcome = HandOutcome.Push; ret = hand.Bet; }
                else
                {
                    outcome = HandOutcome.Blackjack;
                    ret = hand.Bet + decimal.Round(hand.Bet * rules.BlackjackPayoutMultiple, 2, MidpointRounding.AwayFromZero);
                }
            }
            else if (dealerNatural)
            {
                outcome = HandOutcome.Loss; // a non-natural hand loses to the dealer's natural
                ret = 0m;
            }
            else if (dealerBust || hand.Total > dealerTotal)
            {
                outcome = HandOutcome.Win;
                ret = hand.Bet * 2m;
            }
            else if (hand.Total == dealerTotal)
            {
                outcome = HandOutcome.Push;
                ret = hand.Bet;
            }
            else
            {
                outcome = HandOutcome.Loss;
                ret = 0m;
            }

            returned += ret;
            results.Add(new HandSettlement(hand.BoxIndex, outcome, hand.Bet, ret));
        }

        decimal insReturned = 0m;
        if (insuranceTaken)
        {
            staked += insuranceBet;
            // Insurance pays 2:1 on a dealer natural: the 2:1 win plus the stake back = 3× the stake.
            insReturned = dealerNatural ? insuranceBet * 3m : 0m;
            returned += insReturned;
        }

        return new RoundSettlement(results, insuranceTaken, insuranceBet, insReturned, staked, returned);
    }
}
