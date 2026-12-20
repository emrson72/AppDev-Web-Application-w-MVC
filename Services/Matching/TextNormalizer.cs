using System.Globalization;
using System.Text;

namespace SignSakay.Services.Matching;

/// <summary>
/// Signboard normalizer (FSD SI-004), ported from SignSakay's Python normalizer.
/// Turns whatever was typed into lowercase words over the alphabet a-z, 0-9, space, '-' and '/':
///   "MCU-Pasay Rotonda" -> "mcu - pasay rotonda"     "STA.MESA" -> "sta mesa"
///   "P.U.P."            -> "pup"                      "España"   -> "espana"
///   "Stop & Shop"       -> "stop and shop"
/// Aliases are normalized the same way when they are saved, so both sides always agree.
/// </summary>
public static class TextNormalizer
{
    public static string Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";

        // 1. fold accents (ñ -> n), 2. lower case
        var text = FoldAccents(raw).ToLowerInvariant();

        // 3. every kind of dash -> '-', backslash -> '/', '&' -> the word "and"
        var sb = new StringBuilder(text.Length + 8);
        foreach (var c in text)
        {
            if (c is '\u2010' or '\u2011' or '\u2012' or '\u2013' or '\u2014' or '\u2015' or '\u2212') sb.Append('-');
            else if (c == '\\') sb.Append('/');
            else if (c == '&') sb.Append(" and ");
            else sb.Append(c);
        }
        text = HandlePeriods(sb.ToString());

        // 4. keep only a-z 0-9 - / and spaces; 5. space the delimiters; 6. collapse spaces
        sb.Clear();
        foreach (var c in text)
        {
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9') sb.Append(c);
            else if (c is '-' or '/') sb.Append(' ').Append(c).Append(' ');
            else if (char.IsWhiteSpace(c)) sb.Append(' ');
        }
        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>True when the normalized text still has a letter or a digit.</summary>
    public static bool IsReadable(string normalized) => normalized.Any(char.IsLetterOrDigit);

    private static string FoldAccents(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Drop the dots of an initialism (p.u.p. -> pup); any other dot becomes a space.</summary>
    private static string HandlePeriods(string text)
    {
        var sb = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c != '.') { sb.Append(c); continue; }
            bool prevSingleLetter = i >= 1 && char.IsLetter(text[i - 1]) && (i == 1 || !char.IsLetterOrDigit(text[i - 2]));
            bool nextLetterOrEnd = i + 1 >= text.Length || char.IsLetter(text[i + 1]) || !char.IsLetterOrDigit(text[i + 1]);
            if (prevSingleLetter && nextLetterOrEnd) continue;
            sb.Append(' ');
        }
        return sb.ToString();
    }
}
