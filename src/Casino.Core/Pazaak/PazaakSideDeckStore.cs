using System.Text.Json;

namespace Casino.Core.Pazaak;

/// <summary>The player's saved ten-card side deck. A thin serializable wrapper so the builder's choice
/// persists between sessions.</summary>
public sealed class PazaakSideDeck
{
    public List<PazaakCard> Cards { get; set; } = new();

    /// <summary>The player's chosen dealer difficulty, persisted per profile alongside the side deck. An old
    /// sidecar written before this field existed simply omits it and reads back as <see cref="PazaakDifficulty.Normal"/>.</summary>
    public PazaakDifficulty Difficulty { get; set; } = PazaakDifficulty.Normal;

    public PazaakSideDeck() { }
    public PazaakSideDeck(IEnumerable<PazaakCard> cards) => Cards = cards.ToList();

    /// <summary>True when this is a legal deck to sit down with (exactly ten side-deck cards).</summary>
    public bool IsValid => PazaakLibrary.IsLegalDeck(Cards);
}

/// <summary>
/// Loads and saves the player's Pazaak <see cref="PazaakSideDeck"/> to a JSON sidecar, the same atomic
/// (temp file + move) pattern as the profile and training stores. A missing, unreadable or invalid file
/// yields the default ten-card deck rather than throwing.
/// <para>The side deck is <b>per profile</b> (<see cref="ForProfile"/>): each save slot keeps its own
/// <c>pazaak-p{id}.json</c>. A profile that hasn't saved its own deck yet falls back — read-only — to the
/// legacy shared <c>pazaak.json</c> written before the per-profile split, so an existing custom deck is
/// inherited rather than lost; the first save for that profile writes its own file.</para>
/// </summary>
public sealed class PazaakSideDeckStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _path;
    private readonly string? _legacyFallbackPath;

    public PazaakSideDeckStore(string filePath, string? legacyFallbackPath = null)
    {
        _path = filePath;
        _legacyFallbackPath = legacyFallbackPath;
    }

    /// <summary>Default (profile-agnostic) location: <c>Data\pazaak.json</c> beside the executable. This is
    /// the pre-per-profile shared file; prefer <see cref="ForProfile"/> for real play.</summary>
    public static PazaakSideDeckStore Default()
        => new(Path.Combine(DataDir, "pazaak.json"));

    /// <summary>The per-profile side deck: <c>Data\pazaak-p{profileId}.json</c>, falling back read-only to
    /// the legacy shared <c>Data\pazaak.json</c> for a profile that hasn't saved its own deck yet.</summary>
    public static PazaakSideDeckStore ForProfile(int profileId)
        => new(Path.Combine(DataDir, $"pazaak-p{profileId}.json"), Path.Combine(DataDir, "pazaak.json"));

    private static string DataDir => Path.Combine(AppContext.BaseDirectory, "Data");

    public PazaakSideDeck Load()
    {
        // This profile's own deck wins; else the legacy shared deck (read-only); else the built-in default.
        return TryLoad(_path)
            ?? (_legacyFallbackPath is null ? null : TryLoad(_legacyFallbackPath))
            ?? new PazaakSideDeck(PazaakLibrary.DefaultPlayerDeck());
    }

    private static PazaakSideDeck? TryLoad(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var loaded = JsonSerializer.Deserialize<PazaakSideDeck>(File.ReadAllText(path), JsonOptions);
                if (loaded is not null && loaded.IsValid) return loaded;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // Corrupt or unreadable — treat as absent rather than crash.
        }
        return null;
    }

    public void Save(PazaakSideDeck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        string? dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        string json = JsonSerializer.Serialize(deck, JsonOptions);
        string tempPath = _path + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _path, overwrite: true);
    }
}
