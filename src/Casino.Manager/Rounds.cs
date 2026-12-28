using Casino.Core;
using Casino.Core.Baccarat;
using Casino.Core.Bingo;
using Casino.Core.Blackjack;
using Casino.Core.Craps;
using Casino.Core.Keno;
using Casino.Core.MoneyWheel;
using Casino.Core.Pazaak;
using Casino.Core.Poker;
using Casino.Core.Roulette;
using Casino.Core.Scoundrel;
using Casino.Core.Slots;

namespace Casino.Manager;

/// <summary>What one guest put down and got back in one round.</summary>
internal readonly record struct BetResult(decimal Stake, decimal Returned);

/// <summary>
/// Plays the rounds with the rules of Casino.Core. Call <see cref="Begin"/> once per round (it draws what the whole
/// table shares: pocket, coup, dice, balls), then <see cref="Bet"/> for every guest. Nothing is kept between rounds,
/// so a save never has to store a half-used shoe; the tables behave as with a shuffling machine.
/// </summary>
internal sealed class RoundEngine(IRng rng)
{
    // ---- What is not played out card by card, with source and edge ----

    /// <summary>Slots, rule "loose": wins are paid times this, rounded down to a cent. Core machines return about 0.94
    /// (SlotCatalog notes; RTP band of the 2D tests), so loose returns about 0.968: edge about 3 %.</summary>
    public const decimal LooseSlotFactor = 1.03m;
    /// <summary>Slots, rule "tight": 0.94 x 0.95 = about 0.893 back: edge about 11 %.</summary>
    public const decimal TightSlotFactor = 0.95m;
    /// <summary>Golden Wheel returns only 0.905 without its bonus features (SlotCatalog notes). The features are not
    /// played here; the base wins are lifted by 0.94 / 0.905 instead, to the level of the other machines.</summary>
    public const decimal WheelMachineFactor = 0.94m / 0.905m;

    /// <summary>Ultimate Hold'em. Measured by playing the Core game with the simple strategy of the 2D project's own test
    /// (UltimateHoldemTests); RoundTests.Ultimate_numbers_match_the_core_game does it again: edge 3.9 % of all stakes, 46 %
    /// of the hands won, 3.6 % even. With a win paid 2 for 1 on all stakes these chances give an edge of 4.0 %.</summary>
    public const double UltimateWin = 0.462, UltimatePush = 0.036;
    /// <summary>What a won ultimate hand gives back, as a multiple of all stakes in the hand.</summary>
    public const decimal UltimateReturn = 2.00m;

    /// <summary>Scoundrel. The 2D project's study gives about 0.69 back for typical play. These end scores and chances are
    /// a stand-in for that study's spread; the pay for a score is the real ScoundrelPayout curve. Together: 0.689.</summary>
    public static readonly (int Score, double Chance)[] ScoundrelScores =
        [(-175, 0.233), (-150, 0.20), (-130, 0.18), (-105, 0.17), (-85, 0.12), (-70, 0.07), (-35, 0.022), (0, 0.004), (20, 0.001)];

    /// <summary>Pazaak win chances of the player, from the 2D project's CLAUDE.md: about 69 % against the easy house
    /// (pays 1.40), 50.3 % against the normal one (pays 1.90). Edges 3.4 % and 4.4 %.</summary>
    public const double PazaakWinEasy = 0.69, PazaakWinNormal = 0.503;

    /// <summary>Poker: the house takes 5 % of the pot, at most $5 a hand (docs/manager-design.md).</summary>
    public const decimal PokerRake = 0.05m, PokerRakeCap = 5m;

    /// <summary>How often a guest plays a blackjack hand of 12 to 16 by gut feeling instead of the book.</summary>
    public const double BlackjackHunch = 0.25;

    // ---- What the table shares this round ----
    private int _pocket;
    private MoneyWheelSymbol _symbol;
    private BaccaratOutcome _coup;
    private readonly List<DiceRoll> _dice = new();
    private HashSet<int> _keno = [];
    private int[] _balls = [];
    private int _rollCount, _point;
    private readonly BaccaratGame _baccarat = new(rng, 8, int.MaxValue); // fresh shoe for every coup
    private readonly Shoe _shoe = new(6, 0);                              // shuffled by hand before every hand
    private static readonly BlackjackRules ThreeToTwo = BlackjackRules.VegasClassic;
    private static readonly BlackjackRules SixToFive = BlackjackRules.VegasClassic with { BlackjackPays3To2 = false };

