using System.Collections.Generic;
using Casino.Core.Poker;

namespace Casino.Net
{
    public enum TableKind { Roulette, Craps, MoneyWheel, Baccarat, Keno, Bingo, Blackjack, Ultimate, Holdem, Pazaak, Race }
    /// <summary>Waiting: nobody has bet yet. Betting: the clock runs. Insurance and Turns: players decide. Running: ball, dice or cards are on the way, the result is fixed. Result: paid.</summary>
    public enum TablePhase { Waiting, Betting, Insurance, Turns, Running, Result }

    /// <summary>One bet on the felt. A and B say where (see each game), Extra is the odds behind it at craps.</summary>
    public struct BetState { public int A, B; public decimal Amount, Extra; }
    public struct RowCard { public int Card, Value; }
    /// <summary>One step of a hand of Hold'em: who, what (codes of SharedHoldem), how many cards lay on the board, the chips put in, and the bet of this street after it.</summary>
    public struct ActState { public int Seat, Did, Board; public decimal Put, To; public bool AllIn; }

    /// <summary>Cards as numbers: suit * 13 + rank - 2. <see cref="Back"/> is a card this player may not see.</summary>
    public static class Cards
    {
        public const int Back = 52;
        public static int Code(Card c) => (int)c.Suit * 13 + (int)c.Rank - 2;
        public static Card Card(int code) => new Card((Rank)(code % 13 + 2), (Suit)(code / 13));
    }

    public sealed class HandState
    {
        public List<int> Cards = new List<int>(); public decimal Bet; public bool Done, Doubled, Surrendered;
        /// <summary>Blackjack after the round: 1 + HandOutcome, before that 0.</summary>
        public int Outcome;
        internal static void Io(Pack p, ref HandState h) => p.New(ref h, Body);
        private static void Body(Pack p, ref HandState h) { p.Ints(ref h.Cards, 24, 0, 52); p.Money(ref h.Bet); p.Bool(ref h.Done); p.Bool(ref h.Doubled); p.Bool(ref h.Surrendered); p.Int(ref h.Outcome, 0, 9); }
    }

    public sealed class SeatState
    {
        /// <summary>Player number, 0 = free or a bot.</summary>
        public int Player; public bool Bot, Away, Ready, Leaving; public string Name = "";
        /// <summary>Money of this seat on the table now.</summary>
        public decimal Stake;
        /// <summary>The last round of this seat, valid in the phase Result.</summary>
        public decimal Staked, Returned;
        /// <summary>Chips in front (Hold'em).</summary>
        public decimal Stack;
        public List<BetState> Bets = new List<BetState>(); public List<HandState> Hands = new List<HandState>();
        /// <summary>Keno: the ticket. Bingo: the card. Pazaak: cards in the hand (255 = hidden).</summary>
        public List<int> Numbers = new List<int>();
        /// <summary>Pazaak: the cards on the table.</summary>
        public List<RowCard> Row = new List<RowCard>();
        /// <summary>What the seat did last (codes of the game, 0 = nothing yet) and with how much money.</summary>
        public int Did; public decimal DidAmount; public int Sets; public bool Out, AllIn;

        internal static void Io(Pack p, ref SeatState s) => p.New(ref s, Body);
        private static void Body(Pack p, ref SeatState s)
        {
            p.Int(ref s.Player, 0, 255); p.Bool(ref s.Bot); p.Bool(ref s.Away); p.Bool(ref s.Ready); p.Bool(ref s.Leaving); p.Str(ref s.Name, NetRules.NameLength); p.Money(ref s.Stake); p.Money(ref s.Staked); p.Money(ref s.Returned); p.Money(ref s.Stack);
            p.List(ref s.Bets, SharedTable.MostSpots, Bet); p.List(ref s.Hands, 8, HandState.Io); p.Ints(ref s.Numbers, 25, 0, 255); p.List(ref s.Row, 12, Card);
            p.Int(ref s.Did, 0, 20); p.Money(ref s.DidAmount); p.Int(ref s.Sets, 0, 9); p.Bool(ref s.Out); p.Bool(ref s.AllIn);
        }
        private static void Bet(Pack p, ref BetState b) { p.Int(ref b.A, 0, 255); p.Int(ref b.B, 0, 65535); p.Money(ref b.Amount); p.Money(ref b.Extra); }
        private static void Card(Pack p, ref RowCard c) { p.Int(ref c.Card, 0, 255); p.Int(ref c.Value, -100, 100); }
    }

