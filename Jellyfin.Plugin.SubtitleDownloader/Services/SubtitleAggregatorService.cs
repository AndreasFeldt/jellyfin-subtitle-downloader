using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SubtitleDownloader.Models;
using Jellyfin.Plugin.SubtitleDownloader.Providers;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.IO;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SubtitleDownloader.Services;

/// <summary>
/// Orchestrates multi-provider search, ranking, downloading, charset conversion, and saving to media folder.
/// </summary>
public class SubtitleAggregatorService
{
    private readonly IEnumerable<ISubtitleSourceProvider> _providers;
    internal SubdlProvider? Subdl => _providers.OfType<SubdlProvider>().FirstOrDefault(p => p.IsEnabled);

    private readonly ILibraryManager _libraryManager;
    private readonly IProviderManager _providerManager;
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<SubtitleAggregatorService> _logger;

    // One history for the whole server, whatever the DI lifetime of this service
    private static readonly Lazy<DownloadHistory> SharedHistory = new(() => new DownloadHistory(
        Path.Combine(Plugin.Instance?.DataFolderPath ?? Path.GetTempPath(), "download-history.json")));

    public SubtitleAggregatorService(
        IEnumerable<ISubtitleSourceProvider> providers,
        ILibraryManager libraryManager,
        IProviderManager providerManager,
        IFileSystem fileSystem,
        ILogger<SubtitleAggregatorService> logger)
    {
        _providers = providers;
        _libraryManager = libraryManager;
        _providerManager = providerManager;
        _fileSystem = fileSystem;
        _logger = logger;
    }

