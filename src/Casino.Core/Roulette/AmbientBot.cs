namespace Casino.Core.Roulette;

/// <summary>How flush a bot is — sets its bankroll, its stake sizes, and how greedy it is.</summary>
public enum WealthTier { HighRoller, Regular, ShortStack }

/// <summary>
/// One computer player seated at the roulette table. A bot arrives with a bankroll, places
/// its own visible coloured wagers on the shared layout each round, and eventually gets up —
/// busted, ahead and happy, or simply bored. It plays purely for atmosphere: its bets are
/// settled against the same pocket the wheel produced but never touch the human's outcome.
/// All randomness is injected (<see cref="IRng"/>) so a whole table is reproducible in tests.
/// </summary>
public sealed class AmbientBot
{
    public string Name { get; }
    /// <summary>The bot's assigned wheel-check colour (hex, from <see cref="ChipPalette"/>).</summary>
    public string ColorHex { get; private set; }
    public WealthTier Tier { get; }
    public decimal Purse { get; private set; }
    public decimal InitialPurse { get; }
    public int RoundsPlayed { get; private set; }

    /// <summary>The wagers the bot has on the layout right now (before the current spin settles).</summary>
    public IReadOnlyList<BotWager> CurrentWagers { get; private set; } = Array.Empty<BotWager>();

    public decimal LastNet { get; private set; }
    public string LastBetDescription { get; private set; } = "—";
    /// <summary>Why the bot left, once it has (for a flavour line); empty while seated.</summary>
    public string LeaveReason { get; private set; } = "";

    private readonly int _patience;         // rounds before it gets bored and leaves
    private readonly decimal _cashOutTarget; // purse at which it quits while ahead
    private readonly decimal[] _stakeMenu;   // the chip sizes this bot bets in

    public AmbientBot(string name, string colorHex, WealthTier tier, decimal purse,
        int patience, decimal cashOutTarget, decimal[] stakeMenu)
    {
        Name = name;
        ColorHex = colorHex;
        Tier = tier;
        Purse = purse;
        InitialPurse = purse;
        _patience = patience;
        _cashOutTarget = cashOutTarget;
        _stakeMenu = stakeMenu;
    }

    /// <summary>The smallest chip this bot will bet — also its "can I still play?" threshold.</summary>
    public decimal MinStake => _stakeMenu.Min();

    /// <summary>Roll a fresh bot of a random wealth tier with the given identity/colour.</summary>
    public static AmbientBot Roll(IRng rng, string name, string colorHex)
    {
        int t = rng.Next(0, 10);
        WealthTier tier = t < 2 ? WealthTier.HighRoller : t < 7 ? WealthTier.Regular : WealthTier.ShortStack;
        (decimal purse, decimal[] menu, decimal greed) = tier switch
        {
            WealthTier.HighRoller => (1500m + rng.Next(0, 16) * 100m, new[] { 25m, 50m, 100m }, 1.4m),
            WealthTier.Regular    => (300m + rng.Next(0, 11) * 50m,  new[] { 5m, 10m, 25m },   1.8m),
            _                     => (40m + rng.Next(0, 9) * 10m,    new[] { 1m, 5m },         2.4m),
        };
        int patience = rng.Next(4, 13);
        return new AmbientBot(name, colorHex, tier, purse, patience, purse * greed, menu);
    }

    /// <summary>Choose this round's wagers, spending at most the current purse. Deterministic
    /// under the injected RNG. Bets only the "big" spots so each chip maps to one visible cell.</summary>
    public void DecideWagers(IRng rng)
    {
        var wagers = new List<BotWager>();
        decimal budget = Purse;
        if (budget >= MinStake)
        {
            int count = Tier switch
            {
                WealthTier.HighRoller => rng.Next(2, 5),
                WealthTier.Regular    => rng.Next(1, 4),
                _                     => rng.Next(1, 3),
            };
            for (int i = 0; i < count; i++)
            {
                decimal stake = _stakeMenu[rng.Next(0, _stakeMenu.Length)];
                if (stake > budget) stake = MinStake;
                if (stake > budget) break;
                wagers.Add(RollWager(rng, stake));
                budget -= stake;
            }
        }
        CurrentWagers = wagers;
    }

    private static BotWager RollWager(IRng rng, decimal stake) => rng.Next(0, 10) switch
    {
        0 => new BotWager(BotBetKind.StraightUp, rng.Next(0, 37), stake), // 0..36
        1 => new BotWager(BotBetKind.Red, 0, stake),
        2 => new BotWager(BotBetKind.Black, 0, stake),
        3 => new BotWager(BotBetKind.Even, 0, stake),
        4 => new BotWager(BotBetKind.Odd, 0, stake),
        5 => new BotWager(BotBetKind.Low, 0, stake),
        6 => new BotWager(BotBetKind.High, 0, stake),
        7 => new BotWager(BotBetKind.Dozen, rng.Next(1, 4), stake),
        8 => new BotWager(BotBetKind.Column, rng.Next(1, 4), stake),
        _ => new BotWager(BotBetKind.StraightUp, rng.Next(0, 37), stake),
    };

    /// <summary>Settle the wagers currently on the layout against the pocket the wheel produced,
    /// bank the result, and count the round. Returns the bot's signed net for the round.</summary>
    public decimal SettleCurrent(int pocket)
    {
        decimal net = 0m;
        if (CurrentWagers.Count > 0)
        {
            var bets = CurrentWagers.Select(w => w.ToBet()).ToList();
            var settlement = RouletteTable.Settle(bets, pocket);
            net = settlement.Net;
            Purse += net;
            if (Purse < 0m) Purse = 0m;
            LastNet = net;
            LastBetDescription = bets.Count == 1 ? bets[0].Description : $"{bets.Count} bets";
            RoundsPlayed++;
        }
        return net;
    }

    /// <summary>After a settled round, decide whether the bot gets up from the table. Broke bots
    /// bust out, bots that have hit their target cash out, patient runs end in boredom, and there
    /// is a small random chance of simply wandering off — the rhythm of a real table.</summary>
    public bool WantsToLeave(IRng rng)
    {
        if (Purse < MinStake) { LeaveReason = "busted out"; return true; }
        if (Purse >= _cashOutTarget) { LeaveReason = "cashed out big"; return true; }
        if (RoundsPlayed >= _patience) { LeaveReason = "called it a night"; return true; }
        if (rng.Next(0, 100) < 7) { LeaveReason = "wandered off"; return true; }
        return false;
    }

    /// <summary>Re-issue the bot a new wheel-check colour (used when the player picks a colour a
    /// seated bot is already using).</summary>
    internal void Recolor(string colorHex) => ColorHex = colorHex;
}
