using System.Text.Json;

namespace Casino.Core.Profiles;

/// <summary>
/// Loads and saves the fixed set of player profiles to a JSON file. Writes are
/// atomic (temp file + move) so a crash mid-save can't corrupt an existing save.
/// A missing or unreadable file falls back to a full set of fresh default profiles;
/// a save that predates a profile-count bump is migrated by appending the missing
/// defaults (e.g. the High Roller) rather than being discarded.
/// </summary>
public sealed class ProfileStore
{
    public const int ProfileCount = 4;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _path;

    public ProfileStore(string filePath) => _path = filePath;

    /// <summary>Default store location: a <c>Data\profiles.json</c> beside the executable.</summary>
    public static ProfileStore Default()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "Data");
        return new ProfileStore(Path.Combine(dir, "profiles.json"));
    }

    public IReadOnlyList<Profile> Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                string json = File.ReadAllText(_path);
                var loaded = JsonSerializer.Deserialize<List<Profile>>(json, JsonOptions);
                if (loaded is { Count: > 0 } && loaded.Count <= ProfileCount)
                    return Migrate(loaded);
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // Corrupt or unreadable save — fall through to fresh defaults rather than crash.
        }

        return CreateDefaults();
    }

    public void Save(IReadOnlyList<Profile> profiles)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        string? dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        string json = JsonSerializer.Serialize(profiles, JsonOptions);
        string tempPath = _path + ".tmp";
        File.WriteAllText(tempPath, json);
        // Move is atomic on the same volume; overwrite the previous save in one step.
        File.Move(tempPath, _path, overwrite: true);
    }

    public static List<Profile> CreateDefaults()
    {
        var list = new List<Profile>(ProfileCount);
        for (int i = 1; i <= ProfileCount; i++) list.Add(Profile.NewDefault(i));
        return list;
    }

    /// <summary>Bring a loaded save up to the current <see cref="ProfileCount"/> by appending any
    /// missing default profiles (by id), so a player who saved with fewer slots gains the new ones
    /// — e.g. the High Roller — without losing their existing profiles.</summary>
    private static List<Profile> Migrate(List<Profile> loaded)
    {
        var byId = loaded.Select(p => p.Id).ToHashSet();
        for (int id = 1; id <= ProfileCount; id++)
            if (!byId.Contains(id))
                loaded.Add(Profile.NewDefault(id));
        loaded.Sort((a, b) => a.Id.CompareTo(b.Id));
        return loaded;
    }
}
