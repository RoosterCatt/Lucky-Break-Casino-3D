using Casino.Core;
using Casino.Core.Poker;

namespace Casino.Extra;

/// <summary>Tie = the two cards are equal and the player decides.</summary>
public enum WarState { Betting, Tie, Done }
public enum WarEnd { Won, Lost, GaveUp, WarWon, WarLost }

/// <summary>What one bet brought back, the stake included.</summary>
public readonly record struct WarBet(decimal Staked, decimal Returned) { public decimal Profit => Returned - Staked; }

public sealed record WarResult(WarEnd End, WarBet Main, WarBet Raise, WarBet Tie)
{
    public decimal TotalStaked => Main.Staked + Raise.Staked + Tie.Staked;
    public decimal TotalReturned => Main.Returned + Raise.Returned + Tie.Returned;
    public decimal NetProfit => TotalReturned - TotalStaked;
}

/// <summary>
/// Casino War: one card each from six decks that are mixed after every round, ace high, suits do not count. The common table without a bonus, see
/// wizardofodds.com/games/casino-war: a win pays 1 to 1. On a tie the player gives up half the bet, or goes to war with a second bet of the same size: three cards
/// are burned, one more card each, and an equal or higher card wins 1 to 1 on the second bet while the first comes back. So a tie after a tie is simply won by the
/// player. The side bet on a tie of the first two cards pays 10 to 1.
/// </summary>
public sealed class WarGame
{
    public const int Decks = 6, TiePays = 10;
    /// <summary>All cards of the six decks in order; Draw picks places in it.</summary>
    public static IReadOnlyList<Card> Shoe { get; } = Enumerable.Range(0, 52 * Decks).Select(i => new Card((Rank)(i % 52 / 4 + 2), (Suit)(i % 4))).ToArray();
    private Card[] _next = Array.Empty<Card>(); // player, dealer, three to burn, player, dealer

    public WarState State { get; private set; } public decimal Bet { get; private set; } public decimal TieBet { get; private set; } public decimal Raise { get; private set; }
    public Card? Player { get; private set; } public Card? Dealer { get; private set; } public Card? WarPlayer { get; private set; } public Card? WarDealer { get; private set; } public IReadOnlyList<Card> Burned { get; private set; } = Array.Empty<Card>();
    public WarResult? Result { get; private set; } public decimal TotalWagered => Bet + TieBet + Raise;

    /// <summary>Different places of the shoe, each free place equally likely. One number a card, so that a round stays short for friends who watch.</summary>
    public static int[] Draw(int count, IRng rng)
    {
        var got = new int[count]; var taken = new List<int>(count);
        for (int k = 0; k < count; k++) { int at = rng.Next(0, Shoe.Count - k), i = 0; while (i < taken.Count && at >= taken[i]) { at++; i++; } taken.Insert(i, at); got[k] = at; }
        return got;
    }

    public void Deal(decimal bet, decimal tieBet, IRng rng)
    {
        if (State == WarState.Tie) throw new InvalidOperationException("The round is not over"); if (bet <= 0) throw new ArgumentOutOfRangeException(nameof(bet)); if (tieBet < 0) throw new ArgumentOutOfRangeException(nameof(tieBet));
        _next = Draw(7, rng).Select(i => Shoe[i]).ToArray(); Player = _next[0]; Dealer = _next[1]; WarPlayer = WarDealer = null; Burned = Array.Empty<Card>(); Bet = bet; TieBet = tieBet; Raise = 0; Result = null;
        if (_next[0].Rank == _next[1].Rank) State = WarState.Tie; else { State = WarState.Done; Result = Settle(_next[0], _next[1], false, default, default, bet, tieBet); }
    }
    /// <summary>After a tie: to war with a second bet as high as the first, or give up half the bet.</summary>
    public WarResult Decide(bool war)
    {
        if (State != WarState.Tie) throw new InvalidOperationException("Nothing to decide"); State = WarState.Done;
        if (war) { Raise = Bet; Burned = new[] { _next[2], _next[3], _next[4] }; WarPlayer = _next[5]; WarDealer = _next[6]; }
        return Result = Settle(_next[0], _next[1], war, _next[5], _next[6], Bet, TieBet);
    }

    /// <summary>What every bet brings. war, you2 and dealer2 count only when the first two cards are equal.</summary>
    public static WarResult Settle(Card you, Card dealer, bool war, Card you2, Card dealer2, decimal bet, decimal tieBet)
    {
        if (you.Rank != dealer.Rank) { bool won = you.Rank > dealer.Rank; return new WarResult(won ? WarEnd.Won : WarEnd.Lost, new WarBet(bet, won ? bet * 2 : 0), default, new WarBet(tieBet, 0)); }
        var tie = new WarBet(tieBet, tieBet * (TiePays + 1)); if (!war) return new WarResult(WarEnd.GaveUp, new WarBet(bet, bet / 2), default, tie);
        bool mine = you2.Rank >= dealer2.Rank; return new WarResult(mine ? WarEnd.WarWon : WarEnd.WarLost, new WarBet(bet, mine ? bet : 0), new WarBet(bet, mine ? bet * 2 : 0), tie);
    }
}
