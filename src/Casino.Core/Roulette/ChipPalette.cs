namespace Casino.Core.Roulette;

/// <summary>
/// Casino "wheel-check" colours: at a real roulette table each player is issued chips in
/// one solid, distinct colour so everyone's stakes can be told apart on the shared layout.
/// We mirror that — the human plus every seated bot gets a unique colour from this palette.
/// Stored as hex strings (#RRGGBB) so Core stays free of any UI type; the app maps each to
/// a brush. Nine colours is comfortably more than a six-seat table ever needs.
/// </summary>
public static class ChipPalette
{
    /// <summary>The selectable wheel-check colours, in display order.</summary>
    public static readonly IReadOnlyList<string> Colors = new[]
    {
        "#C0392B", // red
        "#2E6FB5", // blue
        "#E5B21A", // yellow
        "#E07B2E", // orange
        "#8E44AD", // purple
        "#D64C8F", // pink
        "#17A2B8", // teal
        "#27AE60", // green
        "#ECECEC", // white
    };

    /// <summary>The colour a fresh profile is issued until the player picks another.</summary>
    public const string DefaultPlayerColor = "#C0392B";

    public static bool IsKnown(string hex) => Colors.Contains(hex);
}
