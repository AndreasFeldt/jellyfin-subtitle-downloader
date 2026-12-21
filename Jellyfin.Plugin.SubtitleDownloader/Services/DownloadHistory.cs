using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Jellyfin.Plugin.SubtitleDownloader.Services;

/// <summary>
/// Remembers which provider subtitle was saved to which file, per video, so the same
/// subtitle is reused instead of being downloaded (and counted against a quota) again.
/// Stored as a small JSON file in the plugin's data folder.
/// </summary>
public sealed class DownloadHistory
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    private readonly string _filePath;
    private readonly object _lock = new();
    private Dictionary<string, List<Entry>>? _items;

    /// <summary>
    /// Initializes a new instance of the <see cref="DownloadHistory"/> class.
    /// </summary>
    /// <param name="filePath">Path of the JSON file.</param>
    public DownloadHistory(string filePath)
    {
        _filePath = filePath;
    }

    /// <summary>
    /// Builds the key that identifies one subtitle at one provider.
    /// </summary>
    /// <param name="provider">Provider name.</param>
    /// <param name="fileId">Provider file id, if any.</param>
    /// <param name="downloadUrl">Download URL, if any.</param>
    /// <param name="id">Result id.</param>
    /// <returns>The key.</returns>
    public static string KeyFor(string? provider, string? fileId, string? downloadUrl, string? id)
    {
        var part = !string.IsNullOrWhiteSpace(fileId) ? fileId
            : !string.IsNullOrWhiteSpace(downloadUrl) ? downloadUrl
            : id ?? string.Empty;
        return $"{provider}|{part}".Trim().ToLowerInvariant();
    }

    /// <summary>
    /// Returns the saved file for a subtitle if it is still usable; forgets entries whose file is gone.
    /// </summary>
    /// <param name="itemId">Video item id.</param>
    /// <param name="key">Subtitle key from <see cref="KeyFor"/>.</param>
    /// <param name="isUsable">Whether a saved path still exists beside the video.</param>
    /// <returns>The path, or null.</returns>
    public string? Find(Guid itemId, string key, Func<string, bool> isUsable)
    {
        lock (_lock)
        {
            var items = Load();
            if (!items.TryGetValue(ItemKey(itemId), out var list))
            {
                return null;
            }

            var entry = list.FirstOrDefault(e => e.Key == key);
            if (entry is null)
            {
                return null;
            }

            if (isUsable(entry.Path))
            {
                return entry.Path;
            }

            list.Remove(entry);
            Save(items);
            return null;
        }
    }

    /// <summary>
    /// Keys of all subtitles saved for a video whose files still exist.
    /// </summary>
    /// <param name="itemId">Video item id.</param>
    /// <param name="isUsable">Whether a saved path still exists beside the video.</param>
    /// <returns>The keys.</returns>
    public HashSet<string> KeysFor(Guid itemId, Func<string, bool> isUsable)
    {
        lock (_lock)
        {
            var items = Load();
            if (!items.TryGetValue(ItemKey(itemId), out var list))
            {
                return new HashSet<string>();
            }

            var removed = list.RemoveAll(e => !isUsable(e.Path));
            if (removed > 0)
            {
                Save(items);
            }

            return list.Select(e => e.Key).ToHashSet();
        }
    }

    /// <summary>
    /// Records a saved subtitle.
    /// </summary>
    /// <param name="itemId">Video item id.</param>
    /// <param name="key">Subtitle key from <see cref="KeyFor"/>.</param>
    /// <param name="path">Saved file path.</param>
    public void Add(Guid itemId, string key, string path)
    {
        lock (_lock)
        {
            var items = Load();
            var id = ItemKey(itemId);
            if (!items.TryGetValue(id, out var list))
            {
                list = new List<Entry>();
                items[id] = list;
            }

            list.RemoveAll(e => e.Key == key);
            list.Add(new Entry { Key = key, Path = path, DownloadedAt = DateTime.UtcNow });
            Save(items);
        }
    }

    /// <summary>
    /// All subtitles saved for a video whose files still exist, oldest first.
    /// </summary>
    /// <param name="itemId">Video item id.</param>
    /// <param name="isUsable">Whether a saved path still exists beside the video.</param>
    /// <returns>Copies of the entries.</returns>
    public List<Entry> EntriesFor(Guid itemId, Func<string, bool> isUsable)
    {
        lock (_lock)
        {
            var items = Load();
            if (!items.TryGetValue(ItemKey(itemId), out var list))
            {
                return new List<Entry>();
            }

            if (list.RemoveAll(e => !isUsable(e.Path)) > 0)
            {
                Save(items);
            }

            return list
                .OrderBy(e => e.DownloadedAt)
                .Select(e => new Entry { Key = e.Key, Path = e.Path, DownloadedAt = e.DownloadedAt })
                .ToList();
        }
    }

    /// <summary>
    /// Forgets a saved subtitle.
    /// </summary>
    /// <param name="itemId">Video item id.</param>
    /// <param name="path">Saved file path.</param>
    public void Remove(Guid itemId, string path)
    {
        lock (_lock)
        {
            var items = Load();
            if (items.TryGetValue(ItemKey(itemId), out var list) && list.RemoveAll(e => e.Path == path) > 0)
            {
                Save(items);
            }
        }
    }

    private static string ItemKey(Guid itemId) => itemId.ToString("N");

    private Dictionary<string, List<Entry>> Load()
    {
        if (_items is not null)
        {
            return _items;
        }

        try
        {
            if (File.Exists(_filePath))
            {
                _items = JsonSerializer.Deserialize<Dictionary<string, List<Entry>>>(File.ReadAllText(_filePath), JsonOptions);
            }
        }
        catch (Exception)
        {
            // A damaged history only means subtitles get downloaded again
            _items = null;
        }

        _items ??= new Dictionary<string, List<Entry>>();
        return _items;
    }

    private void Save(Dictionary<string, List<Entry>> items)
    {
        try
        {
            foreach (var empty in items.Where(kv => kv.Value.Count == 0).Select(kv => kv.Key).ToList())
            {
                items.Remove(empty);
            }

            var dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            // Write to a temp file first so a crash never leaves half a JSON file behind
            var temp = _filePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(items, JsonOptions));
            File.Move(temp, _filePath, true);
        }
        catch (Exception)
        {
            // Best effort: the history is only an optimisation
        }
    }

    /// <summary>
    /// One saved subtitle.
    /// </summary>
    public sealed class Entry
    {
        /// <summary>Gets or sets the subtitle key.</summary>
        public string Key { get; set; } = string.Empty;

        /// <summary>Gets or sets the saved file path.</summary>
        public string Path { get; set; } = string.Empty;

        /// <summary>Gets or sets when it was saved.</summary>
        public DateTime DownloadedAt { get; set; }
    }
}