    /// <summary>Draws the shared part of a round and says it in two or three words (empty if there is none).</summary>
    public string Begin(GameKind kind, HouseRule rule)
    {
        switch (kind)
        {
            case GameKind.Roulette:
                // Single zero: the Core wheel has 38 pockets. When it lands on 00 the spin does not count and is made
                // again, which leaves 37 pockets of equal chance: edge 1/37 = 2.70 % instead of 2/38 = 5.26 %.
                do _pocket = RouletteWheel.Spin(rng);
                while (rule == HouseRule.Friendly && _pocket == RouletteWheel.DoubleZero);
                return $"{RouletteWheel.Display(_pocket)} {RouletteWheel.ColorOf(_pocket).ToString().ToLowerInvariant()}";
            case GameKind.MoneyWheel:
                _symbol = MoneyWheel.Spin(rng).Symbol;
                int cash = MoneyWheel.CashValue(_symbol);
                return cash > 0 ? $"${cash}" : _symbol.ToString();
            case GameKind.Baccarat:
                _coup = _baccarat.PlayCoup().Outcome;
                return _coup switch { BaccaratOutcome.PlayerWin => "Player wins", BaccaratOutcome.BankerWin => "Banker wins", _ => "Tie" };
            case GameKind.Craps:
                return RollCraps();
            case GameKind.Keno:
                _keno = new HashSet<int>(Keno.Draw(rng).Numbers);
                return "20 balls drawn";
            case GameKind.Bingo:
                _balls = Bingo.DrawOrder(rng);
                return "Balls called";
            default:
                return "";
        }
    }

