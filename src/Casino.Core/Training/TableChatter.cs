namespace Casino.Core.Training;

/// <summary>
/// Realistic table chatter for the "distractions (realism)" setting — the patter, side action, and floor
/// noise a real counter has to hold the count through. Every line is deliberately <b>count-free</b> (no
/// digits, no card ranks, nothing that leaks the count): distraction, never help. Picked deterministically
/// from the injected RNG so a seeded drill is reproducible, and gated by tests that assert no line carries a
/// number.
/// </summary>
public static class TableChatter
{
    /// <summary>The pool of distraction lines. Pure flavour — pit patter, other players, cocktail service.</summary>
    public static readonly IReadOnlyList<string> Lines = new[]
    {
        "The player at third base is agonising over whether to double.",
        "A cocktail waitress leans in — \"Anyone need a drink?\"",
        "The pit boss strolls past and nods at the dealer.",
        "Someone at the far end splits and re-splits, slowing everything down.",
        "The dealer keeps up a steady stream of small talk.",
        "Chips clatter as the player beside you colours up.",
        "A new player buys in mid-shoe and asks about the rules.",
        "The dealer calls out for a fill; the floor supervisor comes over.",
        "The player on first base keeps second-guessing basic strategy aloud.",
        "A cheer erupts from the craps table behind you.",
        "The dealer pauses to swap a torn card out of the shoe.",
        "Someone taps the felt for a hit, then changes their mind.",
    };

    /// <summary>A deterministic distraction line for this moment in the drill.</summary>
    public static string Pick(IRng rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        return Lines[rng.Next(0, Lines.Count)];
    }
}
