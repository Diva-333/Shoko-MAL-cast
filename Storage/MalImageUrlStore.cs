using System.Collections.Concurrent;
using System.Text.Json;
using Shoko.Abstractions.Metadata;
using Shoko.Abstractions.Plugin;

namespace Shoko.Plugin.Mal.Storage;

/// <summary>
/// Persists a mapping of MAL <see cref="MetadataGuid"/> to CDN image resource IDs
/// inside the plugin's cache directory so <c>GetImages</c> avoids extra Jikan calls.
/// </summary>
public sealed class MalImageUrlStore
{
    private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = false };
    private readonly string _filePath;
    private readonly Lock _fileLock = new();
    private readonly ConcurrentDictionary<string, string> _entries;

    public MalImageUrlStore(PluginPaths<MalPlugin> pluginPaths)
        : this(pluginPaths.GetCacheFile("image-urls.json"))
    {
    }

    public MalImageUrlStore(string filePath)
    {
        _filePath = filePath;
        _entries = LoadFromDisk(filePath);
    }

    public void Set(MetadataGuid id, string? resourceId)
    {
        ArgumentNullException.ThrowIfNull(id);
        var value = string.IsNullOrWhiteSpace(resourceId) ? string.Empty : resourceId;

        var key = id.ToString();
        if (_entries.TryGetValue(key, out var existing) && string.Equals(existing, value, StringComparison.Ordinal))
            return;

        _entries[key] = value;
        SaveToDisk();
    }

    public void SetRange(IEnumerable<(MetadataGuid Id, string? ResourceId)> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var changed = false;
        foreach (var (id, resourceId) in entries)
        {
            var value = string.IsNullOrWhiteSpace(resourceId) ? string.Empty : resourceId;

            var key = id.ToString();
            if (_entries.TryGetValue(key, out var existing))
            {
                if (value.Length == 0 && existing.Length > 0)
                    continue;
                if (string.Equals(existing, value, StringComparison.Ordinal))
                    continue;
            }

            _entries[key] = value;
            changed = true;
        }

        if (changed)
            SaveToDisk();
    }

    public bool TryGet(MetadataGuid id, out string? resourceId)
    {
        ArgumentNullException.ThrowIfNull(id);
        return _entries.TryGetValue(id.ToString(), out resourceId);
    }

    public bool Remove(MetadataGuid id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (!_entries.TryRemove(id.ToString(), out _))
            return false;

        SaveToDisk();
        return true;
    }

    private static ConcurrentDictionary<string, string> LoadFromDisk(string filePath)
    {
        try
        {
            if (!File.Exists(filePath))
                return new(StringComparer.Ordinal);

            var json = File.ReadAllText(filePath);
            var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(json, _jsonOptions);
            return dict is null ? new(StringComparer.Ordinal) : new(dict, StringComparer.Ordinal);
        }
        catch
        {
            return new(StringComparer.Ordinal);
        }
    }

    private void SaveToDisk()
    {
        lock (_fileLock)
        {
            var directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var snapshot = _entries.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
            var json = JsonSerializer.Serialize(snapshot, _jsonOptions);
            var tempPath = _filePath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, _filePath, overwrite: true);
        }
    }
}
