using System.Globalization;
using Casino.Core;
using Casino.Core.Poker;

namespace Casino.Extra;

public enum FaroKind { Card, High, Call }

/// <summary>One bet. Card: on a rank. High: the players' card is higher than the bank's. Copper turns both round. Call: the order of the last three cards, by rank.</summary>
public readonly record struct FaroBet(FaroKind Kind, decimal Amount, bool Copper, Rank Rank, Rank Second, Rank Third)
{
    public static FaroBet Card(Rank rank, decimal amount, bool copper = false) => new(FaroKind.Card, amount, copper, rank, default, default);
    public static FaroBet High(decimal amount, bool copper = false) => new(FaroKind.High, amount, copper, default, default, default);
    public static FaroBet Call(Rank bank, Rank players, Rank hock, decimal amount) => new(FaroKind.Call, amount, false, bank, players, hock);
}

/// <summary>Two cards were turned. Returned has what each bet brought back, its stake included; null = not decided, the bet stays.</summary>
public sealed record FaroTurn(Card Bank, Card Players, Card? Hock, IReadOnlyList<FaroBet> Bets, IReadOnlyList<decimal?> Returned)
{
    public bool Split => Bank.Rank == Players.Rank;
    public decimal TotalStaked => Bets.Where((_, i) => Returned[i].HasValue).Sum(b => b.Amount);
    public decimal TotalReturned => Returned.Sum(r => r ?? 0);
}

/// <summary>
/// Faro, the old bank game, see wizardofodds.com/games/faro: one deck, the first card (soda) is burned, then 25 turns of two cards. The first card of a turn is the
/// bank's and loses, the second is the players' and wins, both 1 to 1; when they are of one rank the bank takes half of the bets on it. High card: ace low, a split
/// costs half. Before the last turn the order of the three cards may be called: 4 to 1, or 2 to 1 when two of them are a pair. There is no fee on the last card of a
/// rank, so that bet is an even game. The cards are drawn turn by turn out of those that are left, each equally likely.
/// </summary>
public sealed class FaroGame
{
    public const int CallPays = 4, PairCallPays = 2, TurnsOfDeck = 25;
    public static IReadOnlyList<Card> Deck { get; } = Enumerable.Range(0, 52).Select(i => new Card((Rank)(i / 4 + 2), (Suit)(i % 4))).ToArray();
    private readonly List<Card> _left;

    public IReadOnlyList<Card> Left => _left; public Card Soda { get; }
    public int Turns => (51 - _left.Count) / 2; public bool LastTurn => _left.Count == 3; public bool Over => _left.Count < 3;

    /// <summary>A new deck; the soda is burned at once.</summary>
    public FaroGame(IRng rng) { _left = Deck.ToList(); Soda = Take(rng); }
    private FaroGame(IEnumerable<Card> left, Card soda = default) { _left = left.ToList(); Soda = soda; }
    /// <summary>The game with these cards still in the box.</summary>
    public static FaroGame Of(IEnumerable<Card> left) => new(left);
    private Card Take(IRng rng) { int i = rng.Next(0, _left.Count); var c = _left[i]; _left.RemoveAt(i); return c; }

    private Card Last() { var c = _left[0]; _left.Clear(); return c; } // no number is drawn for it

    /// <summary>What the case keeper shows.</summary>
    public int LeftOf(Rank rank) => _left.Count(c => c.Rank == rank);

    /// <summary>The orders that can be called now: none before the last turn, six for three ranks, three with a pair, none for three alike.</summary>
    public IReadOnlyList<(Rank Bank, Rank Players, Rank Hock)> Calls()
    {
        var all = new List<(Rank, Rank, Rank)>(); if (!LastTurn || _left.All(c => c.Rank == _left[0].Rank)) return all;
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (i != j) { var o = (_left[i].Rank, _left[j].Rank, _left[3 - i - j].Rank); if (!all.Contains(o)) all.Add(o); }
        return all;
    }

    public bool Takes(FaroBet b) => b.Amount > 0 && !Over && b.Kind switch { FaroKind.Card => LeftOf(b.Rank) > 0, FaroKind.High => true, _ => Calls().Contains((b.Rank, b.Second, b.Third)) };

    /// <summary>One turn. On the last one the hock is shown too.</summary>
    public FaroTurn Deal(IReadOnlyList<FaroBet> bets, IRng rng)
    {
        if (Over) throw new InvalidOperationException("The deck is over"); if (!bets.All(Takes)) throw new ArgumentException("A bet that can not be decided", nameof(bets));
        Card bank = Take(rng), players = Take(rng); Card? hock = Over ? Last() : null; return new FaroTurn(bank, players, hock, bets, bets.Select(b => Returned(b, bank, players, hock)).ToArray());
    }

    /// <summary>What a bet brings back in this turn, the stake included; null = it is not decided.</summary>
    public static decimal? Returned(FaroBet b, Card bank, Card players, Card? hock)
    {
        if (b.Kind == FaroKind.Call) { if (!(hock is Card h)) return null; bool pair = b.Rank == b.Second || b.Second == b.Third || b.Rank == b.Third; return bank.Rank == b.Rank && players.Rank == b.Second && h.Rank == b.Third ? b.Amount * (1 + (pair ? PairCallPays : CallPays)) : 0; }
        if (b.Kind == FaroKind.Card && bank.Rank != b.Rank && players.Rank != b.Rank) return null; if (bank.Rank == players.Rank) return b.Amount / 2;
        bool players_ = b.Kind == FaroKind.Card ? players.Rank == b.Rank : Height(players) > Height(bank); return players_ != b.Copper ? b.Amount * 2 : 0;
    }
    private static int Height(Card c) => c.Rank == Rank.Ace ? 1 : (int)c.Rank;

    /// <summary>The cards that are left and the soda as a short word, for friends who watch.</summary>
    public string Write() => _left.Aggregate(0UL, (m, c) => m | 1UL << ((int)c.Rank - 2) * 4 + (int)c.Suit).ToString("x", CultureInfo.InvariantCulture) + (Soda.Rank == 0 ? "" : "-" + (((int)Soda.Rank - 2) * 4 + (int)Soda.Suit).ToString(CultureInfo.InvariantCulture));
    public static FaroGame Read(string text)
    {
        var p = text.Split('-'); int soda = -1; if (p.Length > 2 || p.Length == 2 && (!int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out soda) || soda > 51)) throw new FormatException("No soda: " + text);
        if (!ulong.TryParse(p[0], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ulong m) || m >> 52 != 0) throw new FormatException("No cards: " + text);
        var left = Deck.Where((_, i) => (m >> i & 1) != 0).ToList(); if (left.Count > 0 && left.Count % 2 == 0 || left.Count is 1 or > 51) throw new FormatException("No state of the game: " + text); return new FaroGame(left, soda < 0 ? default : Deck[soda]);
    }
}
