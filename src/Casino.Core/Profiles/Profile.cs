using System.Text.Json.Serialization;
using Casino.Core.Economy;
using Casino.Core.Roulette;

namespace Casino.Core.Profiles;

/// <summary>
/// One player save slot: an identity plus their wallet. Kept deliberately small and
/// serializable so it can later become a networked account without a rewrite.
/// </summary>
public sealed class Profile
{
    public int Id { get; init; }
    public string Name { get; set; }
    public Wallet Wallet { get; init; }

    /// <summary>The player's chosen roulette wheel-check colour (hex, from <see cref="ChipPalette"/>).
    /// Persisted with the profile; older save files without it fall back to the default.</summary>
    public string ChipColor { get; set; } = ChipPalette.DefaultPlayerColor;

    /// <summary>The player's persistent Big Money (Coin Link) pot per slot machine id, in <b>credits</b>.
    /// The pot carries between sessions, climbs as Big Money coins land, and resets to the machine's seed
    /// on a collect. This is the player's own feature progression — hence per-profile, unlike the shared
    /// progressive jackpots. Absent on older saves; the feature seeds it lazily on first spin.</summary>
    public Dictionary<string, decimal> CashLinkPots { get; init; } = new();

    [JsonConstructor]
    public Profile(int id, string name, Wallet wallet)
    {
        Id = id;
        Name = name;
        Wallet = wallet;
    }

    /// <summary>A fresh default profile for a slot id. Id 4 is the House "High Roller" — named
    /// accordingly and seeded with the $1,000 bankroll; everyone else is "Player N" at $100.</summary>
    public static Profile NewDefault(int id) =>
        new(id, NameFor(id), new Wallet(CasinoRules.StartingBalanceFor(id)));

    private static string NameFor(int id) =>
        id == CasinoRules.HighRollerProfileId ? "High Roller" : $"Player {id}";

    /// <summary>True for the House's High Roller slot — used only for cosmetic tile styling and
    /// the correct restart label; it carries no gameplay perk beyond the $1,000 start.</summary>
    [JsonIgnore]
    public bool IsHighRoller => Id == CasinoRules.HighRollerProfileId;
}
