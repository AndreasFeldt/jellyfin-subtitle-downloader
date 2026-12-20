using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.SubtitleDownloader.Services;

/// <summary>
/// Small in-memory cache for downloaded archives, so a season pack is fetched once per season download.
/// </summary>
public sealed class DownloadCache
{
    private readonly int _maxEntries;
    private readonly TimeSpan _lifetime;
    private readonly object _lock = new();
    private readonly Dictionary<string, (DateTime Added, byte[] Data)> _items = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="DownloadCache"/> class.
    /// </summary>
    /// <param name="maxEntries">Most entries kept; the oldest is dropped first.</param>
    /// <param name="lifetime">How long an entry is kept.</param>
    public DownloadCache(int maxEntries, TimeSpan lifetime)
    {
        _maxEntries = maxEntries;
        _lifetime = lifetime;
    }

    /// <summary>
    /// Gets cached data.
    /// </summary>
    /// <param name="key">Key (URL).</param>
    /// <param name="data">The data.</param>
    /// <returns>Whether it was found.</returns>
    public bool TryGet(string key, out byte[] data)
    {
        lock (_lock)
        {
            if (_items.TryGetValue(key, out var entry) && DateTime.UtcNow - entry.Added < _lifetime)
            {
                data = entry.Data;
                return true;
            }

            _items.Remove(key);
            data = Array.Empty<byte>();
            return false;
        }
    }

    /// <summary>
    /// Stores data.
    /// </summary>
    /// <param name="key">Key (URL).</param>
    /// <param name="data">The data.</param>
    public void Set(string key, byte[] data)
    {
        lock (_lock)
        {
            _items[key] = (DateTime.UtcNow, data);
            while (_items.Count > _maxEntries)
            {
                _items.Remove(_items.OrderBy(kv => kv.Value.Added).First().Key);
            }
        }
    }
}
