namespace Casino.Manager;

/// <summary>The words casino people use, each with one plain line.</summary>
public static class Glossary
{
    public static IReadOnlyList<(string Term, string Text)> Entries { get; } =
    [
        ("Handle", "All the money that was bet, counted again every round."),
        ("Drop", "The money guests changed into chips or credits."),
        ("Win", "What the house kept: all bets minus all payouts."),
        ("Hold", "Win as a share of the drop. Around 20 % is normal for a table."),
        ("House edge", "The share of every bet the house keeps on average."),
        ("Comp", "A free drink or meal for a good guest who had bad luck."),
        ("Marker", "Money the casino lends to a guest."),
        ("Cage", "The cashier: chips, cash and markers."),
        ("Whale", "A very rich guest with very big bets."),
        ("High roller", "A guest who bets a lot more than most."),
        ("Pit boss", "The person in charge of the tables and dealers."),
        ("Rake", "The small part of each poker pot the house takes."),
        ("Card counter", "A guest who tracks the cards and bets big when the odds are good. Legal, but not welcome."),
        ("Loose, tight", "A loose machine pays back more, a tight one less."),
        ("Upkeep", "What a game costs every day, played or not."),
        ("Table limit", "The smallest and biggest bet allowed at a game."),
    ];

    /// <summary>The line for a word, or "" if it is not in the list.</summary>
    public static string For(string term)
    {
        foreach (var e in Entries) if (string.Equals(e.Term, term, StringComparison.OrdinalIgnoreCase)) return e.Text;
        return "";
    }
}
