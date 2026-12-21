using System;
using System.Text;

namespace Jellyfin.Plugin.SubtitleDownloader.Services;

/// <summary>
/// Detects the character encoding of downloaded subtitles and decodes them.
/// </summary>
public static class SubtitleFormatConverter
{
    static SubtitleFormatConverter()
    {
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }
        catch
        {
            // Provider may already be registered
        }
    }

    /// <summary>
    /// Decodes raw bytes to a clean UTF-8 string by detecting encoding (UTF-8, UTF-16, Windows-1256 for Persian/Arabic, Windows-1252, etc.).
    /// </summary>
    /// <param name="bytes">Raw subtitle bytes.</param>
    /// <param name="targetLanguage">Target language code to help with codepage disambiguation.</param>
    /// <returns>Decoded string.</returns>
    public static string DecodeBytesToUtf8(byte[] bytes, string? targetLanguage = null)
    {
        if (bytes == null || bytes.Length == 0)
        {
            return string.Empty;
        }

        // 1. Check for BOMs
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        }
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        }
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        }

        // 2. Test if valid UTF-8
        try
        {
            var utf8Strict = new UTF8Encoding(false, true);
            string decoded = utf8Strict.GetString(bytes);

            // Verify if there are replacement characters
            if (!decoded.Contains('\uFFFD'))
            {
                return decoded;
            }
        }
        catch (DecoderFallbackException)
        {
            // Not valid UTF-8, fall through
        }

        // 3. Fallback to the legacy Windows code page for the subtitle language
        int? codePage = LanguageCodes.Find(targetLanguage)?.CodePage;
        if (codePage.HasValue && codePage.Value != 1252)
        {
            try
            {
                return Encoding.GetEncoding(codePage.Value).GetString(bytes);
            }
            catch
            {
                // Fall back to default
            }
        }

        // 4. Default to Windows-1252 / ISO-8859-1
        try
        {
            var win1252 = Encoding.GetEncoding(1252);
            return win1252.GetString(bytes);
        }
        catch
        {
            return Encoding.UTF8.GetString(bytes);
        }
    }
}
