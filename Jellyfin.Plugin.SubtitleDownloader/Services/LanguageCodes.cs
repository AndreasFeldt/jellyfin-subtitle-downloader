using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.SubtitleDownloader.Services;

/// <summary>
/// A subtitle language and the codes each provider expects for it.
/// </summary>
public sealed class SubtitleLanguage
{
    public SubtitleLanguage(string code, string threeLetter, string name, int codePage, params string[] aliases)
    {
        Code = code;
        ThreeLetter = threeLetter;
        Name = name;
        CodePage = codePage;
        Aliases = aliases;
    }

    /// <summary>Gets the ISO 639-1 code (OpenSubtitles variant for pt-br / pt-pt / zh-cn / zh-tw). Used in the UI, the API and file names.</summary>
    public string Code { get; }

    /// <summary>Gets the ISO 639-2/B code, used by Jellyfin's own subtitle providers.</summary>
    public string ThreeLetter { get; }

    /// <summary>Gets the display name (English / native).</summary>
    public string Name { get; }

    /// <summary>Gets the Windows code page used when a downloaded file is not valid UTF-8.</summary>
    public int CodePage { get; }

    /// <summary>Gets other spellings providers return (ISO 639-2/T, English names, SubDL names).</summary>
    public IReadOnlyList<string> Aliases { get; }
}

/// <summary>
/// Single source of truth for supported subtitle languages.
/// </summary>
public static class LanguageCodes
{
    /// <summary>
    /// Gets all supported languages, in the order shown in the player.
    /// </summary>
    public static IReadOnlyList<SubtitleLanguage> All { get; } = new[]
    {
        new SubtitleLanguage("en", "eng", "English", 1252, "english"),
        new SubtitleLanguage("sv", "swe", "Swedish / Svenska", 1252, "swedish"),
        new SubtitleLanguage("no", "nor", "Norwegian / Norsk", 1252, "nob", "nno", "nb", "nn", "norwegian"),
        new SubtitleLanguage("da", "dan", "Danish / Dansk", 1252, "danish"),
        new SubtitleLanguage("fi", "fin", "Finnish / Suomi", 1252, "finnish"),
        new SubtitleLanguage("is", "ice", "Icelandic / Íslenska", 1252, "isl", "icelandic"),
        new SubtitleLanguage("de", "ger", "German / Deutsch", 1252, "deu", "german"),
        new SubtitleLanguage("nl", "dut", "Dutch / Nederlands", 1252, "nld", "dutch"),
        new SubtitleLanguage("fr", "fre", "French / Français", 1252, "fra", "french"),
        new SubtitleLanguage("es", "spa", "Spanish / Español", 1252, "spanish"),
        new SubtitleLanguage("it", "ita", "Italian / Italiano", 1252, "italian"),
        new SubtitleLanguage("pt-pt", "por", "Portuguese / Português", 1252, "pt", "portuguese"),
        new SubtitleLanguage("pt-br", "pob", "Portuguese (Brazil) / Português (Brasil)", 1252, "br_pt", "brazilian portuguese", "brazillian portuguese"),
        new SubtitleLanguage("pl", "pol", "Polish / Polski", 1250, "polish"),
        new SubtitleLanguage("cs", "cze", "Czech / Čeština", 1250, "ces", "czech"),
        new SubtitleLanguage("sk", "slo", "Slovak / Slovenčina", 1250, "slk", "slovak"),
        new SubtitleLanguage("hu", "hun", "Hungarian / Magyar", 1250, "hungarian"),
        new SubtitleLanguage("ro", "rum", "Romanian / Română", 1250, "ron", "romanian"),
        new SubtitleLanguage("hr", "hrv", "Croatian / Hrvatski", 1250, "croatian"),
        new SubtitleLanguage("sl", "slv", "Slovenian / Slovenščina", 1250, "slovenian"),
        new SubtitleLanguage("sr", "srp", "Serbian / Srpski", 1250, "serbian"),
        new SubtitleLanguage("bg", "bul", "Bulgarian / Български", 1251, "bulgarian"),
        new SubtitleLanguage("ru", "rus", "Russian / Русский", 1251, "russian"),
        new SubtitleLanguage("uk", "ukr", "Ukrainian / Українська", 1251, "ukrainian"),
        new SubtitleLanguage("et", "est", "Estonian / Eesti", 1257, "estonian"),
        new SubtitleLanguage("lv", "lav", "Latvian / Latviešu", 1257, "latvian"),
        new SubtitleLanguage("lt", "lit", "Lithuanian / Lietuvių", 1257, "lithuanian"),
        new SubtitleLanguage("el", "gre", "Greek / Ελληνικά", 1253, "ell", "greek"),
        new SubtitleLanguage("tr", "tur", "Turkish / Türkçe", 1254, "turkish"),
        new SubtitleLanguage("he", "heb", "Hebrew / עברית", 1255, "hebrew"),
        new SubtitleLanguage("ar", "ara", "Arabic / العربية", 1256, "arabic"),
        new SubtitleLanguage("fa", "per", "Persian / فارسی", 1256, "fas", "farsi", "persian", "farsi_persian"),
        new SubtitleLanguage("hi", "hin", "Hindi / हिन्दी", 1252, "hindi"),
        new SubtitleLanguage("th", "tha", "Thai / ไทย", 874, "thai"),
        new SubtitleLanguage("vi", "vie", "Vietnamese / Tiếng Việt", 1258, "vietnamese"),
        new SubtitleLanguage("id", "ind", "Indonesian / Bahasa Indonesia", 1252, "indonesian"),
        new SubtitleLanguage("ms", "may", "Malay / Bahasa Melayu", 1252, "msa", "malay"),
        new SubtitleLanguage("ja", "jpn", "Japanese / 日本語", 932, "japanese"),
        new SubtitleLanguage("ko", "kor", "Korean / 한국어", 949, "korean"),
        new SubtitleLanguage("zh-cn", "chi", "Chinese (Simplified) / 简体中文", 936, "zh", "zho", "chinese", "chinese bg code"),
        new SubtitleLanguage("zh-tw", "zht", "Chinese (Traditional) / 繁體中文", 950, "big 5 code", "chinese traditional"),
    };

