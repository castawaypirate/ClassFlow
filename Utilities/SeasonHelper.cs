namespace ClassFlow.Utilities;

public enum Season { Spring, Summer, Autumn, Winter }

/// <summary>
/// Identifies a season uniquely.
/// Convention: Winter's Year is the year of its January/February component.
/// Example: Dec 2025 → Winter(Year=2026), because Jan '26 and Feb '26 are in the same winter.
/// </summary>
public sealed record SeasonKey(Season Season, int Year)
{
    /// <summary>
    /// The latest date this season contains — used as a reverse-chronological sort key.
    /// </summary>
    public DateOnly LatestDate => Season switch
    {
        Season.Summer => new DateOnly(Year, 8, 31),
        Season.Autumn => new DateOnly(Year, 11, 30),
        Season.Winter => new DateOnly(Year, 2, 28),  // Jan/Feb of Year
        Season.Spring => new DateOnly(Year, 5, 31),
        _ => throw new ArgumentOutOfRangeException()
    };

    public string DisplayName => Season.ToString();
}

public static class SeasonHelper
{
    /// <summary>
    /// Returns the SeasonKey for a given date.
    /// December maps to the NEXT year's Winter so it groups with Jan/Feb of that year.
    /// e.g., Dec 2025 → Winter(Year=2026), Jan 2026 → Winter(Year=2026)
    /// </summary>
    public static SeasonKey GetSeasonKey(DateOnly date) => date.Month switch
    {
        3 or 4 or 5   => new SeasonKey(Season.Spring, date.Year),
        6 or 7 or 8   => new SeasonKey(Season.Summer, date.Year),
        9 or 10 or 11 => new SeasonKey(Season.Autumn, date.Year),
        12            => new SeasonKey(Season.Winter, date.Year + 1),
        1 or 2        => new SeasonKey(Season.Winter, date.Year),
        _             => throw new ArgumentOutOfRangeException()
    };

    /// <summary>
    /// Returns the 3 months in this season, newest first, as (Month, Year) tuples.
    /// Note: Winter's December uses key.Year - 1.
    /// </summary>
    public static List<(int Month, int Year)> GetMonthsInSeason(SeasonKey key) => key.Season switch
    {
        Season.Summer => new() { (8, key.Year), (7, key.Year), (6, key.Year) },
        Season.Autumn => new() { (11, key.Year), (10, key.Year), (9, key.Year) },
        Season.Winter => new() { (2, key.Year), (1, key.Year), (12, key.Year - 1) },
        Season.Spring => new() { (5, key.Year), (4, key.Year), (3, key.Year) },
        _             => throw new ArgumentOutOfRangeException()
    };
}
