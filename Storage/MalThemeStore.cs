using System.Collections.Concurrent;
using System.Text.Json;
using Shoko.Abstractions.Plugin;

namespace Shoko.Plugin.Mal.Storage;

/// <summary>
/// Opening and ending theme strings stored for a MyAnimeList anime.
/// </summary>
public sealed record MalAnimeThemes
{
    public required int MalId { get; init; }

    public required IReadOnlyList<string> Openings { get; init; }

    public required IReadOnlyList<string> Endings { get; init; }

    public required DateTime UpdatedAtUtc { get; init; }
}

/// <summary>
/// Persists opening and ending theme strings per MAL anime ID in the plugin's data directory.
/// </summary>
public sealed class MalThemeStore
{
    private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };
    private readonly string _filePath;
    private readonly Lock _fileLock = new();
    private readonly ConcurrentDictionary<int, MalAnimeThemes> _entries;

    public MalThemeStore(PluginPaths<MalPlugin> pluginPaths)
        : this(pluginPaths.GetDatabaseFile("themes.json"))
    {
    }

    public MalThemeStore(string filePath)
    {
        _filePath = filePath;
        _entries = LoadFromDisk(filePath);
    }

    public void Save(int malId, IReadOnlyList<string> openings, IReadOnlyList<string> endings)
    {
        ArgumentNullException.ThrowIfNull(openings);
        ArgumentNullException.ThrowIfNull(endings);

        var entry = new MalAnimeThemes
        {
            MalId = malId,
            Openings = [.. openings],
            Endings = [.. endings],
            UpdatedAtUtc = DateTime.UtcNow,
        };

        _entries[malId] = entry;
        SaveToDisk();
    }

    public MalAnimeThemes? Get(int malId)
        => _entries.TryGetValue(malId, out var themes) ? themes : null;

    public bool Remove(int malId)
    {
        if (!_entries.TryRemove(malId, out _))
            return false;

        SaveToDisk();
        return true;
    }

    private static ConcurrentDictionary<int, MalAnimeThemes> LoadFromDisk(string filePath)
    {
        try
        {
            if (!File.Exists(filePath))
                return new();

            var json = File.ReadAllText(filePath);
            var dict = JsonSerializer.Deserialize<Dictionary<int, MalAnimeThemes>>(json, _jsonOptions);
            return dict is null ? new() : new(dict);
        }
        catch
        {
            return new();
        }
    }

    private void SaveToDisk()
    {
        lock (_fileLock)
        {
            var directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var snapshot = _entries.ToDictionary(kv => kv.Key, kv => kv.Value);
            var json = JsonSerializer.Serialize(snapshot, _jsonOptions);
            var tempPath = _filePath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, _filePath, overwrite: true);
        }
    }
}
