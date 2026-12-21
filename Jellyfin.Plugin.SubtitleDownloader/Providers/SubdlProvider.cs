using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SubtitleDownloader.Models;
using Jellyfin.Plugin.SubtitleDownloader.Services;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SubtitleDownloader.Providers;

/// <summary>
/// Subtitle provider for SubDL API.
/// </summary>
public class SubdlProvider : ISubtitleSourceProvider
{
    private const string BaseApiUrl = "https://api.subdl.com/api/v1/subtitles";
    private const string BaseDlUrl = "https://dl.subdl.com";
    private const string DownloadHost = "dl.subdl.com";
    private const long MaxDownloadBytes = 20 * 1024 * 1024;
    private const long MaxSubtitleBytes = 10 * 1024 * 1024;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<SubdlProvider> _logger;

    public SubdlProvider(IHttpClientFactory httpClientFactory, ILogger<SubdlProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    private static readonly string UserAgent =
        $"SubtitleDownloaderPlus v{typeof(SubdlProvider).Assembly.GetName().Version?.ToString(3) ?? "1.0.0"}";

    private static readonly DownloadCache PackCache = new(maxEntries: 6, lifetime: TimeSpan.FromMinutes(20));

    public string Name => "SubDL";

    public bool IsEnabled => Plugin.Instance?.Configuration.SubdlEnabled ?? true;

    private string? ApiKey
    {
        get
        {
            var key = Plugin.Instance?.Configuration.SubdlApiKey;
            return string.IsNullOrWhiteSpace(key) ? null : key.Trim();
        }
    }

    public async Task<List<SubtitleSearchResult>> SearchAsync(SubtitleSearchQuery query, CancellationToken cancellationToken)
    {
        var results = new List<SubtitleSearchResult>();
        if (!IsEnabled)
        {
            return results;
        }

        string? apiKey = ApiKey;
        if (string.IsNullOrEmpty(apiKey))
        {
            // SubDL requires an API key (which is free on subdl.com)
            return results;
        }

        // Search by IMDb/TMDb id first (most precise); fall back to the title when SubDL does not know the id
        var attempts = new List<string>();
        if (!string.IsNullOrEmpty(query.ImdbId))
        {
            string imdb = query.ImdbId.StartsWith("tt", StringComparison.OrdinalIgnoreCase) ? query.ImdbId : $"tt{query.ImdbId}";
            attempts.Add($"imdb_id={Uri.EscapeDataString(imdb)}");
        }
        else if (!string.IsNullOrEmpty(query.TmdbId))
        {
            attempts.Add($"tmdb_id={Uri.EscapeDataString(query.TmdbId)}");
        }

        if (!string.IsNullOrEmpty(query.CleanTitle))
        {
            attempts.Add($"film_name={Uri.EscapeDataString(query.CleanTitle)}");
        }

        try
        {
            for (int i = 0; i < attempts.Count && results.Count == 0; i++)
            {
                bool isLast = i == attempts.Count - 1;
                await SearchOnceAsync(apiKey, attempts[i], query, results, reportApiErrors: isLast, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SubDL search failed for {Title}", query.CleanTitle);
            query.AddError($"SubDL: {ex.Message}");
        }

        return results;
    }

    private async Task SearchOnceAsync(
        string apiKey,
        string searchParam,
        SubtitleSearchQuery query,
        List<SubtitleSearchResult> results,
        bool reportApiErrors,
        CancellationToken cancellationToken)
    {
        var queryParams = new List<string>
        {
            $"api_key={Uri.EscapeDataString(apiKey)}",
            searchParam,
            "releases=1",
            "subs_per_page=30",
            "client=custom_integration"
            // No "hi" parameter: hi=1 means hearing-impaired ONLY and hi=0 means none of them
        };

        if (query.IsSeries)
        {
            queryParams.Add("type=tv");
            if (query.SeasonNumber.HasValue) queryParams.Add($"season_number={query.SeasonNumber.Value}");
            if (query.EpisodeNumber.HasValue) queryParams.Add($"episode_number={query.EpisodeNumber.Value}");
        }
        else
        {
            queryParams.Add("type=movie");
            if (query.ProductionYear.HasValue && searchParam.StartsWith("film_name=", StringComparison.Ordinal))
            {
                queryParams.Add($"year={query.ProductionYear.Value}");
            }
        }

        var subdlLanguages = LanguageCodes.ToSubdl(LanguageCodes.ParseList(query.Language));
        if (subdlLanguages.Length > 0)
        {
            queryParams.Add($"languages={subdlLanguages}");
        }

        var requestUrl = $"{BaseApiUrl}?" + string.Join("&", queryParams);
        using var client = _httpClientFactory.CreateClient("SubDL");
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await client.GetAsync(requestUrl, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            int code = (int)response.StatusCode;
            query.AddError(code switch
            {
                401 or 403 => $"SubDL: the API key was rejected (HTTP {code})",
                429 => $"SubDL: too many requests, try again in a minute (HTTP {code})",
                _ => $"SubDL: request failed (HTTP {code})"
            });
            return;
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var doc = JsonNode.Parse(json);
        if (!IsTrue(doc?["status"]))
        {
            var apiError = doc?["error"]?.ToString();
            _logger.LogDebug("SubDL returned no results for {Param}: {Error}", searchParam.Split('=')[0], apiError);
            // "Not found" for an id is expected before the title fallback; only report the final attempt
            if (reportApiErrors && !string.IsNullOrWhiteSpace(apiError) && !apiError.Contains("can't find", StringComparison.OrdinalIgnoreCase)
                && !apiError.Contains("not found", StringComparison.OrdinalIgnoreCase))
            {
                query.AddError($"SubDL: {apiError}");
            }

            return;
        }

        var subs = doc?["subtitles"] as JsonArray;
        if (subs == null)
        {
            return;
        }

        int skipped = 0;
        foreach (var item in subs)
        {
            try
            {
                var release = item?["release_name"]?.ToString() ?? string.Empty;
                // "language" is a code such as EN or BR_PT; older responses only had "lang" (e.g. "english")
                var langRaw = item?["language"]?.ToString();
                if (string.IsNullOrWhiteSpace(langRaw))
                {
                    langRaw = item?["lang"]?.ToString();
                }

                var lang = string.IsNullOrWhiteSpace(langRaw) ? "und" : langRaw;
                var url = item?["url"]?.ToString() ?? string.Empty;
                var author = item?["author"]?.ToString() ?? string.Empty;
                bool hi = IsTrue(item?["hi"]);
                bool isPack = IsTrue(item?["full_season"]);

                if (string.IsNullOrEmpty(url))
                {
                    continue;
                }

                string fullDlUrl = url.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? url : $"{BaseDlUrl}{url}";
                string subId = $"subdl:{url.GetHashCode():x8}";

                var matchLevel = ReleaseMatcher.Compare(query.ReleaseName, release);
                bool isReleaseMatch = matchLevel == ReleaseMatchLevel.Release;
                bool isSourceMatch = matchLevel == ReleaseMatchLevel.Source;

                int score = isReleaseMatch ? 60 : isSourceMatch ? 35 : 20;

                results.Add(new SubtitleSearchResult
                {
                    Id = subId,
                    Provider = Name,
                    Language = LanguageCodes.Normalize(lang),
                    LanguageName = LanguageCodes.DisplayName(lang),
                    ReleaseName = string.IsNullOrWhiteSpace(release) ? (query.CleanTitle + " (SubDL)") : release,
                    Format = "srt",
                    IsHashMatch = false,
                    IsReleaseMatch = isReleaseMatch,
                    IsSourceMatch = isSourceMatch,
                    HearingImpaired = hi,
                    Forced = IsTrue(item?["forced"]),
                    IsSeasonPack = isPack,
                    DownloadUrl = fullDlUrl,
                    Comment = string.IsNullOrEmpty(author) ? null : $"Author: {author}",
                    SyncScore = score
                });
            }
            catch (Exception ex)
            {
                skipped++;
                _logger.LogDebug(ex, "Failed to parse SubDL entry.");
            }
        }

        if (skipped > 0)
        {
            _logger.LogWarning("SubDL: skipped {Count} results that could not be read", skipped);
        }
    }

    // SubDL sends booleans as true/false, but also 1/0 or "1"/"0" in places
    public static bool IsTrue(JsonNode? node)
    {
        if (node is not JsonValue value)
        {
            return false;
        }

        if (value.TryGetValue<bool>(out var b))
        {
            return b;
        }

        if (value.TryGetValue<int>(out var i))
        {
            return i != 0;
        }

        if (value.TryGetValue<string>(out var s))
        {
            return s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    /// <summary>
    /// True only for https://dl.subdl.com/... on the default port without credentials.
    /// </summary>
    public static bool IsAllowedDownloadUrl(string? url, out Uri uri)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var parsed)
            && parsed.Scheme == Uri.UriSchemeHttps
            && string.Equals(parsed.Host, DownloadHost, StringComparison.OrdinalIgnoreCase)
            && parsed.IsDefaultPort
            && string.IsNullOrEmpty(parsed.UserInfo))
        {
            uri = parsed;
            return true;
        }

        uri = null!;
        return false;
    }

    public async Task<byte[]> DownloadAsync(DownloadSubtitleRequest request, CancellationToken cancellationToken)
    {
        if (request.PackEntry is { } entry)
        {
            return await ReadEntryAsync(entry, cancellationToken).ConfigureAwait(false);
        }

        var data = await FetchAsync(request.DownloadUrl, cancellationToken).ConfigureAwait(false);
        // SubDL often returns zip files. Extract if zip.
        if (data.Length >= 4 && data[0] == 0x50 && data[1] == 0x4B && data[2] == 0x03 && data[3] == 0x04)
        {
            using var ms = new MemoryStream(data);
            using var archive = new ZipArchive(ms, ZipArchiveMode.Read);

            var candidates = SubtitleEntries(archive);
            ZipArchiveEntry? bestEntry = null;
            if (request.EpisodeNumber.HasValue && candidates.Count > 1)
            {
                // A season pack: take exactly this episode, never "the biggest file"
                int index = EpisodeMatcher.PickEpisode(candidates.Select(e => e.FullName).ToList(), request.SeasonNumber, request.EpisodeNumber.Value);
                if (index < 0)
                {
                    var wanted = request.SeasonNumber.HasValue
                        ? $"S{request.SeasonNumber:00}E{request.EpisodeNumber:00}"
                        : $"episode {request.EpisodeNumber}";
                    throw new InvalidOperationException($"SubDL: this season pack has no subtitle for {wanted}.");
                }

                bestEntry = candidates[index];
            }
            else
            {
                bestEntry = candidates.OrderByDescending(e => e.Length).FirstOrDefault();
            }

            if (bestEntry != null)
            {
                return await ReadEntryAsync(bestEntry, cancellationToken).ConfigureAwait(false);
            }

            throw new InvalidDataException("SubDL archive contains no usable subtitles.");
        }

        return data;
    }

    internal static List<ZipArchiveEntry> SubtitleEntries(ZipArchive archive)
        => archive.Entries
            .Where(e => e.Length is > 0 and <= MaxSubtitleBytes)
            .Where(e => e.FullName.EndsWith(".srt", StringComparison.OrdinalIgnoreCase) ||
                        e.FullName.EndsWith(".vtt", StringComparison.OrdinalIgnoreCase))
            .ToList();

    private static async Task<byte[]> ReadEntryAsync(ZipArchiveEntry bestEntry, CancellationToken cancellationToken)
    {
        using var entryStream = bestEntry.Open();
        using var outMs = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await entryStream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            // entry.Length is only what the archive claims; enforce the limit while reading too
            if (outMs.Length + read > MaxSubtitleBytes)
            {
                throw new InvalidOperationException("Subtitle in SubDL archive is too large.");
            }

            outMs.Write(buffer, 0, read);
        }

        return outMs.ToArray();
    }

    internal async Task<byte[]> FetchAsync(string? downloadUrl, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(downloadUrl))
        {
            throw new ArgumentException("Download URL is required for SubDL provider.");
        }

        // The URL comes from the browser: only ever fetch from SubDL's own download host,
        // otherwise any signed-in user could make the server request internal addresses (SSRF).
        if (!IsAllowedDownloadUrl(downloadUrl, out var uri))
        {
            throw new ArgumentException("Refusing to download a SubDL subtitle from an unexpected address.");
        }

        using var client = _httpClientFactory.CreateClient(SafeDownloader.ClientName);
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);

        // Season packs are fetched once and reused for the other episodes (season downloads)
        byte[] data;
        if (!PackCache.TryGet(uri.AbsoluteUri, out data))
        {
            data = await SafeDownloader.GetBytesAsync(client, uri, MaxDownloadBytes, cancellationToken).ConfigureAwait(false);
            PackCache.Set(uri.AbsoluteUri, data);
        }

        return data;
    }