    /// <summary>All that one player may know about a table. Sent anew after every change; compare with the last one to see what to move.</summary>
    public sealed class TableState
    {
        public int Index; public TableKind Kind; public TablePhase Phase;
        /// <summary>Goes up when a decision is over. An action with an older step is refused.</summary>
        public int Step; public int Round;
        /// <summary>Host time in ms at which this phase or turn ends, 0 = no clock. See NetClient.SecondsLeft.</summary>
        public uint Until;
        /// <summary>Seat (and its hand) whose turn it is, -1 = nobody or everybody.</summary>
        public int Turn = -1, TurnHand = -1;
        /// <summary>Craps: the point, 0 = come-out.</summary>
        public int Point;
        /// <summary>Craps: the shooter. Hold'em: the dealer button.</summary>
        public int Button = -1;
        public decimal Pot;
        public List<SeatState> Seats = new List<SeatState>(); public List<int> Dealer = new List<int>(), Board = new List<int>();
        /// <summary>The result: pocket; dice; wheel slot; keno numbers; bingo balls in order.</summary>
        public List<int> Numbers = new List<int>(); public List<int> History = new List<int>();
        /// <summary>What the player who receives this may do now (codes of the game), and the limits of a raise.</summary>
        public List<int> Choices = new List<int>(); public decimal Call, MinRaise, MaxRaise;
        public string Rules = "";
        /// <summary>Hold'em: the last steps of this hand, blinds first; ActsFrom = how many came before them.</summary>
        public List<ActState> Acts = new List<ActState>(); public int ActsFrom; internal const int MostActs = 40;
        private static void Act(Pack p, ref ActState a) { p.Int(ref a.Seat, 0, 20); p.Int(ref a.Did, 0, 20); p.Int(ref a.Board, 0, 5); p.Money(ref a.Put); p.Money(ref a.To); p.Bool(ref a.AllIn); }

        internal void Io(Pack p)
        {
            p.Int(ref Index, 0, 255); p.Enum(ref Kind, (int)TableKind.Race); p.Enum(ref Phase, (int)TablePhase.Result); p.Int(ref Step, 0, int.MaxValue); p.Int(ref Round, 0, int.MaxValue); p.UInt(ref Until);
            p.Int(ref Turn, -1, 20); p.Int(ref TurnHand, -1, 20); p.Int(ref Point, 0, 12); p.Int(ref Button, -1, 20); p.Money(ref Pot); p.List(ref Seats, 12, SeatState.Io); p.Ints(ref Dealer, 24, 0, 52); p.Ints(ref Board, 5, 0, 52);
            p.Ints(ref Numbers, 75, 0, 255); p.Ints(ref History, 24, 0, 255); p.Ints(ref Choices, 12, 0, 20); p.Money(ref Call); p.Money(ref MinRaise); p.Money(ref MaxRaise); p.Str(ref Rules, NetRules.PlaceLength); p.List(ref Acts, MostActs, Act); p.Int(ref ActsFrom, 0, int.MaxValue);
        }
    }

    /// <summary>Who sits where, for everybody in the room.</summary>
    public sealed class TableInfo
    {
        public int Index; public string Id = ""; public TableKind Kind; public List<int> Seats = new List<int>();
        internal void Io(Pack p) { p.Int(ref Index, 0, 255); p.Str(ref Id, NetRules.PlaceLength); p.Enum(ref Kind, (int)TableKind.Race); p.Ints(ref Seats, 12, 0, 255); }
    }
}
