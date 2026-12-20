using System.Text;
using Jellyfin.Plugin.SubtitleDownloader.Services;
using Xunit;

namespace Jellyfin.Plugin.SubtitleDownloader.Tests;

public class LanguageCodesTests
{
    [Theory]
    [InlineData("swe", "sv")]
    [InlineData("SV", "sv")]
    [InlineData("swedish", "sv")]
    [InlineData("nob", "no")]
    [InlineData("deu", "de")]
    [InlineData("ger", "de")]
    [InlineData("brazillian portuguese", "pt-br")]
    [InlineData("BR_PT", "pt-br")]
    public void FindsLanguagesByAnyCodeOrName(string input, string expected)
    {
        Assert.Equal(expected, LanguageCodes.Find(input)?.Code);
    }

    [Fact]
    public void ParsesAndDeduplicatesLists()
    {
        Assert.Equal(new[] { "sv", "en" }, LanguageCodes.ParseList(" sv, eng ,swe,en "));
    }

    [Theory]
    [InlineData("all")]
    [InlineData("sv,all")]
    [InlineData("")]
    [InlineData(null)]
    public void AllOrEmptyMeansAllLanguages(string? input)
    {
        Assert.Empty(LanguageCodes.ParseList(input));
    }

    [Fact]
    public void OpenSubtitlesListIsSortedLowerCase()
    {
        Assert.Equal("en,pt-br,sv", LanguageCodes.ToOpenSubtitles(new[] { "sv", "pt-br", "en" }));
    }

    [Fact]
    public void SubdlListUsesSubdlCodes()
    {
        Assert.Equal("SV,BR_PT,EN", LanguageCodes.ToSubdl(new[] { "sv", "pt-br", "en" }));
    }

    [Fact]
    public void JellyfinGetsThreeLetterCodes()
    {
        Assert.Equal("swe", LanguageCodes.Find("sv")?.ThreeLetter);
        Assert.Equal("ger", LanguageCodes.Find("de")?.ThreeLetter);
    }

    [Fact]
    public void LegacyCyrillicFileIsDecodedWithItsCodePage()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        byte[] bytes = Encoding.GetEncoding(1251).GetBytes("1\r\n00:00:01,000 --> 00:00:02,000\r\nПривет\r\n");

        string text = SubtitleFormatConverter.DecodeBytesToUtf8(bytes, "ru");

        Assert.Contains("Привет", text, StringComparison.Ordinal);
    }

    [Fact]
    public void SwedishLatin1FileKeepsÅÄÖ()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        byte[] bytes = Encoding.GetEncoding(1252).GetBytes("1\r\n00:00:01,000 --> 00:00:02,000\r\nÅh, vad härligt!\r\n");

        string text = SubtitleFormatConverter.DecodeBytesToUtf8(bytes, "sv");

        Assert.Contains("Åh, vad härligt!", text, StringComparison.Ordinal);
    }
}
