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
    private DateTime _jwtExpiresAt = DateTime.MinValue;

    public OpenSubtitlesProvider(IHttpClientFactory httpClientFactory, ILogger<OpenSubtitlesProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public string Name => "OpenSubtitles";

    /// <summary>
    /// Gets quota information from the last download, e.g. "4 OpenSubtitles downloads left today".
    /// </summary>
    public string? LastQuotaInfo { get; private set; }

    /// <summary>
    /// Gets the reason the last OpenSubtitles login failed, or null if it worked or no login is configured.
    /// Without a working login, downloads use the smaller anonymous quota.
    /// </summary>
    public string? LastLoginError { get; private set; }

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

    private async Task<string?> GetAuthTokenAsync(CancellationToken cancellationToken)
    {
        var config = Plugin.Instance?.Configuration;
        if (config == null || string.IsNullOrWhiteSpace(config.OpenSubtitlesUsername) || string.IsNullOrWhiteSpace(config.OpenSubtitlesPassword))
        {
            LastLoginError = null;
            return null;
        }

        if (!string.IsNullOrEmpty(_cachedJwtToken) && DateTime.UtcNow < _jwtExpiresAt)
        {
            LastLoginError = null;
            return _cachedJwtToken;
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
                _jwtExpiresAt = DateTime.UtcNow.AddHours(12);
                LastLoginError = null;
                return _cachedJwtToken;
            }

            var reason = await DescribeErrorAsync(response, cancellationToken).ConfigureAwait(false);
            _logger.LogWarning("OpenSubtitles login failed: {Reason}", reason);
            LastLoginError = $"OpenSubtitles login failed, using the anonymous download quota ({reason})";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to authenticate with OpenSubtitles.com.");
            LastLoginError = $"OpenSubtitles login failed, using the anonymous download quota ({ex.Message})";
        }

        return null;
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
    {
        if (Uri.TryCreate(link, UriKind.Absolute, out var parsed)
            && parsed.Scheme == Uri.UriSchemeHttps
            && parsed.HostNameType == UriHostNameType.Dns
            && parsed.Host.Contains('.', StringComparison.Ordinal)
            && !parsed.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            && !parsed.Host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase)
            && !parsed.Host.EndsWith(".lan", StringComparison.OrdinalIgnoreCase)
            && !parsed.Host.EndsWith(".", StringComparison.Ordinal)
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
        string fileId = FileIdOf(request);
        if (fileId.Length == 0)
        {
            throw new InvalidOperationException("OpenSubtitles: the subtitle id is not valid.");
        }

        using var client = CreateClient();

        // Check if user has token
        string? token = await GetAuthTokenAsync(cancellationToken).ConfigureAwait(false);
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
            throw new InvalidOperationException(await DescribeErrorAsync(response, cancellationToken).ConfigureAwait(false));
        }

        var responseJson = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var doc = JsonNode.Parse(responseJson);
        var downloadLink = doc?["link"]?.GetValue<string>();

        var remaining = doc?["remaining"]?.ToString();
        LastQuotaInfo = string.IsNullOrWhiteSpace(remaining)
            ? null
            : $"{remaining} OpenSubtitles downloads left today";

        if (string.IsNullOrEmpty(downloadLink))
        {
            throw new InvalidOperationException("OpenSubtitles did not return a valid download link.");
        }

        // The link is fetched by this server, so it must be an ordinary https address on the internet
        if (!IsAllowedDownloadLink(downloadLink, out var downloadUri))
        {
            throw new InvalidOperationException("OpenSubtitles returned a download link this server will not fetch.");
        }

        // Fetch actual subtitle bytes from downloadLink
        using var fileClient = _httpClientFactory.CreateClient("OpenSubtitlesFiles");
        fileClient.MaxResponseContentBufferSize = MaxSubtitleBytes;
        fileClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);
        using var fileResponse = await SendWithRetryAsync(() => fileClient.GetAsync(downloadUri, cancellationToken), cancellationToken).ConfigureAwait(false);
        fileResponse.EnsureSuccessStatusCode();
        return await fileResponse.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<ProviderTestResult> TestConnectionAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var client = CreateClient();
            var response = await client.GetAsync($"{BaseUrl}/subtitles?query=Inception&languages=en", cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                string? token = await GetAuthTokenAsync(cancellationToken).ConfigureAwait(false);
                string authStatus = !string.IsNullOrEmpty(token) ? " (Authenticated as registered user)" : " (Free / Public mode)";
                return new ProviderTestResult
                {
                    Provider = Name,
                    Success = true,
                    Message = $"Connected successfully to OpenSubtitles.com REST API!{authStatus}"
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
