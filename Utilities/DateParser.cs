using System.Text.RegularExpressions;

namespace ClassFlow.Utilities;

public static class DateParser
{
    private static readonly Regex DateRegex =
        new(@"\b(\d{2})-(\d{2})-(\d{2})\b", RegexOptions.Compiled);

    /// <summary>
    /// Finds the LAST DD-MM-YY match in the string and parses it.
    /// Returns null if no match, or if the matched values form an invalid date.
    /// Year mapping: 00–99 → 2000–2099.
    /// </summary>
    public static DateOnly? ParseFromTitle(string? content)
    {
        if (string.IsNullOrWhiteSpace(content)) return null;

        var matches = DateRegex.Matches(content);
        if (matches.Count == 0) return null;

        var last = matches[matches.Count - 1];
        int day   = int.Parse(last.Groups[1].Value);
        int month = int.Parse(last.Groups[2].Value);
        int year  = 2000 + int.Parse(last.Groups[3].Value);

        try
        {
            return new DateOnly(year, month, day);
        }
        catch
        {
            return null; // catches day 32, month 13, Feb 30, etc.
        }
    }

    /// <summary>
    /// Returns parsed date, or today's date as fallback.
    /// </summary>
    public static DateOnly ParseOrDefault(string? content)
        => ParseFromTitle(content) ?? DateOnly.FromDateTime(DateTime.Now);
}
