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
    /// Starts a job for the season of <paramref name="episode"/>, or returns the one already running.
    /// </summary>
    public SeasonJobStatus Start(Guid userId, Episode episode, string language, bool noSdh, bool noForced)
    {
        Cleanup();

        var seasonKey = $"{userId:N}|{episode.SeriesId:N}|{episode.ParentIndexNumber}|{language}";
        var running = _jobs.Values.FirstOrDefault(j => j.SeasonKey == seasonKey && j.State == SeasonJobState.Running);
        if (running != null)
        {
            return running.Snapshot();
        }

        var user = _userManager.GetUserById(userId) ?? throw new InvalidOperationException("Unknown user.");
        var episodes = _libraryManager.GetItemList(new InternalItemsQuery(user)
            {
                IncludeItemTypes = new[] { BaseItemKind.Episode },
                AncestorIds = new[] { episode.SeriesId },
                ParentIndexNumber = episode.ParentIndexNumber,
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
            SeriesName = episode.SeriesName,
            SeasonNumber = episode.ParentIndexNumber,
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
    /// <returns>Up to three candidates.</returns>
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
            // Already downloaded first: free and known to be this episode
            .OrderByDescending(r => r.AlreadyDownloaded)
            .Take(CandidatesPerEpisode)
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
                    await ProcessEpisodeAsync(job, episode, entry, excludedProviders, ct).ConfigureAwait(false);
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

    private async Task ProcessEpisodeAsync(Job job, Episode episode, SeasonJobEpisode entry, HashSet<string> excludedProviders, CancellationToken ct)
    {
        var query = SearchQueryBuilder.Build(episode, null, job.Language);
        var results = await _aggregator.SearchAllAsync(query, ct).ConfigureAwait(false);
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
                        ItemId = episode.Id,
                        SubtitleId = candidate.Id,
                        Provider = candidate.Provider,
                        Format = candidate.Format,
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
