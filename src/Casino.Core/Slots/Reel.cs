namespace Casino.Core.Slots;

/// <summary>
/// A single reel: an ordered <i>strip</i> of symbols. A spin picks one stop index on the
/// strip uniformly at random, so a symbol's probability of landing is simply how many
/// times it appears on the strip divided by the strip length — exactly the "virtual reel"
/// model real slot machines use. The visible window on the machine shows a few consecutive
/// strip positions starting at the stop, wrapping around the ends.
///
/// The reel holds no randomness itself; <see cref="SlotEngine"/> injects the <see cref="IRng"/>.
/// </summary>
public sealed class Reel
{
    public IReadOnlyList<SlotSymbol> Strip { get; }

    public Reel(IEnumerable<SlotSymbol> strip)
    {
        Strip = strip.ToArray();
        if (Strip.Count == 0) throw new ArgumentException("A reel strip cannot be empty.", nameof(strip));
    }

    public int Length => Strip.Count;

    /// <summary>The symbol at a strip position, wrapping so the window can run past the end.</summary>
    public SlotSymbol At(int index)
    {
        int i = ((index % Length) + Length) % Length;
        return Strip[i];
    }

    /// <summary>
    /// Build a reel from (symbol, count) weights — the count is how many stops on the strip
    /// that symbol occupies, which sets its hit frequency. Keeps machine definitions compact
    /// and makes the intended odds legible at a glance.
    /// </summary>
    public static Reel FromWeights(IEnumerable<(SlotSymbol Symbol, int Count)> weights)
    {
        var strip = new List<SlotSymbol>();
        foreach (var (symbol, count) in weights)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(weights), "Symbol weight cannot be negative.");
            for (int i = 0; i < count; i++) strip.Add(symbol);
        }
        return new Reel(strip);
    }

    /// <summary>How many stops on this strip carry the given symbol id (its raw frequency).</summary>
    public int CountOf(string symbolId) => Strip.Count(s => s.Id == symbolId);
}
