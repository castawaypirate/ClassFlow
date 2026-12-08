namespace ClassFlow.Utilities;

/// <summary>
/// One lesson as the heatmap sees it: the date it took place and its minutes.
/// </summary>
public sealed record HeatmapLesson(DateOnly Date, int? Minutes);

/// <summary>
/// One Monday→Sunday week, clipped to the calendar year it is shown in,
/// so the first and last cells of a year may hold fewer than 7 days.
/// </summary>
public sealed record HeatmapWeek(DateOnly StartDate, DateOnly EndDate, int LessonCount, int TotalMinutes);

/// <summary>
/// Holds all weeks that touch a single calendar year (53 or 54 cells).
/// </summary>
public sealed record HeatmapYear(int Year, List<HeatmapWeek> Weeks);

/// <summary>
/// One month of the intensity vs. duration plot.
/// </summary>
public sealed class HeatmapMonth
{
    public string MonthName { get; set; } = "";
    public int LessonCount { get; set; }
    public int TotalMinutes { get; set; }
    public int AverageMinutes => LessonCount > 0 ? TotalMinutes / LessonCount : 0;
}

/// <summary>
/// The figures the heatmap page shows for one calendar year. The defaults are what the page
/// shows before any year has been calculated.
/// </summary>
public sealed class HeatmapYearStats
{
    public int CurrentStreak { get; init; }
    public int LongestStreak { get; init; }
    public int TotalLessons { get; init; }
    public double TotalHours { get; init; }

    public List<HeatmapMonth> Months { get; init; } = new();
    public int MaxMonthlyLessons { get; init; } = 1;
    public int MaxAvgMinutes { get; init; } = 1;
    public string SvgPolylinePoints { get; init; } = "";

    public Dictionary<Season, int> SeasonLessons { get; init; } = new();
    public int MaxSeasonLessons { get; init; } = 1;
}

/// <summary>
/// The heatmap page's statistics: the week grid per calendar year, streaks, totals,
/// the monthly plot and seasonality. Pure: the caller supplies the lessons and today's date.
/// </summary>
public sealed class HeatmapStats
{
    private readonly List<HeatmapLesson> _lessons;
    private readonly HashSet<DateOnly> _mondaysWithLessons;

    public HeatmapStats(IEnumerable<HeatmapLesson> lessons)
    {
        _lessons = lessons.ToList();

        _mondaysWithLessons = _lessons.Select(p => MondayOf(p.Date)).ToHashSet();

        // Everything on this page is scoped to calendar years
        AvailableYears = _lessons
            .Select(p => p.Date.Year)
            .Distinct()
            .Order()
            .ToList();

        foreach (var year in AvailableYears)
        {
            var jan1 = new DateOnly(year, 1, 1);
            var dec31 = new DateOnly(year, 12, 31);
            var weeks = new List<HeatmapWeek>();

            for (var monday = MondayOf(jan1); monday <= dec31; monday = monday.AddDays(7))
            {
                // Clip the boundary weeks so a lesson only ever counts in its own year
                var start = monday < jan1 ? jan1 : monday;
                var sunday = monday.AddDays(6);
                var end = sunday > dec31 ? dec31 : sunday;

                var lessonsInWeek = _lessons
                    .Where(p => p.Date >= start && p.Date <= end)
                    .ToList();

                weeks.Add(new HeatmapWeek(
                    StartDate: start,
                    EndDate: end,
                    LessonCount: lessonsInWeek.Count,
                    TotalMinutes: lessonsInWeek.Sum(p => p.Minutes ?? 0)
                ));
            }

            Years.Add(new HeatmapYear(year, weeks));
        }
    }

    /// <summary>
    /// The calendar years that have lessons, oldest first.
    /// </summary>
    public List<int> AvailableYears { get; }

    /// <summary>
    /// The week grid of each year in <see cref="AvailableYears"/>, oldest first.
    /// </summary>
    public List<HeatmapYear> Years { get; } = new();

    /// <summary>
    /// The year the page opens on: the latest year with lessons, or this year if there are none.
    /// </summary>
    public int DefaultYear(DateOnly today) => AvailableYears.LastOrDefault(today.Year);

    // ── Week helpers ─────────────────────────────────────────────────

