using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.SubtitleDownloader.Models;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SubtitleDownloader.Services;

/// <summary>
/// Downloads the best subtitle for every episode of a season in the background.
/// </summary>
public class SeasonDownloadService
{
    private const int CandidatesPerEpisode = 3;

    /// <summary>
    /// Gets how many season downloads one user may have running at the same time (from the settings, 1-10).
    /// </summary>
    public static int MaxRunningJobsPerUser
        => Math.Clamp(Plugin.Instance?.Configuration.MaxSeasonDownloadsPerUser ?? 2, 1, 10);

    private static readonly TimeSpan KeepFinishedJobs = TimeSpan.FromHours(2);

    private readonly SubtitleAggregatorService _aggregator;
    private readonly ILibraryManager _libraryManager;
    private readonly IUserManager _userManager;
    private readonly ILogger<SeasonDownloadService> _logger;
    private readonly ConcurrentDictionary<Guid, Job> _jobs = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="SeasonDownloadService"/> class.
    /// </summary>
    public SeasonDownloadService(
        SubtitleAggregatorService aggregator,
        ILibraryManager libraryManager,
        IUserManager userManager,
        ILogger<SeasonDownloadService> logger)
    {
        _aggregator = aggregator;
        _libraryManager = libraryManager;
        _userManager = userManager;
        _logger = logger;
    }