    /// <summary>
    /// Searches across all enabled providers and ranks results by synchronization quality.
    /// </summary>
    public async Task<List<SubtitleSearchResult>> SearchAllAsync(SubtitleSearchQuery query, CancellationToken cancellationToken)
    {
        var enabledProviders = _providers.Where(p => p.IsEnabled).ToList();
        var tasks = enabledProviders.Select(async p =>
        {
            try
            {
                return await p.SearchAsync(query, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Provider {Provider} search failed for {Title}", p.Name, query.CleanTitle);
                query.AddError($"{p.Name}: {ex.Message}");
                return new List<SubtitleSearchResult>();
            }
        });

        var providerResults = await Task.WhenAll(tasks).ConfigureAwait(false);
        var allResults = new List<SubtitleSearchResult>();
        foreach (var sublist in providerResults)
        {
            allResults.AddRange(sublist);
        }

        ApplyHashReference(allResults);

        if (query.IsSeries)
        {
            foreach (var result in allResults)
            {
                // A pack only fits if we can find this episode inside it; prefer single-episode files on a tie
                if (result.IsSeasonPack || EpisodeMatcher.LooksLikeSeasonPack(result.ReleaseName))
                {
                    result.IsSeasonPack = true;
                    result.SyncScore -= 10;
                }
            }
        }

        // Sort: Hash matches first, then Release matches, then by rating/downloads
        var sorted = allResults
            .OrderByDescending(r => r.IsHashMatch)
            .ThenByDescending(r => r.IsReleaseMatch)
            .ThenByDescending(r => r.IsSourceMatch)
            .ThenByDescending(r => r.SyncScore)
            .ThenByDescending(r => r.DownloadCount ?? 0)
            .ThenByDescending(r => r.Rating ?? 0)
            // The same file can come back from several searches (hash + title); keep the best-ranked copy
            .GroupBy(r => $"{r.Provider}|{(string.IsNullOrEmpty(r.FileId) ? (r.DownloadUrl ?? r.Id) : r.FileId)}", StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        MarkAlreadyDownloaded(query.ItemId, sorted);

        return sorted;
    }

    /// <summary>
    /// Downloads, converts to UTF-8/WebVTT, caches for live streaming, saves beside media file, and triggers library refresh.
    /// </summary>
    public async Task<DownloadSubtitleResponse> DownloadAndApplyAsync(DownloadSubtitleRequest request, CancellationToken cancellationToken)
    {
        // 1. Identify provider. A provider the administrator has switched off is never used,
        // whatever the browser asks for.
        var provider = ResolveProvider(_providers, request.Provider, request.SubtitleId);
        if (provider == null)
        {
            return new DownloadSubtitleResponse
            {
                Success = false,
                Message = "That subtitle source is not available. It may have been switched off by an administrator."
            };
        }

        // Never trust the language from the browser in a file name ("../" etc.)
        string language = LanguageCodes.SafeFileCode(request.Language);

        // Jellyfin reads ".forced" / ".sdh" in the file name and flags the track accordingly
        string flags = (request.Forced ? ".forced" : string.Empty) + (request.HearingImpaired ? ".sdh" : string.Empty);

        // The subtitle is saved beside the video file, so it must exist (checked before spending any download quota)
        var videoItem = _libraryManager.GetItemById(request.ItemId) as Video;
        if (videoItem == null || string.IsNullOrEmpty(videoItem.Path) || !File.Exists(videoItem.Path))
        {
            return new DownloadSubtitleResponse
            {
                Success = false,
                Message = "The video file could not be found, so the subtitle could not be saved beside it."
            };
        }

        // 2. Reuse the file if this exact subtitle was already downloaded for this video.
        // The key is built from what the provider really downloads, not from spare fields the browser
        // could vary to save the same subtitle again and again.
        var historyKey = HistoryKeyFor(provider, request);
        var existingPath = SharedHistory.Value.Find(videoItem.Id, historyKey, path => IsBesideVideo(path, videoItem.Path));
        if (existingPath != null)
        {
            _logger.LogInformation("Reusing already downloaded subtitle {Path}", existingPath);
            return await FinishAsync(videoItem, existingPath, language, provider, alreadyDownloaded: true, null, cancellationToken).ConfigureAwait(false);
        }

        // A video only gets so many downloaded subtitles; without a limit a signed-in user could fill the disk
        string videoDir = Path.GetDirectoryName(videoItem.Path)!;
        string videoBaseName = Path.GetFileNameWithoutExtension(videoItem.Path);
        if (CountSubtitleFiles(videoDir, videoBaseName) >= MaxSubtitleFilesPerVideo)
        {
            return new DownloadSubtitleResponse
            {
                Success = false,
                Message = $"This video already has {MaxSubtitleFilesPerVideo} subtitle files. Remove some of them before downloading more."
            };
        }

        // Season packs hold every episode; tell the provider which one to take
        if (videoItem is Episode episodeItem)
        {
            request.SeasonNumber = episodeItem.ParentIndexNumber;
            request.EpisodeNumber = episodeItem.IndexNumber;
        }

        // 3. Download raw bytes
        byte[] rawBytes = await provider.DownloadAsync(request, cancellationToken).ConfigureAwait(false);
        if (rawBytes == null || rawBytes.Length == 0)
        {
            return new DownloadSubtitleResponse
            {
                Success = false,
                Message = "Downloaded subtitle file was empty."
            };
        }

        // 4. Decode to clean UTF-8 string (fixing Windows-1256, ISO-8859, etc.)
        string srtText = SubtitleFormatConverter.DecodeBytesToUtf8(rawBytes, language);

        // 5. Save beside the video file so Jellyfin picks it up as an external subtitle
        string savedFilePath;
        try
        {
            savedFilePath = GetAvailableSubtitlePath(videoDir, videoBaseName, language, flags, provider.Name, File.Exists);

            await File.WriteAllTextAsync(savedFilePath, srtText, System.Text.Encoding.UTF8, cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("Saved downloaded subtitle to {Path}", savedFilePath);
            SharedHistory.Value.Add(videoItem.Id, historyKey, savedFilePath);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to write subtitle file beside {Path}", videoItem.Path);
            return new DownloadSubtitleResponse
            {
                Success = false,
                Message = $"The subtitle could not be saved beside the video file: {ex.Message}"
            };
        }

        return await FinishAsync(videoItem, savedFilePath, language, provider, alreadyDownloaded: false, request.ProviderNote, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Most subtitle files (.srt) kept beside one video.
    /// </summary>
    public const int MaxSubtitleFilesPerVideo = 30;

    /// <summary>
    /// Finds the enabled provider a download request is for: by the id prefix the search gave
    /// ("os:", "subdl:", "jf:"), otherwise by name. Disabled providers are never returned.
    /// </summary>
    /// <param name="providers">All providers.</param>
    /// <param name="providerName">Provider name from the request.</param>
    /// <param name="subtitleId">Subtitle id from the request.</param>
    /// <returns>The provider, or null.</returns>
    public static ISubtitleSourceProvider? ResolveProvider(IEnumerable<ISubtitleSourceProvider> providers, string? providerName, string? subtitleId)
    {
        var enabled = providers.Where(p => p.IsEnabled).ToList();
        string id = subtitleId ?? string.Empty;
        string? byPrefix =
            id.StartsWith("os:", StringComparison.OrdinalIgnoreCase) ? "OpenSubtitles"
            : id.StartsWith("subdl:", StringComparison.OrdinalIgnoreCase) ? "SubDL"
            : id.StartsWith("jf:", StringComparison.OrdinalIgnoreCase) ? "Jellyfin"
            : null;

        return enabled.FirstOrDefault(p => string.Equals(p.Name, byPrefix ?? providerName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// History key for a download request, built only from the fields the provider downloads by.
    /// </summary>
    /// <param name="provider">The provider.</param>
    /// <param name="request">The request.</param>
    /// <returns>The key.</returns>
    public static string HistoryKeyFor(ISubtitleSourceProvider provider, DownloadSubtitleRequest request)
    {
        return provider switch
        {
            SubdlProvider => DownloadHistory.KeyFor(provider.Name, null, request.DownloadUrl, request.SubtitleId),
            OpenSubtitlesProvider => DownloadHistory.KeyFor(provider.Name, OpenSubtitlesProvider.FileIdOf(request), null, null),
            JellyfinInternalProvider => DownloadHistory.KeyFor(provider.Name, JellyfinInternalProvider.SubtitleIdOf(request), null, null),
            _ => DownloadHistory.KeyFor(provider.Name, request.FileId, request.DownloadUrl, request.SubtitleId)
        };
    }

    /// <summary>
    /// History key for a search result; the same key its download is saved under.
    /// </summary>
    /// <param name="result">The search result.</param>
    /// <returns>The key.</returns>
    public static string HistoryKeyFor(SubtitleSearchResult result)
    {
        // Results from Jellyfin's own providers carry that provider's name ("Open Subtitles"), but are downloaded through "Jellyfin"
        string provider = result.Id.StartsWith("jf:", StringComparison.OrdinalIgnoreCase) ? "Jellyfin" : result.Provider;
        return string.Equals(provider, "SubDL", StringComparison.OrdinalIgnoreCase)
            ? DownloadHistory.KeyFor(provider, null, result.DownloadUrl, result.Id)
            : DownloadHistory.KeyFor(provider, result.FileId, result.DownloadUrl, result.Id);
    }

    /// <summary>
    /// Lists the subtitles this plugin has saved beside a video.
    /// </summary>
    /// <param name="video">The video.</param>
    /// <returns>The saved subtitles, oldest first.</returns>
    public List<DownloadedSubtitle> ListDownloaded(Video video)
    {
        if (string.IsNullOrEmpty(video.Path))
        {
            return new List<DownloadedSubtitle>();
        }

        string baseName = Path.GetFileNameWithoutExtension(video.Path);
        return SharedHistory.Value.EntriesFor(video.Id, path => IsBesideVideo(path, video.Path))
            .Select(e => DescribeDownloaded(e, baseName))
            .ToList();
    }

    /// <summary>
    /// Describes a saved subtitle from its history entry and file name ("Movie.sv.sdh.subdl.2.srt").
    /// </summary>
    /// <param name="entry">The history entry.</param>
    /// <param name="videoBaseName">The video's file name without extension.</param>
    /// <returns>The description.</returns>
    public static DownloadedSubtitle DescribeDownloaded(DownloadHistory.Entry entry, string videoBaseName)
    {
        string fileName = Path.GetFileName(entry.Path);
        string rest = fileName.StartsWith(videoBaseName + ".", StringComparison.Ordinal) ? fileName.Substring(videoBaseName.Length + 1) : fileName;
        var parts = rest.Split('.');
        string language = parts.Length > 1 ? parts[0] : "und";
        string provider = entry.Key.Split('|')[0];
        return new DownloadedSubtitle
        {
            FileName = fileName,
            Key = entry.Key,
            Language = language,
            LanguageName = LanguageCodes.DisplayName(language),
            Provider = LanguageCodes.ProviderDisplayName(provider),
            Forced = parts.Contains("forced", StringComparer.OrdinalIgnoreCase),
            HearingImpaired = parts.Contains("sdh", StringComparer.OrdinalIgnoreCase),
            DownloadedAt = entry.DownloadedAt
        };
    }

    /// <summary>
    /// Deletes a subtitle this plugin saved beside a video. Other files are never touched:
    /// the file must be in the plugin's own history for that video.
    /// </summary>
    /// <param name="video">The video.</param>
    /// <param name="fileName">File name of the subtitle, without folder.</param>
    /// <returns>Whether a file was deleted.</returns>
    public bool DeleteDownloaded(Video video, string? fileName)
    {
        if (string.IsNullOrEmpty(video.Path) || string.IsNullOrEmpty(fileName))
        {
            return false;
        }

        var entry = SharedHistory.Value.EntriesFor(video.Id, path => IsBesideVideo(path, video.Path))
            .FirstOrDefault(e => string.Equals(Path.GetFileName(e.Path), fileName, StringComparison.Ordinal));
        if (entry == null)
        {
            return false;
        }

        File.Delete(entry.Path);
        SharedHistory.Value.Remove(video.Id, entry.Path);
        _logger.LogInformation("Deleted downloaded subtitle {Path}", entry.Path);

        try
        {
            var refreshOptions = new MetadataRefreshOptions(new DirectoryService(_fileSystem))
            {
                MetadataRefreshMode = MetadataRefreshMode.FullRefresh,
                ImageRefreshMode = MetadataRefreshMode.None
            };
            _providerManager.QueueRefresh(video.Id, refreshOptions, RefreshPriority.High);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not refresh {ItemId} after deleting a subtitle", video.Id);
        }

        return true;
    }

    /// <summary>
    /// Counts the .srt files that belong to a video ("Movie.sv.srt", "Movie.en.subdl.2.srt" ...).
    /// </summary>
    /// <param name="dir">The video's folder.</param>
    /// <param name="baseName">The video's file name without extension.</param>
    /// <returns>The number of subtitle files.</returns>
    public static int CountSubtitleFiles(string dir, string baseName)
    {
        try
        {
            return Directory.EnumerateFiles(dir, "*.srt")
                .Count(f => Path.GetFileName(f).StartsWith(baseName + ".", StringComparison.Ordinal));
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private async Task<DownloadSubtitleResponse> FinishAsync(
        Video videoItem,
        string savedFilePath,
        string language,
        ISubtitleSourceProvider provider,
        bool alreadyDownloaded,
        string? providerNote,
        CancellationToken cancellationToken)
    {
        // Refresh the item so the subtitle stream shows up in the player (skipped when Jellyfin already knows the file)
        var known = alreadyDownloaded
            ? videoItem.GetMediaStreams()?.FirstOrDefault(s => s.Type == MediaStreamType.Subtitle && s.Path == savedFilePath)
            : null;
        if (known != null)
        {
            return BuildResponse(savedFilePath, language, provider, known.Index, alreadyDownloaded, null);
        }

        int? discoveredIndex = null;
        try
        {
            var refreshOptions = new MetadataRefreshOptions(new DirectoryService(_fileSystem))
            {
                MetadataRefreshMode = MetadataRefreshMode.FullRefresh,
                ImageRefreshMode = MetadataRefreshMode.None
            };

            await videoItem.RefreshMetadata(refreshOptions, cancellationToken).ConfigureAwait(false);
            _providerManager.QueueRefresh(videoItem.Id, refreshOptions, RefreshPriority.High);

            var subStream = videoItem.GetMediaStreams()?
                .FirstOrDefault(s => s.Type == MediaStreamType.Subtitle && s.Path == savedFilePath);
            discoveredIndex = subStream?.Index;
        }
        catch (Exception refEx)
        {
            _logger.LogWarning(refEx, "Metadata refresh encountered a minor issue for {ItemId}", videoItem.Id);
        }

        return BuildResponse(savedFilePath, language, provider, discoveredIndex, alreadyDownloaded, alreadyDownloaded ? null : providerNote);
    }

    private static DownloadSubtitleResponse BuildResponse(string savedFilePath, string language, ISubtitleSourceProvider provider, int? streamIndex, bool alreadyDownloaded, string? quotaInfo)
    {
        return new DownloadSubtitleResponse
        {
            Success = true,
            AlreadyDownloaded = alreadyDownloaded,
            Message = alreadyDownloaded
                ? "This subtitle was already downloaded; using the saved file."
                : "Subtitle downloaded and saved beside the video file.",
            FileName = Path.GetFileName(savedFilePath),
            FilePath = savedFilePath,
            Language = language,
            LanguageName = LanguageCodes.DisplayName(language),
            Provider = provider.Name,
            StreamIndex = streamIndex,
            QuotaInfo = quotaInfo
        };
    }

    /// <summary>
    /// True when a saved subtitle still exists in the video's folder (the video may have been moved or renamed).
    /// </summary>
    /// <param name="subtitlePath">Saved subtitle path.</param>
    /// <param name="videoPath">Video file path.</param>
    /// <returns>Whether the subtitle can be reused.</returns>
    public static bool IsBesideVideo(string subtitlePath, string videoPath)
    {
        if (string.IsNullOrEmpty(subtitlePath) || string.IsNullOrEmpty(videoPath) || !File.Exists(subtitlePath))
        {
            return false;
        }

        var subDir = Path.GetDirectoryName(Path.GetFullPath(subtitlePath));
        var videoDir = Path.GetDirectoryName(Path.GetFullPath(videoPath));
        var videoBase = Path.GetFileNameWithoutExtension(videoPath);
        return string.Equals(subDir, videoDir, StringComparison.Ordinal)
            && Path.GetFileName(subtitlePath).StartsWith(videoBase + ".", StringComparison.Ordinal);
    }

    private void MarkAlreadyDownloaded(Guid itemId, List<SubtitleSearchResult> results)
    {
        try
        {
            var video = _libraryManager.GetItemById(itemId) as Video;
            if (video == null || string.IsNullOrEmpty(video.Path) || results.Count == 0)
            {
                return;
            }

            var keys = SharedHistory.Value.KeysFor(itemId, path => IsBesideVideo(path, video.Path));
            foreach (var result in results)
            {
                result.HistoryKey = HistoryKeyFor(result);
                result.AlreadyDownloaded = keys.Contains(result.HistoryKey);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Could not check download history for {ItemId}", itemId);
        }
    }

    /// <summary>
    /// Picks a file name that does not overwrite an existing subtitle:
    /// Movie.sv.srt, then Movie.sv.opensubtitles.srt, then Movie.sv.opensubtitles.2.srt, .3 ...
    /// </summary>
    public static string GetAvailableSubtitlePath(string dir, string baseName, string language, string flags, string providerName, Func<string, bool> exists)
    {
        string plain = Path.Combine(dir, $"{baseName}.{language}{flags}.srt");
        if (!exists(plain))
        {
            return plain;
        }

        string provider = new string(providerName.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        string withProvider = Path.Combine(dir, $"{baseName}.{language}{flags}.{provider}.srt");
        if (!exists(withProvider))
        {
            return withProvider;
        }

        for (int i = 2; ; i++)
        {
            string numbered = Path.Combine(dir, $"{baseName}.{language}{flags}.{provider}.{i}.srt");
            if (!exists(numbered))
            {
                return numbered;
            }
        }
    }

    /// <summary>
    /// Tests connectivity for all or a specific provider.
    /// </summary>
    public async Task<List<ProviderTestResult>> TestProvidersAsync(string? specificProvider, CancellationToken cancellationToken)
    {
        var list = new List<ProviderTestResult>();
        var targetProviders = string.IsNullOrEmpty(specificProvider)
            ? _providers.ToList()
            : _providers.Where(p => string.Equals(p.Name, specificProvider, StringComparison.OrdinalIgnoreCase)).ToList();

        foreach (var p in targetProviders)
        {
            try
            {
                var result = await p.TestConnectionAsync(cancellationToken).ConfigureAwait(false);
                list.Add(result);
            }
            catch (Exception ex)
            {
                list.Add(new ProviderTestResult
                {
                    Provider = p.Name,
                    Success = false,
                    Message = ex.Message
                });
            }
        }

        return list;
    }

    /// <summary>
    /// A hash match tells us exactly which release the video file is, even when the file name
    /// (e.g. Radarr's "Movie (2019) WEBDL-1080p") has no release group. Use that release name
    /// to upgrade the match level of the other results.
    /// </summary>
    /// <param name="results">All results; updated in place.</param>
    public static void ApplyHashReference(List<SubtitleSearchResult> results)
    {
        var references = results
            .Where(r => r.IsHashMatch && !string.IsNullOrWhiteSpace(r.ReleaseName))
            .Select(r => r.ReleaseName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (references.Count == 0)
        {
            return;
        }

        foreach (var result in results)
        {
            if (result.IsHashMatch || result.IsReleaseMatch)
            {
                continue;
            }

            var best = references.Max(reference => ReleaseMatcher.Compare(reference, result.ReleaseName));
            if (best == ReleaseMatchLevel.Release)
            {
                result.IsReleaseMatch = true;
                result.IsSourceMatch = false;
                result.SyncScore += 40;
            }
            else if (best == ReleaseMatchLevel.Source && !result.IsSourceMatch)
            {
                result.IsSourceMatch = true;
                result.SyncScore += 15;
            }
        }
    }
}