    /// <summary>
    /// Reads SubDL's answer to the test search. SubDL can answer "200 OK" with status false
    /// and an error text (e.g. a wrong API key), so the status code alone says too little.
    /// </summary>
    /// <param name="statusCode">HTTP status code.</param>
    /// <param name="body">Response body.</param>
    /// <returns>Whether the key works, and a message for the administrator.</returns>
    public static (bool Success, string Message) DescribeTestResponse(int statusCode, string? body)
    {
        JsonNode? doc = null;
        try
        {
            doc = string.IsNullOrWhiteSpace(body) ? null : JsonNode.Parse(body);
        }
        catch (JsonException)
        {
            // Not JSON: go by the status code
        }

        string? error = doc?["error"]?.ToString();
        if (statusCode is 401 or 403)
        {
            return (false, $"SubDL rejected the API key (HTTP {statusCode}).");
        }

        if (statusCode < 200 || statusCode > 299)
        {
            return (false, string.IsNullOrWhiteSpace(error) ? $"SubDL returned HTTP {statusCode}." : $"SubDL returned HTTP {statusCode}: {error}");
        }

        if (doc != null && !IsTrue(doc["status"]))
        {
            return (false, string.IsNullOrWhiteSpace(error) ? "SubDL did not accept the request." : $"SubDL: {error}");
        }

        return (true, "Connected, and the SubDL API key works.");
    }

    public async Task<ProviderTestResult> TestConnectionAsync(CancellationToken cancellationToken)
    {
        string? apiKey = ApiKey;
        if (string.IsNullOrEmpty(apiKey))
        {
            return new ProviderTestResult
            {
                Provider = Name,
                Success = false,
                Message = "SubDL API key is not configured. Get a free API key at subdl.com."
            };
        }

        try
        {
            using var client = _httpClientFactory.CreateClient("SubDL");
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);
            using var response = await client.GetAsync($"{BaseApiUrl}?api_key={Uri.EscapeDataString(apiKey)}&film_name=Inception&type=movie", cancellationToken).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var (ok, message) = DescribeTestResponse((int)response.StatusCode, body);
            return new ProviderTestResult { Provider = Name, Success = ok, Message = message };
        }
        catch (Exception ex)
        {
            return new ProviderTestResult
            {
                Provider = Name,
                Success = false,
                Message = $"Connection failed: {ex.Message}"
            };
        }
    }

}
