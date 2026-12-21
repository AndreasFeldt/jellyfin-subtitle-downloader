using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SubtitleDownloader.Configuration;
using Jellyfin.Plugin.SubtitleDownloader.Models;
using Jellyfin.Plugin.SubtitleDownloader.Services;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SubtitleDownloader.Providers;

/// <summary>
/// Subtitle provider for OpenSubtitles.com REST API (v2).
/// </summary>
public class OpenSubtitlesProvider : ISubtitleSourceProvider
{
    private const string BaseUrl = "https://api.opensubtitles.com/api/v1";
    private const long MaxSubtitleBytes = 10 * 1024 * 1024;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<OpenSubtitlesProvider> _logger;
    private string? _cachedJwtToken;
    private string? _cachedJwtFor;
    private DateTime _jwtExpiresAt = DateTime.MinValue;

    public OpenSubtitlesProvider(IHttpClientFactory httpClientFactory, ILogger<OpenSubtitlesProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public string Name => "OpenSubtitles";

    /// <summary>
    /// Turns an unsuccessful OpenSubtitles response into a readable message.
    /// </summary>
    // OpenSubtitles regularly answers 502/503/504 for a few seconds under load; try again before giving up.
    private static readonly TimeSpan[] RetryDelays = { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3) };

    public static bool IsTransient(HttpStatusCode status) =>
        status is HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout;