    /// <summary>
    /// Starts a job for one season of a series, or returns the one already running.
    /// Returns null when the user already has as many downloads running as allowed.
    /// </summary>
    public SeasonJobStatus? Start(Guid userId, Guid seriesId, int? seasonNumber, string? seriesName, string language, bool noSdh, bool noForced)
    {
        Cleanup();

        var seasonKey = $"{userId:N}|{seriesId:N}|{seasonNumber}|{language}";
        var running = _jobs.Values.FirstOrDefault(j => j.SeasonKey == seasonKey && j.State == SeasonJobState.Running);
        if (running != null)
        {
            return running.Snapshot();
        }

        // Each job searches and downloads for a whole season; a handful at once is plenty
        if (_jobs.Values.Count(j => j.UserId == userId && j.State == SeasonJobState.Running) >= MaxRunningJobsPerUser)
        {
            return null;
        }

        var user = _userManager.GetUserById(userId) ?? throw new InvalidOperationException("Unknown user.");
        var episodes = _libraryManager.GetItemList(new InternalItemsQuery(user)
            {
                IncludeItemTypes = new[] { BaseItemKind.Episode },
                AncestorIds = new[] { seriesId },
                ParentIndexNumber = seasonNumber,
                IsVirtualItem = false,
                Recursive = true
            })
            .OfType<Episode>()
            .Where(e => !string.IsNullOrEmpty(e.Path))
            .OrderBy(e => e.IndexNumber ?? int.MaxValue)
            .ThenBy(e => e.SortName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var job = new Job(Guid.NewGuid(), userId, seasonKey)
        {
            SeriesName = seriesName,
            SeasonNumber = seasonNumber,
            Language = language,
            NoSdh = noSdh,
            NoForced = noForced
        };

        foreach (var e in episodes)
        {
            job.Episodes.Add(new SeasonJobEpisode
            {
                ItemId = e.Id,
                Label = Label(e),
                State = SeasonEpisodeState.Pending
            });
        }

        _jobs[job.Id] = job;
        _ = Task.Run(() => RunAsync(job, episodes));
        return job.Snapshot();
    }

    /// <summary>
    /// Gets a job's progress; only its owner may see it.
    /// </summary>
    public SeasonJobStatus? Get(Guid jobId, Guid userId)
        => _jobs.TryGetValue(jobId, out var job) && job.UserId == userId ? job.Snapshot() : null;

    /// <summary>
    /// Stops a running job after the episode it is working on.
    /// </summary>
    public bool Cancel(Guid jobId, Guid userId)
    {
        if (!_jobs.TryGetValue(jobId, out var job) || job.UserId != userId)
        {
            return false;
        }

        job.Cancellation.Cancel();
        return true;
    }

    /// <summary>
    /// Picks the subtitles to try for one episode, best first.
    /// </summary>
    /// <param name="results">Ranked search results.</param>
    /// <param name="language">Wanted language code.</param>
    /// <param name="noSdh">Skip SDH subtitles.</param>
    /// <param name="noForced">Skip forced subtitles.</param>
    /// <param name="excludedProviders">Providers that can no longer be used (e.g. out of quota).</param>
    /// <returns>Up to three candidates plus the local pack entry if needed as a fallback.</returns>
    public static List<SubtitleSearchResult> SelectCandidates(
        IEnumerable<SubtitleSearchResult> results,
        string language,
        bool noSdh,
        bool noForced,
        ICollection<string> excludedProviders)
    {
        return results
            .Where(r => string.Equals(LanguageCodes.Normalize(r.Language), language, StringComparison.OrdinalIgnoreCase))
            .Where(r => !noSdh || !r.HearingImpaired)
            .Where(r => !noForced || !r.Forced)
            .Where(r => !excludedProviders.Contains(r.Provider))
            // Preserve provider ranking within each tier. Prefer the local pack on ties.
            .OrderByDescending(r => r.AlreadyDownloaded)
            .ThenByDescending(r => r.IsHashMatch)
            .ThenByDescending(r => r.IsReleaseMatch)
            .ThenByDescending(r => r.IsSourceMatch)
            .ThenByDescending(r => r is SeasonPack.Match)
            .Where((r, index) => index < CandidatesPerEpisode || r is SeasonPack.Match)
            .ToList();
    }

    /// <summary>
    /// True when the episode already has a subtitle track (embedded or external) in the language.
    /// </summary>
    public static bool HasSubtitle(IEnumerable<MediaStream>? streams, string language)
        => streams?.Any(s => s.Type == MediaStreamType.Subtitle
            && string.Equals(LanguageCodes.Normalize(s.Language), language, StringComparison.OrdinalIgnoreCase)) == true;

    /// <summary>
    /// True for OpenSubtitles errors that mean no more downloads today.
    /// </summary>
    public static bool IsQuotaError(string? message)
        => !string.IsNullOrEmpty(message)
            && (message.Contains("HTTP 406", StringComparison.OrdinalIgnoreCase)
                || message.Contains("download limit", StringComparison.OrdinalIgnoreCase)
                || message.Contains("quota", StringComparison.OrdinalIgnoreCase));

    private static string Label(Episode e)
    {
        var number = e.IndexNumber.HasValue
            ? $"S{e.ParentIndexNumber ?? 0:00}E{e.IndexNumber.Value:00}"
            : string.Empty;
        return string.IsNullOrEmpty(number) ? e.Name : $"{number} · {e.Name}";
    }

    private async Task RunAsync(Job job, List<Episode> episodes)
    {
        var ct = job.Cancellation.Token;
        var excludedProviders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        SeasonPack? pack = null;
        bool searchedPack = false;
        try
        {
            for (int i = 0; i < episodes.Count; i++)
            {
                if (ct.IsCancellationRequested)
                {
                    break;
                }

                var episode = episodes[i];
                var entry = job.Episodes[i];

                if (HasSubtitle(episode.GetMediaStreams(), job.Language))
                {
                    job.Update(entry, SeasonEpisodeState.Skipped);
                    continue;
                }

                job.Update(entry, SeasonEpisodeState.Working);
                try
                {
                    if (!searchedPack && episode.ParentIndexNumber.HasValue && episode.IndexNumber.HasValue)
                    {
                        searchedPack = true;
                        pack = await FindPackAsync(job, episode, episodes.Skip(i), ct).ConfigureAwait(false);
                    }

                    await ProcessEpisodeAsync(job, episode, entry, excludedProviders, pack, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    job.Update(entry, SeasonEpisodeState.Pending);
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Season download failed for {Episode}", entry.Label);
                    job.Update(entry, SeasonEpisodeState.Failed, message: ex.Message);
                }

                // Be gentle with the providers' rate limits
                await Task.Delay(TimeSpan.FromMilliseconds(500), ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // cancelled while waiting
        }
        finally
        {
            pack?.Dispose();
            job.Finish(ct.IsCancellationRequested ? SeasonJobState.Cancelled : SeasonJobState.Done);
            _logger.LogInformation(
                "Season subtitle download for {Series} season {Season} finished: {Done} downloaded, {Reused} reused, {Skipped} skipped, {Failed} failed",
                job.SeriesName,
                job.SeasonNumber,
                job.Count(SeasonEpisodeState.Done),
                job.Count(SeasonEpisodeState.Reused),
                job.Count(SeasonEpisodeState.Skipped),
                job.Count(SeasonEpisodeState.Failed) + job.Count(SeasonEpisodeState.NotFound));
        }
    }

    internal static IEnumerable<SubtitleSearchResult> RankPacks(
        IEnumerable<SubtitleSearchResult> results, IReadOnlyList<string> videos)
        => results.Where(r => r.IsSeasonPack || EpisodeMatcher.LooksLikeSeasonPack(r.ReleaseName))
            .DistinctBy(r => r.DownloadUrl)
            .OrderByDescending(r => videos.Sum(v => (int)ReleaseMatcher.Compare(v, r.ReleaseName)));

    private async Task<SeasonPack?> FindPackAsync(Job job, Episode first, IEnumerable<Episode> remaining, CancellationToken ct)
    {
        var provider = _aggregator.Subdl;
        if (provider == null || string.IsNullOrWhiteSpace(first.SeriesName))
        {
            return null;
        }

        try
        {
            var season = first.ParentIndexNumber!.Value;
            var missing = remaining.Where(e => e.ParentIndexNumber == season && e.IndexNumber.HasValue
                && !HasSubtitle(e.GetMediaStreams(), job.Language)).ToList();
            var videos = missing.Select(e => Path.GetFileName(e.Path)!).ToList();
            // Episode IDs refer to the episode, not the series.
            var query = new SubtitleSearchQuery
            {
                IsSeries = true, CleanTitle = first.SeriesName, SeasonNumber = season, Language = job.Language
            };
            if (first.Series is { } series)
            {
                series.ProviderIds.TryGetValue("Imdb", out var imdb);
                series.ProviderIds.TryGetValue("Tmdb", out var tmdb);
                query.ImdbId = imdb;
                query.TmdbId = tmdb;
            }

            var results = await provider.SearchAsync(query, ct).ConfigureAwait(false);
            var ranked = RankPacks(results, videos);
            foreach (var result in SelectCandidates(ranked, job.Language, job.NoSdh, job.NoForced, Array.Empty<string>()))
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var bytes = await provider.FetchAsync(result.DownloadUrl, ct).ConfigureAwait(false);
                    var pack = new SeasonPack(result, bytes);
                    if (missing.Any(e => pack.Find(season, e.IndexNumber!.Value, Path.GetFileName(e.Path), job.NoSdh, job.NoForced) != null))
                    {
                        return pack;
                    }

                    pack.Dispose();
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    _logger.LogWarning(ex, "Could not open SubDL pack {Release}", result.ReleaseName);
                }
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Season pack search failed for {Series}", first.SeriesName);
        }

        return null;
    }

    private async Task ProcessEpisodeAsync(Job job, Episode episode, SeasonJobEpisode entry, HashSet<string> excludedProviders, SeasonPack? pack, CancellationToken ct)
    {
        var query = SearchQueryBuilder.Build(episode, null, job.Language);
        var results = await _aggregator.SearchAllAsync(query, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (pack != null && episode.ParentIndexNumber is int season && episode.IndexNumber is int number)
        {
            results.RemoveAll(r => r.Provider == "SubDL" && (r.IsSeasonPack || r.DownloadUrl == pack.DownloadUrl));
            if (pack.Find(season, number, query.ReleaseName, job.NoSdh, job.NoForced) is { } match)
            {
                results.Add(match);
                SubtitleAggregatorService.ApplyHashReference(results);
            }
        }

        var candidates = SelectCandidates(results, job.Language, job.NoSdh, job.NoForced, excludedProviders);

        if (candidates.Count == 0)
        {
            job.Update(entry, SeasonEpisodeState.NotFound);
            return;
        }

        string? lastError = null;
        foreach (var candidate in candidates)
        {
            if (excludedProviders.Contains(candidate.Provider))
            {
                continue;
            }

            try
            {
                var response = await _aggregator.DownloadAndApplyAsync(
                    new DownloadSubtitleRequest
                    {
                        PackEntry = (candidate as SeasonPack.Match)?.Entry,
                        ItemId = episode.Id,
                        SubtitleId = candidate.Id,
                        Provider = candidate.Provider,
                        Language = candidate.Language,
                        DownloadUrl = candidate.DownloadUrl,
                        FileId = candidate.FileId,
                        Forced = candidate.Forced,
                        HearingImpaired = candidate.HearingImpaired
                    },
                    ct).ConfigureAwait(false);

                if (response.Success)
                {
                    job.Update(
                        entry,
                        response.AlreadyDownloaded ? SeasonEpisodeState.Reused : SeasonEpisodeState.Done,
                        provider: candidate.Provider,
                        releaseName: candidate.ReleaseName);
                    return;
                }

                lastError = response.Message;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
                if (candidate.Provider.Equals("OpenSubtitles", StringComparison.OrdinalIgnoreCase) && IsQuotaError(ex.Message))
                {
                    // Out of OpenSubtitles downloads for today: carry on with the other sources
                    excludedProviders.Add(candidate.Provider);
                    job.AddNote(ex.Message);
                }
            }
        }

        job.Update(entry, SeasonEpisodeState.Failed, message: lastError);
    }

    private void Cleanup()
    {
        var cutoff = DateTime.UtcNow - KeepFinishedJobs;
        foreach (var old in _jobs.Values.Where(j => j.State != SeasonJobState.Running && j.FinishedAt < cutoff).ToList())
        {
            _jobs.TryRemove(old.Id, out _);
        }
    }

    private sealed class Job
    {
        private readonly object _lock = new();

        public Job(Guid id, Guid userId, string seasonKey)
        {
            Id = id;
            UserId = userId;
            SeasonKey = seasonKey;
        }

        public Guid Id { get; }

        public Guid UserId { get; }

        public string SeasonKey { get; }

        public string? SeriesName { get; init; }

        public int? SeasonNumber { get; init; }

        public string Language { get; init; } = "en";

        public bool NoSdh { get; init; }

        public bool NoForced { get; init; }

        public SeasonJobState State { get; private set; } = SeasonJobState.Running;

        public DateTime FinishedAt { get; private set; } = DateTime.MaxValue;

        public CancellationTokenSource Cancellation { get; } = new();

        public List<SeasonJobEpisode> Episodes { get; } = new();

        private List<string> Notes { get; } = new();

        public void Update(SeasonJobEpisode entry, SeasonEpisodeState state, string? message = null, string? provider = null, string? releaseName = null)
        {
            lock (_lock)
            {
                entry.State = state;
                entry.Message = message;
                entry.Provider = provider;
                entry.ReleaseName = releaseName;
            }
        }

        public void AddNote(string note)
        {
            lock (_lock)
            {
                if (!Notes.Contains(note))
                {
                    Notes.Add(note);
                }
            }
        }

        public void Finish(SeasonJobState state)
        {
            lock (_lock)
            {
                State = state;
                FinishedAt = DateTime.UtcNow;
            }
        }

        public int Count(SeasonEpisodeState state)
        {
            lock (_lock)
            {
                return Episodes.Count(e => e.State == state);
            }
        }

        public SeasonJobStatus Snapshot()
        {
            lock (_lock)
            {
                return new SeasonJobStatus
                {
                    Id = Id,
                    State = State,
                    SeriesName = SeriesName,
                    SeasonNumber = SeasonNumber,
                    Language = Language,
                    LanguageName = LanguageCodes.DisplayName(Language),
                    Notes = Notes.ToList(),
                    Episodes = Episodes.Select(e => new SeasonJobEpisode
                    {
                        ItemId = e.ItemId,
                        Label = e.Label,
                        State = e.State,
                        Message = e.Message,
                        Provider = e.Provider,
                        ReleaseName = e.ReleaseName
                    }).ToList()
                };
            }
        }
    }
}
