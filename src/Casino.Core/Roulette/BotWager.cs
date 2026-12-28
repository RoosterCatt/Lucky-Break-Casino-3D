namespace Casino.Core.Roulette;

/// <summary>
/// The families of bet a bot can place. Deliberately limited to the "big" spots that render
/// as their own clickable cell on the layout (numbers + the even-money/dozen/column boxes),
/// so a bot's coloured chip can be dropped on exactly one visible spot. The thin inside-bet
/// zones (splits/streets/corners) are left to the human — too small to stack chips on legibly.
/// </summary>
public enum BotBetKind
{
    StraightUp, // Param = pocket 0..36
    Zero,       // the single 0
    DoubleZero, // the 00
    Red, Black,
    Even, Odd,
    Low, High,  // 1-18 / 19-36
    Dozen,      // Param = 1..3
    Column      // Param = 1..3
}

/// <summary>
/// A bot's chosen wager, expressed in a spot-addressable way (kind + parameter + stake) so
/// the UI can drop the bot's coloured chip on exactly the matching layout spot, and Core can
/// settle it deterministically. <see cref="Param"/> carries the number (StraightUp) or the
/// 1..3 index (Dozen/Column); it is ignored for the even-money and zero kinds.
/// </summary>
public sealed record BotWager(BotBetKind Kind, int Param, decimal Stake)
{
    /// <summary>Realise this wager as a full <see cref="RouletteBet"/> for settlement.</summary>
    public RouletteBet ToBet() => Kind switch
    {
        BotBetKind.StraightUp => RouletteBet.StraightUp(Param, Stake),
        BotBetKind.Zero       => RouletteBet.StraightUp(0, Stake),
        BotBetKind.DoubleZero => RouletteBet.StraightUp(RouletteWheel.DoubleZero, Stake),
        BotBetKind.Red        => RouletteBet.Red(Stake),
        BotBetKind.Black      => RouletteBet.Black(Stake),
        BotBetKind.Even       => RouletteBet.Even(Stake),
        BotBetKind.Odd        => RouletteBet.Odd(Stake),
        BotBetKind.Low        => RouletteBet.Low(Stake),
        BotBetKind.High       => RouletteBet.High(Stake),
        BotBetKind.Dozen      => RouletteBet.Dozen(Param, Stake),
        BotBetKind.Column     => RouletteBet.Column(Param, Stake),
        _ => throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "Unknown bot bet kind.")
    };
}
