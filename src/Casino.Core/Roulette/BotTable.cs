namespace Casino.Core.Roulette;

/// <summary>
/// The living roster of ambient bots seated around the player. A roulette table seats six;
/// the human holds one seat, so up to <see cref="MaxSeats"/> bots fill the rest. Bots arrive,
/// place visible coloured wagers, and leave when they bust, win big, or lose interest — new
/// ones drift in to take empty seats — a small, fully deterministic (IRng-driven) simulation
/// of the churn at a real table. Each seated bot is guaranteed a colour distinct from every
/// other bot and from the player.
/// </summary>
public sealed class BotTable
{
    /// <summary>Bots can fill at most five of the six seats; the sixth is the player's.</summary>
    public const int MaxSeats = 5;

    private static readonly string[] NamePool =
        { "Vinny", "Lola", "Ace", "Mabel", "Rex", "Ginny", "Sal", "Dot", "Duke", "Pearl", "Moe", "Faye" };

    private readonly IRng _rng;
    private readonly List<AmbientBot> _seats = new();
    private string _playerColor;

    /// <summary>The bots currently at the table, in seating order.</summary>
    public IReadOnlyList<AmbientBot> Seats => _seats;

    public BotTable(IRng rng, string playerColor)
    {
        _rng = rng;
        _playerColor = playerColor;
        Seat(_rng.Next(2, MaxSeats + 1)); // open with 2..5 bots already playing
        foreach (var bot in _seats) bot.DecideWagers(_rng);
    }

    /// <summary>Settle every seated bot against the pocket the wheel produced, then let bots
    /// leave and new ones arrive, and lay down fresh wagers for the next round. Call once per
    /// completed spin (after the human's round is settled).</summary>
    public void AdvanceRound(int pocket)
    {
        foreach (var bot in _seats) bot.SettleCurrent(pocket);
        _seats.RemoveAll(b => b.WantsToLeave(_rng));

        // Trickle new players into empty seats so the table never sits deserted for long.
        int free = MaxSeats - _seats.Count;
        for (int i = 0; i < free; i++)
            if (_seats.Count == 0 || _rng.Next(0, 100) < 45) Seat(1);

        foreach (var bot in _seats) bot.DecideWagers(_rng);
    }

    /// <summary>Adopt the player's chosen colour, recolouring any seated bot that was using it
    /// so no two participants ever share a colour.</summary>
    public void SetPlayerColor(string playerColor)
    {
        _playerColor = playerColor;
        foreach (var bot in _seats.Where(b => b.ColorHex == playerColor).ToList())
        {
            string? free = FreeColor();
            if (free is not null) bot.Recolor(free);
        }
    }

    private void Seat(int n)
    {
        for (int i = 0; i < n && _seats.Count < MaxSeats; i++)
        {
            string? color = FreeColor();
            if (color is null) break; // palette exhausted (shouldn't happen for six seats)
            _seats.Add(AmbientBot.Roll(_rng, FreeName(), color));
        }
    }

    private string? FreeColor()
    {
        var used = new HashSet<string>(_seats.Select(b => b.ColorHex)) { _playerColor };
        var free = ChipPalette.Colors.Where(c => !used.Contains(c)).ToList();
        return free.Count == 0 ? null : free[_rng.Next(0, free.Count)];
    }

    private string FreeName()
    {
        var used = new HashSet<string>(_seats.Select(b => b.Name));
        var free = NamePool.Where(n => !used.Contains(n)).ToList();
        return free.Count == 0 ? $"Guest {_rng.Next(1, 100)}" : free[_rng.Next(0, free.Count)];
    }
}