    /// <summary>One guest's bet. <paramref name="amount"/> is what he means to put at risk, never more than the purse.</summary>
    public BetResult Bet(GameKind kind, HouseRule rule, int variant, decimal amount, decimal purse, decimal max, bool counter = false)
    {
        switch (kind)
        {
            case GameKind.Roulette: return BetRoulette(amount);
            case GameKind.Blackjack: return BetBlackjack(rule, amount, purse, max, counter);
            case GameKind.Ultimate:
                double u = rng.NextDouble();
                return new(amount, u < UltimateWin ? Cents(amount * UltimateReturn) : u < UltimateWin + UltimatePush ? amount : 0m);
            case GameKind.Baccarat:
                double b = rng.NextDouble(); // most guests take player or banker, a few the tie
                var side = b < 0.45 ? BaccaratBet.Player : b < 0.94 ? BaccaratBet.Banker : BaccaratBet.Tie;
                return new(amount, BaccaratMath.Returned(side, _coup, amount));
            case GameKind.Craps: return BetCraps(rule, amount, purse);
            case GameKind.MoneyWheel:
                double w = rng.NextDouble(); // the small numbers are the favourites
                var symbol = w < 0.35 ? MoneyWheelSymbol.One : w < 0.60 ? MoneyWheelSymbol.Two : w < 0.80 ? MoneyWheelSymbol.Five
                    : w < 0.90 ? MoneyWheelSymbol.Ten : w < 0.97 ? MoneyWheelSymbol.Twenty : MoneyWheelSymbol.Joker;
                return new(amount, MoneyWheel.Returned(symbol, _symbol, amount));
            case GameKind.Keno:
                // The draw is uniform, so fixed picks 1..n are as good as any others.
                int spots = rng.Next(3, 8);
                return new(amount, Keno.Returned(Enumerable.Range(1, spots), _keno, amount));
            case GameKind.Bingo:
                return new(amount, Bingo.Returned(Bingo.Play(Bingo.DealCard(rng), _balls).BallsToFirstBingo, amount));
            case GameKind.Scoundrel:
                return new(amount, ScoundrelPayout.AnteReturn(amount, DrawScore()));
            case GameKind.Pazaak:
                bool easy = rule == HouseRule.Friendly;
                return new(amount, PazaakPayout.AnteReturn(amount, rng.Chance(easy ? PazaakWinEasy : PazaakWinNormal),
                    easy ? PazaakDifficulty.Easy : PazaakDifficulty.Normal));
            case GameKind.Slot: return BetSlot(rule, variant, amount, max);
            default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "Poker is settled between the guests.");
        }
    }

    public static decimal Cents(decimal amount) => Math.Floor(amount * 100m) / 100m;

    public static decimal RakeFor(decimal pot) => Math.Min(PokerRakeCap, Cents(pot * PokerRake));

    private int DrawScore()
    {
        double r = rng.NextDouble();
        foreach (var (score, chance) in ScoundrelScores)
            if ((r -= chance) < 0) return score;
        return ScoundrelScores[0].Score;
    }

    // ---- Roulette ----
    private BetResult BetRoulette(decimal amount)
    {
        double r = rng.NextDouble();
        var bet = r < 0.22 ? RouletteBet.Red(amount) : r < 0.44 ? RouletteBet.Black(amount)
            : r < 0.52 ? RouletteBet.Odd(amount) : r < 0.60 ? RouletteBet.Even(amount)
            : r < 0.72 ? RouletteBet.Dozen(rng.Next(1, 4), amount) : r < 0.80 ? RouletteBet.Column(rng.Next(1, 4), amount)
            : r < 0.90 ? RouletteBet.Street(rng.Next(0, 12) * 3 + 1, amount) : RouletteBet.StraightUp(rng.Next(1, 37), amount);
        return new(amount, RouletteTable.Settle([bet], _pocket).TotalReturned);
    }

    // ---- Craps: line bets, with free odds where the house allows them ----
    private string RollCraps()
    {
        _dice.Clear();
        _point = 0;
        while (true)
        {
            var roll = DiceRoll.Roll(rng);
            _dice.Add(roll);
            _rollCount = _dice.Count;
            if (_point == 0)
            {
                if (CrapsMath.PassComeOut(roll.Total) != ComeOutResult.PointSet) return $"{roll.Total} on the first roll";
                _point = roll.Total;
            }
            else if (roll.Total == _point) return $"Point {_point} made";
            else if (roll.Total == 7) return "Seven out";
        }
    }

    /// <summary>House rule: full odds (3, 4 or 5 times), single odds, or none. Odds bets are fair, so the more of the
    /// guest's money rides on them the less the house keeps. Edge on all stakes about 0.4 / 0.8 / 1.4 %.</summary>
    private BetResult BetCraps(HouseRule rule, decimal amount, decimal purse)
    {
        // The guest splits what he wants to risk between the line and the odds behind it.
        decimal line = rule switch { HouseRule.Friendly => amount * 0.4m, HouseRule.Harsh => amount, _ => amount * 0.6m };
        line = Math.Max(1m, Math.Floor(line));
        bool pass = rng.Chance(0.8);
        var table = new CrapsTable();
        table.PlaceBet(pass ? CrapsBetType.PassLine : CrapsBetType.DontPass, line);
        decimal stake = 0m, returned = 0m;
        for (int i = 0; i < _rollCount; i++)
        {
            if (i == 1 && rule != HouseRule.Harsh)
            {
                decimal odds = Math.Min(purse - line, rule == HouseRule.Friendly ? line * CrapsTable.MaxOddsMultiple(_point) : line);
                if (odds >= 1m) { if (pass) table.SetPassOdds(Math.Floor(odds)); else table.SetDontPassOdds(Math.Floor(odds)); }
            }
            var result = table.Roll(_dice[i]);
            stake += result.TotalStaked;
            returned += result.TotalReturned;
        }
        return new(stake, returned);
    }

    // ---- Blackjack: 6 decks, dealer stands on all 17s, late surrender; 3:2 or 6:5 on a natural ----
    private BetResult BetBlackjack(HouseRule rule, decimal amount, decimal purse, decimal max, bool counter)
    {
        _shoe.Shuffle(rng);
        if (counter)
        {
            // A counter joins at a random depth of the shoe and really has seen the cards that are gone (hi-lo).
            int seen = rng.Next(0, 235), count = 0;
            for (int i = 0; i < seen; i++)
            {
                int v = BlackjackHand.BlackjackValue(_shoe.Deal());
                count += v <= 6 ? 1 : v >= 10 ? -1 : 0;
            }
            double trueCount = count / (_shoe.Remaining / 52.0);
            if (trueCount >= 1) amount = Math.Min(Math.Min(max, purse), amount * (trueCount >= 3 ? 12 : trueCount >= 2 ? 8 : 3));
        }

        var game = new BlackjackGame(rule == HouseRule.Harsh ? SixToFive : ThreeToTwo, _shoe, rng);
        game.Start([amount]);
        if (game.InsuranceOffered) game.TakeInsurance(!counter && purse >= amount * 1.5m && rng.Chance(BlackjackHunch));
        while (game.Phase == BlackjackPhase.PlayerActions)
        {
            var hand = game.CurrentHand!;
            bool canPayMore = purse - game.CommittedStake >= hand.Bet;
            game.Act(Choose(game, hand, canPayMore, counter));
        }
        var s = game.Settle();
        return new(s.TotalStaked, s.TotalReturned);
    }

    /// <summary>Simple basic strategy, with a hunch now and then on the hard hands that hurt.</summary>
    private BlackjackAction Choose(BlackjackGame game, BlackjackHand hand, bool canPayMore, bool counter)
    {
        int up = BlackjackHand.BlackjackValue(game.DealerUpcard), total = hand.Total;
        var options = game.ActionOptions();
        bool soft = hand.IsSoft;

        if (canPayMore && options.Contains(BlackjackAction.Split))
        {
            int card = BlackjackHand.BlackjackValue(hand.Cards[0]);
            if (card switch { 11 or 8 => true, 2 or 3 or 7 => up <= 7, 6 => up <= 6, 9 => up is not (7 or 10 or 11), _ => false })
                return BlackjackAction.Split;
        }
        if (!soft && options.Contains(BlackjackAction.Surrender) && (total == 16 && up >= 9 || total == 15 && up == 10))
            return BlackjackAction.Surrender;
        if (canPayMore && options.Contains(BlackjackAction.Double))
        {
            bool dbl = soft ? total is >= 13 and <= 18 && up is 5 or 6 || total is 17 or 18 && up is 3 or 4
                : total == 11 && up <= 10 || total == 10 && up <= 9 || total == 9 && up is >= 3 and <= 6;
            if (dbl) return BlackjackAction.Double;
        }
        bool hit = soft ? total <= 17 || total == 18 && up >= 9
            : total <= 11 || total == 12 && up is < 4 or > 6 || total is >= 13 and <= 16 && up >= 7;
        if (!counter && !soft && total is >= 12 and <= 16 && rng.Chance(BlackjackHunch)) hit = !hit;
        return hit ? BlackjackAction.Hit : BlackjackAction.Stand;
    }

    // ---- Slots ----
    private static readonly (decimal Total, decimal Denomination, int Level)[][] SlotBets = SlotCatalog.All.Select(m =>
        m.Denominations.SelectMany(d => Enumerable.Range(1, m.MaxBetLevel).Select(l => (m.TotalBet(d, l), d, l)))
            .OrderBy(x => x.Item1).ToArray()).ToArray();

    /// <summary>Every bet a machine has, smallest first.</summary>
    public static IEnumerable<decimal> BetsOf(int variant) => SlotBets[variant % SlotBets.Length].Select(b => b.Total).Distinct();
    public static int SlotKinds => SlotCatalog.All.Count;

    public static SlotMachine Machine(int variant) => SlotCatalog.All[variant % SlotCatalog.All.Count];

    /// <summary>The bet a machine really offers that comes closest below the wish, inside the limits. 0 if there is none.</summary>
    public static decimal SlotStake(int variant, decimal wish, decimal min, decimal max) => FindSlotBet(variant, wish, min, max).Total;

    private static (decimal Total, decimal Denomination, int Level) FindSlotBet(int variant, decimal wish, decimal min, decimal max)
    {
        (decimal Total, decimal, int) best = default;
        foreach (var bet in SlotBets[variant % SlotBets.Length])
        {
            if (bet.Total < min) continue;
            if (bet.Total > max || best.Total > 0 && bet.Total > wish) break;
            best = bet;
        }
        return best;
    }

    private BetResult BetSlot(HouseRule rule, int variant, decimal amount, decimal max)
    {
        var machine = Machine(variant);
        var (total, denomination, level) = FindSlotBet(variant, amount, 0m, max);
        var spin = SlotEngine.Spin(machine, rng, denomination, level);
        decimal factor = rule switch { HouseRule.Friendly => LooseSlotFactor, HouseRule.Harsh => TightSlotFactor, _ => 1m };
        if (machine.BonusWheel is not null) factor *= WheelMachineFactor;
        return new(total, factor == 1m ? Cents(spin.TotalWin) : Cents(spin.TotalWin * factor));
    }
}
