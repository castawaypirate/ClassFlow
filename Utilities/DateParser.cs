using System.Text.RegularExpressions;
using ClassFlow.Models;

namespace ClassFlow.Utilities;

public static class DateParser
{
    // Day and month take 1 or 2 digits, the year 2 or 4; the separator is -, / or .
    // and must be the same twice (e.g. 05-03-26, 5/3/26, 5.3.2026).
    private static readonly Regex DateRegex =
        new(@"\b(\d{1,2})([-/.])(\d{1,2})\2(\d{4}|\d{2})\b", RegexOptions.Compiled);

    /// <summary>
    /// Finds the LAST date match in the string and parses it as day-month-year.
    /// Returns null if no match, or if the matched values form an invalid date.
    /// Two-digit years map to 2000–2099.
    /// </summary>
    public static DateOnly? ParseFromTitle(string? content)
    {
        if (string.IsNullOrWhiteSpace(content)) return null;

        var matches = DateRegex.Matches(content);
        if (matches.Count == 0) return null;

        var last = matches[matches.Count - 1];
        int day   = int.Parse(last.Groups[1].Value);
        int month = int.Parse(last.Groups[3].Value);
        int year  = int.Parse(last.Groups[4].Value);
        if (year < 100) year += 2000;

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
    /// The date a lesson took place: the date in its title, or else the local
    /// date it was created on, so a dateless entry stays put instead of following today.
    /// </summary>
    public static DateOnly GetLessonDate(Entry entry)
        => ParseFromTitle(entry.Content)
           ?? DateOnly.FromDateTime(DateTime.SpecifyKind(entry.CreatedAt, DateTimeKind.Utc).ToLocalTime());
}
