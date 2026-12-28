namespace Casino.Core.Roulette;

public enum RouletteColor
{
    Green, // the zero and double-zero
    Red,
    Black
}

/// <summary>
/// An American double-zero roulette wheel: 38 pockets — 0, 00, and 1–36. The double
/// zero is represented internally by the sentinel value <see cref="DoubleZero"/> (37)
/// so pockets can still be passed around as plain ints; use <see cref="Display"/> to
/// render it as "00". Pure logic — the only randomness is the injected <see cref="IRng"/>.
/// </summary>
public static class RouletteWheel
{
    /// <summary>Sentinel pocket value for the "00" pocket.</summary>
    public const int DoubleZero = 37;

    public const int PocketCount = 38; // 0, 00, 1..36

    // Standard American red numbers (1..36). Everything else 1..36 is black; 0 and 00 green.
    private static readonly HashSet<int> RedNumbers = new()
    {
        1, 3, 5, 7, 9, 12, 14, 16, 18, 19, 21, 23, 25, 27, 30, 32, 34, 36
    };

    /// <summary>
    /// Physical pocket order around the American wheel, clockwise from 0 (00 = 37).
    /// Used by the UI to place pockets at the correct angle; fairness does not depend on it.
    /// </summary>
    public static readonly IReadOnlyList<int> WheelOrder = new[]
    {
        0, 28, 9, 26, 30, 11, 7, 20, 32, 17, 5, 22, 34, 15, 3, 24, 36, 13, 1,
        DoubleZero, 27, 10, 25, 29, 12, 8, 19, 31, 18, 6, 21, 33, 16, 4, 23, 35, 14, 2
    };

    /// <summary>Spin the wheel, returning a pocket: 0..36, or 37 for "00".</summary>
    public static int Spin(IRng rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        // Uniform over all 38 pockets. 0..36 map to themselves; 37 is the "00" pocket.
        return rng.Next(0, PocketCount);
    }

    public static bool IsValidPocket(int pocket) => pocket is (>= 0 and <= 36) or DoubleZero;

    public static RouletteColor ColorOf(int pocket)
    {
        if (!IsValidPocket(pocket))
            throw new ArgumentOutOfRangeException(nameof(pocket), pocket, "Pocket must be 0..36 or 00 (37).");
        if (pocket == 0 || pocket == DoubleZero) return RouletteColor.Green;
        return RedNumbers.Contains(pocket) ? RouletteColor.Red : RouletteColor.Black;
    }

    public static bool IsRed(int pocket) => ColorOf(pocket) == RouletteColor.Red;
    public static bool IsBlack(int pocket) => ColorOf(pocket) == RouletteColor.Black;
    public static bool IsGreen(int pocket) => ColorOf(pocket) == RouletteColor.Green;

    /// <summary>Human-readable label: "00" for the double zero, otherwise the number.</summary>
    public static string Display(int pocket) => pocket == DoubleZero ? "00" : pocket.ToString();

    /// <summary>Position of a pocket in the physical wheel order (0-based index).</summary>
    public static int IndexOnWheel(int pocket)
    {
        for (int i = 0; i < WheelOrder.Count; i++)
            if (WheelOrder[i] == pocket) return i;
        throw new ArgumentOutOfRangeException(nameof(pocket), pocket, "Pocket not found on the wheel.");
    }
}
