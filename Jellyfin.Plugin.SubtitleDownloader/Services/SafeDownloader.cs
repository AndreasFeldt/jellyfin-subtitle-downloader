using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SubtitleDownloader.Providers;

namespace Jellyfin.Plugin.SubtitleDownloader.Services;

/// <summary>
/// Downloads subtitle files for the providers. Redirects are followed by hand so every hop is checked:
/// the server only ever fetches https addresses on named internet hosts, never something on the local network.
/// </summary>
public static class SafeDownloader
{
    /// <summary>
    /// Name of the HTTP client that does not follow redirects by itself.
    /// </summary>
    public const string ClientName = "SubtitleDownloaderFiles";

    private const int MaxRedirects = 5;

    /// <summary>
    /// True for an https link to a named internet host: no IP addresses, no single-label
    /// (local network) names, no credentials, default port only.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <param name="uri">The parsed link.</param>
    /// <returns>Whether the server may fetch it.</returns>
    public static bool IsPublicHttps(string? link, out Uri uri)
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

    /// <summary>
    /// Fetches a file of at most <paramref name="maxBytes"/> bytes.
    /// </summary>
    /// <param name="client">A client that does not follow redirects by itself.</param>
    /// <param name="uri">Address to fetch; the caller has already checked it.</param>
    /// <param name="maxBytes">Largest file accepted.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The file.</returns>
    public static async Task<byte[]> GetBytesAsync(HttpClient client, Uri uri, long maxBytes, CancellationToken cancellationToken)
    {
        for (int hop = 0; ; hop++)
        {
            var target = uri;
            using var response = await OpenSubtitlesProvider.SendWithRetryAsync(
                () => client.GetAsync(target, HttpCompletionOption.ResponseHeadersRead, cancellationToken),
                cancellationToken).ConfigureAwait(false);

            int status = (int)response.StatusCode;
            if (status is 301 or 302 or 303 or 307 or 308)
            {
                var location = response.Headers.Location;
                if (location == null || hop >= MaxRedirects)
                {
                    throw new HttpRequestException("The subtitle download was redirected too many times.");
                }

                var next = location.IsAbsoluteUri ? location : new Uri(uri, location);
                if (!IsPublicHttps(next.AbsoluteUri, out uri))
                {
                    throw new HttpRequestException("The subtitle download was redirected to an address this server will not fetch.");
                }

                continue;
            }

            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > maxBytes)
            {
                throw new HttpRequestException("The subtitle file is too large.");
            }

            using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > maxBytes)
                {
                    throw new HttpRequestException("The subtitle file is too large.");
                }

                buffer.Write(chunk, 0, read);
            }

            return buffer.ToArray();
        }
    }
}