    private static readonly Dictionary<string, SubtitleLanguage> Lookup = BuildLookup();

    private static Dictionary<string, SubtitleLanguage> BuildLookup()
    {
        var map = new Dictionary<string, SubtitleLanguage>(StringComparer.OrdinalIgnoreCase);
        foreach (var lang in All)
        {
            map.TryAdd(lang.Code, lang);
            map.TryAdd(lang.ThreeLetter, lang);
            foreach (var alias in lang.Aliases)
            {
                map.TryAdd(alias, lang);
            }
        }

        return map;
    }

    /// <summary>
    /// Finds a language from any known code or name. Returns null if unknown.
    /// </summary>
    public static SubtitleLanguage? Find(string? codeOrName)
    {
        if (string.IsNullOrWhiteSpace(codeOrName))
        {
            return null;
        }

        var key = codeOrName.Trim().Replace('_', '-');
        if (Lookup.TryGetValue(key, out var lang) || Lookup.TryGetValue(codeOrName.Trim(), out lang))
        {
            return lang;
        }

        return null;
    }

    /// <summary>
    /// Normalizes a code or name to the plugin's language code, or returns the input lower-cased if unknown.
    /// </summary>
    public static string Normalize(string? codeOrName)
    {
        if (string.IsNullOrWhiteSpace(codeOrName))
        {
            return "und";
        }

        return Find(codeOrName)?.Code ?? codeOrName.Trim().ToLowerInvariant();
    }

    /// <summary>
    /// Returns a language code that is safe to use in a file name: a known language's code,
    /// otherwise a plain ISO-style code (e.g. "xx" or "xx-yy"), otherwise "und".
    /// </summary>
    public static string SafeFileCode(string? codeOrName)
    {
        var known = Find(codeOrName);
        if (known != null)
        {
            return known.Code;
        }

        var candidate = (codeOrName ?? string.Empty).Trim().ToLowerInvariant();
        return System.Text.RegularExpressions.Regex.IsMatch(candidate, "^[a-z]{2,3}(-[a-z]{2,4})?$") ? candidate : "und";
    }

    /// <summary>
    /// Gets a display name for a code or name.
    /// </summary>
    public static string DisplayName(string? codeOrName)
    {
        return Find(codeOrName)?.Name ?? (codeOrName ?? string.Empty).ToUpperInvariant();
    }

    /// <summary>
    /// Gets the display name of a provider from the lower-case name kept in the download history.
    /// </summary>
    public static string ProviderDisplayName(string? provider)
        => (provider ?? string.Empty).ToLowerInvariant() switch
        {
            "opensubtitles" => "OpenSubtitles",
            "subdl" => "SubDL",
            "jellyfin" => "Jellyfin",
            var other => other
        };

    /// <summary>
    /// Parses a comma separated language list ("sv,en", "swe", "all") into normalized codes.
    /// An empty result means "all languages".
    /// </summary>
    public static IReadOnlyList<string> ParseList(string? languages)
    {
        if (string.IsNullOrWhiteSpace(languages))
        {
            return Array.Empty<string>();
        }

        var codes = new List<string>();
        foreach (var part in languages.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (part.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                return Array.Empty<string>();
            }

            var code = Normalize(part);
            if (!codes.Contains(code))
            {
                codes.Add(code);
            }
        }

        return codes;
    }

    /// <summary>
    /// Formats a language list for the OpenSubtitles API (lower-case, sorted, comma separated).
    /// </summary>
    public static string ToOpenSubtitles(IEnumerable<string> codes)
    {
        return string.Join(',', codes.Select(c => c.ToLowerInvariant()).OrderBy(c => c, StringComparer.Ordinal));
    }

    /// <summary>
    /// Formats a language list for the SubDL API (upper-case codes, Brazilian Portuguese as BR_PT).
    /// </summary>
    public static string ToSubdl(IEnumerable<string> codes)
    {
        return string.Join(',', codes.Select(c => c.ToLowerInvariant() switch
        {
            "pt-br" => "BR_PT",
            "pt-pt" => "PT",
            "zh-cn" or "zh-tw" => "ZH",
            var other => other.ToUpperInvariant()
        }).Distinct());
    }
}