    public static async Task<HttpResponseMessage> SendWithRetryAsync(
        Func<Task<HttpResponseMessage>> send,
        CancellationToken cancellationToken,
        TimeSpan[]? delays = null)
    {
        delays ??= RetryDelays;
        for (int attempt = 0; ; attempt++)
        {
            HttpResponseMessage response;
            try
            {
                response = await send().ConfigureAwait(false);
            }
            catch (HttpRequestException) when (attempt < delays.Length)
            {
                await Task.Delay(delays[attempt], cancellationToken).ConfigureAwait(false);
                continue;
            }

            if (!IsTransient(response.StatusCode) || attempt >= delays.Length)
            {
                return response;
            }

            response.Dispose();
            await Task.Delay(delays[attempt], cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<string> DescribeErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        string? apiMessage = null;
        try
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var node = JsonNode.Parse(body);
            apiMessage = node?["message"]?.ToString() ?? node?["errors"]?[0]?.ToString();
        }
        catch
        {
            // Body was not JSON
        }

        int code = (int)response.StatusCode;
        string reason = code switch
        {
            401 => "the API key or login was rejected",
            403 => "access denied",
            406 => "the daily download limit has been reached",
            429 => "too many requests, try again in a minute",
            >= 500 => "the service is having problems",
            _ => "request failed"
        };

        return string.IsNullOrWhiteSpace(apiMessage)
            ? $"OpenSubtitles: {reason} (HTTP {code})"
            : $"OpenSubtitles: {reason} (HTTP {code}): {apiMessage}";
    }

    public bool IsEnabled => Plugin.Instance?.Configuration.OpenSubtitlesEnabled ?? true;

    private string ApiKey
    {
        get
        {
            var key = Plugin.Instance?.Configuration.OpenSubtitlesApiKey;
            return string.IsNullOrWhiteSpace(key) ? "gUCLWGoAg2PmyseoTM0INFFVPcDCeDlT" : key.Trim();
        }
    }

    // OpenSubtitles asks for "AppName vX.Y"; generic or borrowed agents get throttled
    private static readonly string UserAgent =
        $"SubtitleDownloaderPlus v{typeof(OpenSubtitlesProvider).Assembly.GetName().Version?.ToString(3) ?? "1.0.0"}";

    private HttpClient CreateClient()
    {
        var client = _httpClientFactory.CreateClient("OpenSubtitles");
        client.DefaultRequestHeaders.Clear();
        client.DefaultRequestHeaders.Add("Api-Key", ApiKey);
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    /// <summary>
    /// Logs in if an account is configured. Returns the token (null without a working login) and,
    /// when the login failed, why: downloads then use the smaller anonymous quota.
    /// </summary>
    private async Task<(string? Token, string? Error)> GetAuthTokenAsync(CancellationToken cancellationToken)
    {
        var config = Plugin.Instance?.Configuration;
        if (config == null || string.IsNullOrWhiteSpace(config.OpenSubtitlesUsername) || string.IsNullOrWhiteSpace(config.OpenSubtitlesPassword))
        {
            return (null, null);
        }

        // A token belongs to the account it was issued for: changed settings mean a new login
        string account = $"{ApiKey}\n{config.OpenSubtitlesUsername.Trim()}\n{config.OpenSubtitlesPassword.Trim()}";
        if (!string.IsNullOrEmpty(_cachedJwtToken) && _cachedJwtFor == account && DateTime.UtcNow < _jwtExpiresAt)
        {
            return (_cachedJwtToken, null);
        }

        try
        {
            using var client = CreateClient();
            var payload = new
            {
                username = config.OpenSubtitlesUsername.Trim(),
                password = config.OpenSubtitlesPassword.Trim()
            };

            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await client.PostAsync($"{BaseUrl}/login", content, cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                var doc = JsonNode.Parse(json);
                _cachedJwtToken = doc?["token"]?.GetValue<string>();
                _cachedJwtFor = account;
                _jwtExpiresAt = DateTime.UtcNow.AddHours(12);
                return (_cachedJwtToken, null);
            }

            var reason = await DescribeErrorAsync(response, cancellationToken).ConfigureAwait(false);
            _logger.LogWarning("OpenSubtitles login failed: {Reason}", reason);
            return (null, $"OpenSubtitles login failed, using the anonymous download quota ({reason})");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to authenticate with OpenSubtitles.com.");
            return (null, $"OpenSubtitles login failed, using the anonymous download quota ({ex.Message})");
        }
    }

    public async Task<List<SubtitleSearchResult>> SearchAsync(SubtitleSearchQuery query, CancellationToken cancellationToken)
    {
        var results = new List<SubtitleSearchResult>();
        if (!IsEnabled)
        {
            return results;
        }

        using var client = CreateClient();
        string osLanguages = LanguageCodes.ToOpenSubtitles(LanguageCodes.ParseList(query.Language));

        // 1. If we have a MovieHash, query by hash first for guaranteed 100% sync match!
        if (!string.IsNullOrEmpty(query.MovieHash))
        {
            try
            {
                var hashUrl = $"{BaseUrl}/subtitles?moviehash={Uri.EscapeDataString(query.MovieHash)}";
                if (osLanguages.Length > 0)
                {
                    hashUrl += $"&languages={osLanguages}";
                }

                var hashResults = await ExecuteSearchUrlAsync(client, hashUrl, isHashMatch: true, query, cancellationToken).ConfigureAwait(false);
                results.AddRange(hashResults);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "OpenSubtitles hash search failed for hash {Hash}", query.MovieHash);
                query.AddError(ex is HttpRequestException ? ex.Message : $"OpenSubtitles: {ex.Message}");
            }
        }

        // 2. Query by IMDb ID or TMDB ID or Title
        try
        {
            var searchParams = new List<string>();

            if (!string.IsNullOrEmpty(query.ImdbId))
            {
                string imdb = query.ImdbId.StartsWith("tt", StringComparison.OrdinalIgnoreCase) ? query.ImdbId.Substring(2) : query.ImdbId;
                searchParams.Add($"imdb_id={Uri.EscapeDataString(imdb)}");
            }
            else if (!string.IsNullOrEmpty(query.TmdbId))
            {
                searchParams.Add($"tmdb_id={Uri.EscapeDataString(query.TmdbId)}");
            }
            else if (!string.IsNullOrEmpty(query.CleanTitle))
            {
                searchParams.Add($"query={Uri.EscapeDataString(query.CleanTitle)}");
            }

            if (osLanguages.Length > 0)
            {
                searchParams.Add($"languages={osLanguages}");
            }

            if (query.IsSeries)
            {
                if (query.SeasonNumber.HasValue)
                {
                    searchParams.Add($"season_number={query.SeasonNumber.Value}");
                }
                if (query.EpisodeNumber.HasValue)
                {
                    searchParams.Add($"episode_number={query.EpisodeNumber.Value}");
                }
            }
            else if (query.ProductionYear.HasValue)
            {
                searchParams.Add($"year={query.ProductionYear.Value}");
            }

            if (searchParams.Count > 0)
            {
                var searchUrl = $"{BaseUrl}/subtitles?" + string.Join("&", searchParams);
                var metaResults = await ExecuteSearchUrlAsync(client, searchUrl, isHashMatch: false, query, cancellationToken).ConfigureAwait(false);

                // Deduplicate with existing hash results
                foreach (var r in metaResults)
                {
                    if (!results.Exists(x => x.Id == r.Id))
                    {
                        results.Add(r);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "OpenSubtitles metadata search failed for title {Title}", query.CleanTitle);
            query.AddError(ex is HttpRequestException ? ex.Message : $"OpenSubtitles: {ex.Message}");
        }

        return results;
    }

    private async Task<List<SubtitleSearchResult>> ExecuteSearchUrlAsync(
        HttpClient client,
        string url,
        bool isHashMatch,
        SubtitleSearchQuery query,
        CancellationToken cancellationToken)
    {
        var list = new List<SubtitleSearchResult>();
        using var response = await SendWithRetryAsync(() => client.GetAsync(url, cancellationToken), cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(await DescribeErrorAsync(response, cancellationToken).ConfigureAwait(false));
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var doc = JsonNode.Parse(json);
        var dataArray = doc?["data"]?.AsArray();
        if (dataArray == null)
        {
            return list;
        }

        foreach (var item in dataArray)
        {
            try
            {
                var attributes = item?["attributes"];
                if (attributes == null) continue;

                var subId = attributes["subtitle_id"]?.ToString() ?? item?["id"]?.ToString() ?? string.Empty;
                var lang = attributes["language"]?.ToString() ?? "en";
                var release = attributes["release"]?.ToString() ?? string.Empty;
                var files = attributes["files"]?.AsArray();
                string? fileId = null;
                string format = "srt";

                if (files != null && files.Count > 0)
                {
                    fileId = files[0]?["file_id"]?.ToString();
                    var fn = files[0]?["file_name"]?.ToString();
                    if (!string.IsNullOrEmpty(fn) && fn.EndsWith(".vtt", StringComparison.OrdinalIgnoreCase))
                    {
                        format = "vtt";
                    }
                }

                if (string.IsNullOrEmpty(fileId))
                {
                    fileId = subId;
                }

                bool hearingImpaired = attributes["hearing_impaired"]?.GetValue<bool>() ?? false;
                bool forced = attributes["foreign_parts_only"]?.GetValue<bool>() ?? false;
                float? rating = attributes["ratings"]?.GetValue<float>();
                int? downloads = attributes["download_count"]?.GetValue<int>();
                var comments = attributes["comments"]?.ToString();

                // Compute release match
                var matchLevel = ReleaseMatcher.Compare(query.ReleaseName, release);
                bool isReleaseMatch = matchLevel == ReleaseMatchLevel.Release;
                bool isSourceMatch = matchLevel == ReleaseMatchLevel.Source;

                int score = 0;
                if (isHashMatch) score += 100;
                if (isReleaseMatch) score += 40;
                if (isSourceMatch) score += 15;
                if (downloads.HasValue && downloads.Value > 1000) score += 10;
                if (rating.HasValue && rating.Value > 4) score += 10;

                list.Add(new SubtitleSearchResult
                {
                    Id = $"os:{fileId}",
                    FileId = fileId,
                    Provider = Name,
                    Language = LanguageCodes.Normalize(lang),
                    LanguageName = LanguageCodes.DisplayName(lang),
                    ReleaseName = string.IsNullOrWhiteSpace(release) ? (query.CleanTitle + " Subtitle") : release,
                    Format = format,
                    IsHashMatch = isHashMatch,
                    IsReleaseMatch = isReleaseMatch,
                    IsSourceMatch = isSourceMatch,
                    HearingImpaired = hearingImpaired,
                    Forced = forced,
                    Rating = rating,
                    DownloadCount = downloads,
                    Comment = comments,
                    SyncScore = score
                });
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Failed to parse OpenSubtitles item.");
            }
        }

        return list;
    }

    /// <summary>
    /// The numeric OpenSubtitles file id of a download request, or an empty string if it has none.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The id as digits.</returns>
    public static string FileIdOf(DownloadSubtitleRequest request)
    {
        string raw = !string.IsNullOrEmpty(request.FileId)
            ? request.FileId
            : request.SubtitleId.StartsWith("os:", StringComparison.OrdinalIgnoreCase)
                ? request.SubtitleId.Substring(3)
                : request.SubtitleId;
        return int.TryParse(raw, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int id) && id > 0
            ? id.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : string.Empty;
    }

    /// <summary>
    /// True for an https link to a named internet host: no IP addresses, no single-label
    /// (local network) names, no credentials, default port only.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <param name="uri">The parsed link.</param>
    /// <returns>Whether the server may fetch it.</returns>
    public static bool IsAllowedDownloadLink(string? link, out Uri uri)
        => SafeDownloader.IsPublicHttps(link, out uri);

    public async Task<byte[]> DownloadAsync(DownloadSubtitleRequest request, CancellationToken cancellationToken)
    {
        string fileId = FileIdOf(request);
        if (fileId.Length == 0)
        {
            throw new InvalidOperationException("OpenSubtitles: the subtitle id is not valid.");
        }

        using var client = CreateClient();

        // Check if user has token
        var (token, loginError) = await GetAuthTokenAsync(cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrEmpty(token))
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var downloadPayload = new { file_id = int.Parse(fileId, System.Globalization.CultureInfo.InvariantCulture), sub_format = "srt" };
        var payloadJson = JsonSerializer.Serialize(downloadPayload);

        using var response = await SendWithRetryAsync(
            () => client.PostAsync($"{BaseUrl}/download", new StringContent(payloadJson, Encoding.UTF8, "application/json"), cancellationToken),
            cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                // The saved login may have been revoked: log in again next time
                _cachedJwtToken = null;
            }

            throw new InvalidOperationException(await DescribeErrorAsync(response, cancellationToken).ConfigureAwait(false));
        }

        var responseJson = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var doc = JsonNode.Parse(responseJson);
        var downloadLink = doc?["link"]?.GetValue<string>();

        var remaining = doc?["remaining"]?.ToString();
        // Told to the user who asked for this download, nobody else
        var notes = new List<string>();
        if (!string.IsNullOrEmpty(loginError))
        {
            notes.Add(loginError);
        }

        if (!string.IsNullOrWhiteSpace(remaining))
        {
            notes.Add($"{remaining} OpenSubtitles downloads left today");
        }

        request.ProviderNote = notes.Count > 0 ? string.Join("; ", notes) : null;

        if (string.IsNullOrEmpty(downloadLink))
        {
            throw new InvalidOperationException("OpenSubtitles did not return a valid download link.");
        }

        // The link is fetched by this server, so it must be an ordinary https address on the internet
        if (!IsAllowedDownloadLink(downloadLink, out var downloadUri))
        {
            throw new InvalidOperationException("OpenSubtitles returned a download link this server will not fetch.");
        }

        // Fetch the subtitle itself; redirects are checked the same way
        using var fileClient = _httpClientFactory.CreateClient(SafeDownloader.ClientName);
        fileClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);
        return await SafeDownloader.GetBytesAsync(fileClient, downloadUri, MaxSubtitleBytes, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ProviderTestResult> TestConnectionAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var client = CreateClient();
            var response = await client.GetAsync($"{BaseUrl}/subtitles?query=Inception&languages=en", cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                var (token, loginError) = await GetAuthTokenAsync(cancellationToken).ConfigureAwait(false);
                if (!string.IsNullOrEmpty(loginError))
                {
                    // The API key works but the account does not: say so instead of a green tick
                    return new ProviderTestResult { Provider = Name, Success = false, Message = loginError };
                }

                return new ProviderTestResult
                {
                    Provider = Name,
                    Success = true,
                    Message = !string.IsNullOrEmpty(token)
                        ? "Connected, and logged in with your OpenSubtitles account."
                        : "Connected without an account (smaller daily download limit)."
                };
            }

            return new ProviderTestResult
            {
                Provider = Name,
                Success = false,
                Message = $"OpenSubtitles responded with HTTP {response.StatusCode}."
            };
        }
        catch (Exception ex)
        {
            return new ProviderTestResult
            {
                Provider = Name,
                Success = false,
                Message = $"Failed to connect: {ex.Message}"
            };
        }
    }

}
