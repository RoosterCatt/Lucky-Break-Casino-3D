using Casino.Core;
using Casino.Core.Baccarat;
using Casino.Core.Bingo;
using Casino.Core.Blackjack;
using Casino.Core.Craps;
using Casino.Core.Keno;
using Casino.Core.MoneyWheel;
using Casino.Core.Pazaak;
using Casino.Core.Roulette;
using Casino.Core.Slots;

namespace Casino.Mob.Tests;

/// <summary>Plays real rounds with the rules of Casino.Core, so that the fairness numbers are about the real games.</summary>
internal sealed class Tables(IRng rng)
{
    private readonly Shoe _shoe = new(6, 78);
    private readonly BaccaratGame _baccarat = new(rng, 8, 60);
    private double _running;
    public double TrueCount => _shoe.ShouldShuffleForNewRound ? 0 : _running / (_shoe.Remaining / 52.0);

    public RoundSeen Play(Game game, decimal bet)
    {
        decimal stake = bet, back;
        double? count = null;
        Odds? odds = null;
        switch (game)
        {
            case Game.Roulette:
                int pocket = RouletteWheel.Spin(rng);
                RouletteBet b;
                double r = rng.NextDouble();
                if (r < 0.7) { b = RouletteBet.Red(bet); odds = Odds.RouletteBet(1); }
                else if (r < 0.9) { b = RouletteBet.Dozen(1, bet); odds = Odds.RouletteBet(2); }
                else { b = RouletteBet.StraightUp(17, bet); odds = Odds.RouletteBet(35); }
                back = RouletteTable.Settle([b], pocket).TotalReturned;
                break;
            case Game.Baccarat:
                back = BaccaratMath.Returned(rng.NextDouble() < 0.5 ? BaccaratBet.Player : BaccaratBet.Banker, _baccarat.PlayCoup().Outcome, bet);
                break;
            case Game.Craps:
                var table = new CrapsTable();
                table.PlaceBet(CrapsBetType.PassLine, bet);
                stake = 0; back = 0;
                while (true)
                {
                    var res = table.Roll(DiceRoll.Roll(rng));
                    stake += res.TotalStaked; back += res.TotalReturned;
                    if (res.TotalStaked > 0) break;
                }
                break;
            case Game.MoneyWheel:
                var on = rng.NextDouble() switch { < 0.4 => MoneyWheelSymbol.One, < 0.7 => MoneyWheelSymbol.Five, < 0.9 => MoneyWheelSymbol.Ten, _ => MoneyWheelSymbol.Twenty };
                back = MoneyWheel.Returned(on, MoneyWheel.Spin(rng).Symbol, bet);
                break;
            case Game.Keno: back = Keno.Returned(Enumerable.Range(1, rng.Next(3, 8)), new HashSet<int>(Keno.Draw(rng).Numbers), bet); break;
            case Game.Bingo: back = Bingo.Returned(Bingo.Play(Bingo.DealCard(rng), Bingo.DrawOrder(rng)).BallsToFirstBingo, bet); break;
            case Game.Pazaak: back = PazaakPayout.AnteReturn(bet, rng.NextDouble() < 0.503, PazaakDifficulty.Normal); break;
            case Game.Slot:
                var machine = SlotCatalog.All[rng.Next(0, SlotCatalog.All.Count)];
                var spin = SlotEngine.Spin(machine, rng, machine.Denominations[0], 1);
                decimal unit = machine.TotalBet(machine.Denominations[0], 1);
                back = spin.TotalWin / unit * bet; // the same machine at the wanted stake
                break;
            case Game.Blackjack: return Hand(_ => bet, true, out _);
            default: throw new ArgumentOutOfRangeException(nameof(game));
        }
        return new RoundSeen { Game = game, PlotId = "t", Stake = stake, Returned = back, Count = count, Odds = odds };
    }

    /// <summary>A hand from a shoe that is played down; the bet may follow the count.</summary>
    public RoundSeen Hand(Func<double, decimal> betFor, bool basic, out double count)
    {
        if (_shoe.ShouldShuffleForNewRound) { _shoe.Shuffle(rng); _running = 0; }
        count = _running / (_shoe.Remaining / 52.0);
        decimal bet = betFor(count);
        var g = new BlackjackGame(BlackjackRules.VegasClassic, _shoe, rng);
        g.Start([bet]);
        if (g.InsuranceOffered) g.TakeInsurance(false);
        while (g.Phase == BlackjackPhase.PlayerActions) g.Act(Choose(g, g.CurrentHand!));
        var s = g.Settle();
        void See(Casino.Core.Poker.Card c) { int v = BlackjackHand.BlackjackValue(c); _running += v <= 6 ? 1 : v >= 10 ? -1 : 0; }
        foreach (var h in g.Hands) foreach (var c in h.Cards) See(c);
        foreach (var c in g.Dealer.Cards) See(c);
        return new RoundSeen { Game = Game.Blackjack, PlotId = "bj", Stake = s.TotalStaked, Returned = s.TotalReturned, OpeningBet = bet, Count = count };
    }

    private static BlackjackAction Choose(BlackjackGame game, BlackjackHand hand)
    {
        int up = BlackjackHand.BlackjackValue(game.DealerUpcard), total = hand.Total;
        var options = game.ActionOptions();
        bool soft = hand.IsSoft;
        if (options.Contains(BlackjackAction.Split))
        {
            int card = BlackjackHand.BlackjackValue(hand.Cards[0]);
            if (card switch { 11 or 8 => true, 2 or 3 or 7 => up <= 7, 6 => up <= 6, 9 => up is not (7 or 10 or 11), _ => false }) return BlackjackAction.Split;
        }
        if (!soft && options.Contains(BlackjackAction.Surrender) && (total == 16 && up >= 9 || total == 15 && up == 10)) return BlackjackAction.Surrender;
        if (options.Contains(BlackjackAction.Double) && (soft ? total is >= 13 and <= 18 && up is 5 or 6 || total is 17 or 18 && up is 3 or 4
            : total == 11 && up <= 10 || total == 10 && up <= 9 || total == 9 && up is >= 3 and <= 6)) return BlackjackAction.Double;
        bool hit = soft ? total <= 17 || total == 18 && up >= 9 : total <= 11 || total == 12 && up is < 4 or > 6 || total is >= 13 and <= 16 && up >= 7;
        return hit ? BlackjackAction.Hit : BlackjackAction.Stand;
    }
}
