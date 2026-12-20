using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SubtitleDownloader.Models;
using Jellyfin.Plugin.SubtitleDownloader.Providers;
using Jellyfin.Plugin.SubtitleDownloader.Services;
using Xunit;

namespace Jellyfin.Plugin.SubtitleDownloader.Tests;

public class RetryAndReferenceTests
{
    private static readonly TimeSpan[] NoDelay = { TimeSpan.Zero, TimeSpan.Zero };

    [Fact]
    public async Task RetriesServiceUnavailableThenSucceeds()
    {
        var calls = 0;
        using var response = await OpenSubtitlesProvider.SendWithRetryAsync(
            () => Task.FromResult(new HttpResponseMessage(++calls < 3 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK)),
            CancellationToken.None,
            NoDelay);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task GivesUpAfterRetries()
    {
        var calls = 0;
        using var response = await OpenSubtitlesProvider.SendWithRetryAsync(
            () => { calls++; return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)); },
            CancellationToken.None,
            NoDelay);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(3, calls);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotAcceptable)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task DoesNotRetryClientErrors(HttpStatusCode status)
    {
        var calls = 0;
        using var response = await OpenSubtitlesProvider.SendWithRetryAsync(
            () => { calls++; return Task.FromResult(new HttpResponseMessage(status)); },
            CancellationToken.None,
            NoDelay);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void HashMatchReleaseUpgradesOtherResults()
    {
        var results = new List<SubtitleSearchResult>
        {
            new() { ReleaseName = "Polar.2019.720p.NF.WEBRip.DDP5.1.x264-NTG", IsHashMatch = true },
            new() { ReleaseName = "Polar.2019.720p.NF.WEBRip.DDP5.1.x264-NTG", IsSourceMatch = true },
            new() { ReleaseName = "Polar.2019.1080p.NF.WEB-DL.DDP5.1.H264-EVO", IsSourceMatch = true },
            new() { ReleaseName = "Polar.2019.1080p.BluRay.x264-SPARKS" },
        };

        SubtitleAggregatorService.ApplyHashReference(results);

        Assert.True(results[1].IsReleaseMatch);
        Assert.False(results[1].IsSourceMatch);
        Assert.False(results[2].IsReleaseMatch);
        Assert.True(results[2].IsSourceMatch);
        Assert.False(results[3].IsReleaseMatch);
        Assert.False(results[3].IsSourceMatch);
    }
}
