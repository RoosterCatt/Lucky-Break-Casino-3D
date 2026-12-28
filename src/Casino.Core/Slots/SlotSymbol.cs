namespace Casino.Core.Slots;

/// <summary>
/// One symbol that can land on the reels. <see cref="Glyph"/> is a short string (an
/// emoji) the UI renders on the reel window; the Core never needs it, but it travels
/// with the symbol so a machine's theme is defined in exactly one place.
///
/// Two flags carry the only special behaviours:
/// <list type="bullet">
/// <item><b>Wild</b> substitutes for any non-scatter symbol when forming a left-to-right
/// line win (and pays on its own if a whole line is wild).</item>
/// <item><b>Scatter</b> pays on total count anywhere in the visible grid, independent of
/// paylines, as a multiple of the <i>total</i> bet.</item>
/// </list>
/// A symbol is identified by <see cref="Id"/>; the pay table and reels reference symbols
/// by that id so there is a single source of truth per machine.
/// </summary>
public sealed record SlotSymbol(string Id, string Name, string Glyph)
{
    public bool IsWild { get; init; }
    public bool IsScatter { get; init; }

    public override string ToString() => $"{Glyph} {Name}";
}
