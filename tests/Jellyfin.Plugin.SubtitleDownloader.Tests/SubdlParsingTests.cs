using System.Text.Json.Nodes;
using Jellyfin.Plugin.SubtitleDownloader.Providers;
using Jellyfin.Plugin.SubtitleDownloader.Services;
using Xunit;

namespace Jellyfin.Plugin.SubtitleDownloader.Tests;

public class SubdlParsingTests
{
    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    [InlineData("1", true)]
    [InlineData("0", false)]
    [InlineData("\"1\"", true)]
    [InlineData("\"true\"", true)]
    [InlineData("\"0\"", false)]
    [InlineData("null", false)]
    public void ReadsBooleansInAnyShape(string json, bool expected)
    {
        Assert.Equal(expected, SubdlProvider.IsTrue(JsonNode.Parse(json)));
    }

    [Theory]
    [InlineData("EN", "en")]
    [InlineData("SV", "sv")]
    [InlineData("BR_PT", "pt-br")]
    [InlineData("english", "en")]
    [InlineData("swedish", "sv")]
    public void NormalizesSubdlLanguageValues(string value, string expected)
    {
        Assert.Equal(expected, LanguageCodes.Normalize(value));
    }
}
