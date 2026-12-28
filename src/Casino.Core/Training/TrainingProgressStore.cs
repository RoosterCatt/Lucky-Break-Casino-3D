using System.Text.Json;

namespace Casino.Core.Training;

/// <summary>
/// Loads and saves the trainer's <see cref="TrainingProgress"/> to a JSON sidecar, the same atomic
/// (temp file + move) pattern as the profile store so a crash mid-save can't corrupt it. A missing or
/// unreadable file yields a fresh default progress rather than throwing.
/// </summary>
public sealed class TrainingProgressStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _path;

    public TrainingProgressStore(string filePath) => _path = filePath;

    /// <summary>Default location: <c>Data\training.json</c> beside the executable.</summary>
    public static TrainingProgressStore Default()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "Data");
        return new TrainingProgressStore(Path.Combine(dir, "training.json"));
    }

    public TrainingProgress Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                string json = File.ReadAllText(_path);
                var loaded = JsonSerializer.Deserialize<TrainingProgress>(json, JsonOptions);
                if (loaded is not null)
                {
                    loaded.Settings ??= new TrainingSettings();
                    loaded.Mastery ??= new Dictionary<string, StageMastery>();
                    if (loaded.HighestUnlockedOrder < TrainingProgress.FirstUnlockedOrder)
                        loaded.HighestUnlockedOrder = TrainingProgress.FirstUnlockedOrder;
                    return loaded;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // Corrupt or unreadable — fall through to a fresh default rather than crash.
        }

        return new TrainingProgress();
    }

    public void Save(TrainingProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        string? dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        string json = JsonSerializer.Serialize(progress, JsonOptions);
        string tempPath = _path + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _path, overwrite: true);
    }
}