    /// <summary>
    /// Returns the Monday of the week the date falls in.
    /// </summary>
    public static DateOnly MondayOf(DateOnly date)
    {
        // DayOfWeek: Sunday=0 … Saturday=6 → convert to Mon=0 … Sun=6
        int daysFromMonday = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-daysFromMonday);
    }

    // ── Intensity ────────────────────────────────────────────────────

    /// <summary>
    /// Maps lesson count to a 3-level intensity: 0 (none), 1 (one), 2 (two or more).
    /// </summary>
    public static int GetIntensity(int lessonCount)
        => lessonCount >= 2 ? 2 : lessonCount;

    // ── Statistics ───────────────────────────────────────────────────

    /// <summary>
    /// Calculates streaks, totals, the monthly plot and seasonality for one calendar year.
    /// Works with no data at all: every figure is then zero.
    /// </summary>
    public HeatmapYearStats ForYear(int year, DateOnly today)
    {
        var entriesThisYear = _lessons.Where(p => p.Date.Year == year).ToList();

        // ── Totals ───────────────────────────────────────────────────
        var totalLessons = entriesThisYear.Count;
        var totalHours = Math.Round(entriesThisYear.Sum(p => p.Minutes ?? 0) / 60.0, 1);

        // ── Streaks ──────────────────────────────────────────────────
        // Streaks count whole Monday→Sunday weeks; any week without a lesson breaks one.
        var thisMonday = MondayOf(today);
        var firstWeek = MondayOf(new DateOnly(year, 1, 1));
        var lastWeek = MondayOf(new DateOnly(year, 12, 31));
        if (lastWeek > thisMonday) lastWeek = thisMonday; // ignore future weeks

        // Longest streak: only weeks that touch this year
        int longestStreak = 0;
        int run = 0;
        for (var monday = firstWeek; monday <= lastWeek; monday = monday.AddDays(7))
        {
            run = _mondaysWithLessons.Contains(monday) ? run + 1 : 0;
            if (run > longestStreak) longestStreak = run;
        }

        // Current streak: counts back from the year's last week (this week, for the
        // current year) and carries on into earlier years. This week is still in
        // progress, so having no lesson in it yet doesn't break the streak.
        int currentStreak = 0;
        if (lastWeek >= firstWeek)
        {
            var monday = lastWeek;
            if (monday == thisMonday && !_mondaysWithLessons.Contains(monday))
                monday = monday.AddDays(-7);

            while (_mondaysWithLessons.Contains(monday))
            {
                currentStreak++;
                monday = monday.AddDays(-7);
            }
        }

        // ── Intensity vs. Duration Plot ──────────────────────────────
        var months = new List<HeatmapMonth>();
        var monthNames = new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
        for (int i = 0; i < 12; i++) months.Add(new HeatmapMonth { MonthName = monthNames[i] });

        foreach (var p in entriesThisYear)
        {
            int mIndex = p.Date.Month - 1;
            months[mIndex].LessonCount++;
            months[mIndex].TotalMinutes += p.Minutes ?? 0;
        }

        var maxMonthlyLessons = Math.Max(1, months.Max(m => m.LessonCount));
        var maxAvgMinutes = Math.Max(1, months.Max(m => m.AverageMinutes));

        // Build SVG polyline points (viewBox is 0 0 1200 100)
        var points = new List<string>();
        for (int i = 0; i < 12; i++)
        {
            int x = (i * 100) + 50; // Center of each 100-unit column
            int y = 100 - (int)((months[i].AverageMinutes / (double)maxAvgMinutes) * 100);
            points.Add($"{x},{y}");
        }

        // ── Seasonality Analysis ─────────────────────────────────────
        // Uses the same calendar year as everything else on the page, so
        // Winter here means January, February and December of this year.
        var seasonLessons = new Dictionary<Season, int>
        {
            { Season.Spring, 0 },
            { Season.Summer, 0 },
            { Season.Autumn, 0 },
            { Season.Winter, 0 }
        };

        foreach (var p in entriesThisYear)
        {
            seasonLessons[SeasonHelper.GetSeasonKey(p.Date).Season]++;
        }

        return new HeatmapYearStats
        {
            CurrentStreak = currentStreak,
            LongestStreak = longestStreak,
            TotalLessons = totalLessons,
            TotalHours = totalHours,
            Months = months,
            MaxMonthlyLessons = maxMonthlyLessons,
            MaxAvgMinutes = maxAvgMinutes,
            SvgPolylinePoints = string.Join(" ", points),
            SeasonLessons = seasonLessons,
            MaxSeasonLessons = Math.Max(1, seasonLessons.Values.Max()),
        };
    }

    // ── Formatting ───────────────────────────────────────────────────

    /// <summary>
    /// Formats the week range for tooltips: "21/6 - 27/6" (no year).
    /// </summary>
    public static string FormatWeekRange(HeatmapWeek week)
        => $"{week.StartDate.Day}/{week.StartDate.Month} - {week.EndDate.Day}/{week.EndDate.Month}";
}
