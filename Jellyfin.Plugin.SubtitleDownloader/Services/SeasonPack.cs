using System.IO.Compression;
using Jellyfin.Plugin.SubtitleDownloader.Models;
using Jellyfin.Plugin.SubtitleDownloader.Providers;

namespace Jellyfin.Plugin.SubtitleDownloader.Services;

// Owned by one sequential season job. Keep the compressed archive until the job ends
// so unrelated downloads cannot evict it. Only inflate entries that win the comparison.
internal sealed class SeasonPack : IDisposable
{
    private readonly ZipArchive _archive;
    private readonly SubtitleSearchResult _pack;
    private readonly ILookup<(int? Season, int Episode), ZipArchiveEntry> _entries;
    private readonly bool _bareAllowed;
    internal string? DownloadUrl => _pack.DownloadUrl;

    internal SeasonPack(SubtitleSearchResult pack, byte[] bytes)
    {
        _pack = pack;
        _archive = new ZipArchive(new MemoryStream(bytes, writable: false), ZipArchiveMode.Read);
        _entries = SubdlProvider.SubtitleEntries(_archive)
            .Select(e => (Entry: e, Number: EpisodeMatcher.Parse(e.FullName)))
            .Where(e => e.Number.HasValue)
            .ToLookup(e => e.Number!.Value, e => e.Entry);
        _bareAllowed = _entries.All(g => g.Key.Season == null);
    }

    public void Dispose() => _archive.Dispose();

    internal sealed class Match : SubtitleSearchResult
    {
        internal required ZipArchiveEntry Entry { get; init; }
    }

    internal Match? Find(int season, int episode, string? video, bool noSdh, bool noForced)
    {
        var file = ReleaseMatcher.Parse(video);
        var label = ReleaseMatcher.Parse(_pack.ReleaseName);
        Match? best = null;
        int bestScore = -1;
        foreach (var entry in _entries[(_bareAllowed ? null : season, episode)])
        {
            var tags = entry.Name.Split('.', '-', '_', ' ');
            bool forced = _pack.Forced || tags.Contains("forced", StringComparer.OrdinalIgnoreCase);
            bool sdh = _pack.HearingImpaired || tags.Contains("sdh", StringComparer.OrdinalIgnoreCase);
            if ((noForced && forced) || (noSdh && sdh))
            {
                continue;
            }

            var info = ReleaseMatcher.Parse(entry.Name);
            // A file with its own source may come from a different release than the pack.
            if (info.Source == null || (info.Source == label.Source &&
                (info.Service == null || info.Service == label.Service)))
            {
                info = label with { Service = info.Service ?? label.Service, Group = info.Group ?? label.Group };
            }

            var level = ReleaseMatcher.Compare(file, info);
            if ((int)level <= bestScore)
            {
                continue;
            }

            bestScore = (int)level;
            best = new Match
            {
                Entry = entry, Provider = _pack.Provider, Id = _pack.Id, DownloadUrl = _pack.DownloadUrl,
                Language = _pack.Language, IsSeasonPack = true, ReleaseName = entry.Name,
                Forced = forced, HearingImpaired = sdh,
                IsReleaseMatch = level == ReleaseMatchLevel.Release,
                IsSourceMatch = level == ReleaseMatchLevel.Source
            };
        }

        return best;
    }
}
