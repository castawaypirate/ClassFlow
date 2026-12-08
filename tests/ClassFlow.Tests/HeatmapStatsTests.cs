using ClassFlow.Utilities;

namespace ClassFlow.Tests;

public class HeatmapStatsTests
{
    private static HeatmapLesson Lesson(int year, int month, int day, int? minutes = 60)
        => new(new DateOnly(year, month, day), minutes);

    // ── Empty data (past bug: the page crashed with an empty database) ──

    [Fact]
    public void EmptyLessons_GiveZeroFiguresWithoutThrowing()
    {
        var heatmap = new HeatmapStats([]);
        var today = new DateOnly(2026, 12, 8);

        var stats = heatmap.ForYear(heatmap.DefaultYear(today), today);

        Assert.Empty(heatmap.Years);
        Assert.Empty(heatmap.AvailableYears);
        Assert.Equal(2026, heatmap.DefaultYear(today));
        Assert.Equal(0, stats.CurrentStreak);
        Assert.Equal(0, stats.LongestStreak);
        Assert.Equal(0, stats.TotalLessons);
        Assert.Equal(0, stats.TotalHours);
        Assert.Equal(12, stats.Months.Count);
        Assert.All(stats.Months, m => Assert.Equal(0, m.AverageMinutes));
        Assert.Equal(1, stats.MaxMonthlyLessons);
        Assert.Equal(1, stats.MaxAvgMinutes);
        Assert.Equal(1, stats.MaxSeasonLessons);
        Assert.All(stats.SeasonLessons.Values, v => Assert.Equal(0, v));
        Assert.Equal("50,100 150,100 250,100 350,100 450,100 550,100 650,100 750,100 850,100 950,100 1050,100 1150,100",
            stats.SvgPolylinePoints);
    }

    [Fact]
    public void DefaultYear_IsTheLatestYearWithLessons()
    {
        var heatmap = new HeatmapStats([Lesson(2026, 3, 1), Lesson(2024, 5, 1)]);

        Assert.Equal(new[] { 2024, 2026 }, heatmap.AvailableYears);
        Assert.Equal(2026, heatmap.DefaultYear(new DateOnly(2027, 1, 5)));
    }

    // ── Seasonality (past bug: December was dropped) ──

    [Fact]
    public void December_CountsAsWinterAndInTheDecemberMonthOfItsOwnYear()
    {
        var heatmap = new HeatmapStats([Lesson(2025, 12, 10), Lesson(2025, 1, 15), Lesson(2025, 7, 1)]);

        var stats = heatmap.ForYear(2025, new DateOnly(2026, 6, 1));

        Assert.Equal(2, stats.SeasonLessons[Season.Winter]);
        Assert.Equal(1, stats.SeasonLessons[Season.Summer]);
        Assert.Equal(0, stats.SeasonLessons[Season.Spring]);
        Assert.Equal(0, stats.SeasonLessons[Season.Autumn]);
        Assert.Equal("Dec", stats.Months[11].MonthName);
        Assert.Equal(1, stats.Months[11].LessonCount);
        Assert.Equal(3, stats.TotalLessons);
    }

    [Fact]
    public void Seasons_AreListedSpringToWinter()
    {
        var stats = new HeatmapStats([]).ForYear(2026, new DateOnly(2026, 12, 8));

        Assert.Equal(new[] { Season.Spring, Season.Summer, Season.Autumn, Season.Winter }, stats.SeasonLessons.Keys);
    }

    // ── Streaks (past bug: streaks broke on a Monday and at the new year) ──

    [Fact]
    public void CurrentStreak_ContinuesWhenThisWeekHasNoLessonYet()
    {
        // Today is a Monday with no lesson yet; the three weeks before it each have one
        var heatmap = new HeatmapStats([Lesson(2026, 11, 18), Lesson(2026, 11, 25), Lesson(2026, 12, 2)]);

        var stats = heatmap.ForYear(2026, new DateOnly(2026, 12, 7));

        Assert.Equal(3, stats.CurrentStreak);
    }

    [Fact]
    public void CurrentStreak_IncludesThisWeekOnceItHasALesson()
    {
        var heatmap = new HeatmapStats([Lesson(2026, 11, 25), Lesson(2026, 12, 2), Lesson(2026, 12, 7)]);

        var stats = heatmap.ForYear(2026, new DateOnly(2026, 12, 7));

        Assert.Equal(3, stats.CurrentStreak);
    }

    [Fact]
    public void CurrentStreak_CarriesOnAcrossTheNewYear()
    {
        // Weekly lessons from mid-December 2025 into January 2026; today is Monday 12 Jan 2026
        var heatmap = new HeatmapStats(
        [
            Lesson(2025, 12, 17), // week of Mon 15 Dec
            Lesson(2025, 12, 24), // week of Mon 22 Dec
            Lesson(2025, 12, 31), // week of Mon 29 Dec, which also holds 1-4 Jan 2026
            Lesson(2026, 1, 7),   // week of Mon 5 Jan
        ]);
        var today = new DateOnly(2026, 1, 12);

        var stats2026 = heatmap.ForYear(2026, today);
        var stats2025 = heatmap.ForYear(2025, today);

        Assert.Equal(4, stats2026.CurrentStreak);
        // Longest only counts weeks that touch 2026: the week of 29 Dec and the week of 5 Jan
        Assert.Equal(2, stats2026.LongestStreak);
        // A past year counts back from its own last week
        Assert.Equal(3, stats2025.CurrentStreak);
        Assert.Equal(3, stats2025.LongestStreak);
    }

    [Fact]
    public void CurrentStreak_BreaksOnAWeekWithoutALesson()
    {
        var heatmap = new HeatmapStats([Lesson(2026, 11, 11), Lesson(2026, 11, 25), Lesson(2026, 12, 2)]);

        var stats = heatmap.ForYear(2026, new DateOnly(2026, 12, 8));

        Assert.Equal(2, stats.CurrentStreak);
        Assert.Equal(2, stats.LongestStreak);
    }

    [Fact]
    public void Streaks_IgnoreFutureWeeks()
    {
        var heatmap = new HeatmapStats([Lesson(2026, 12, 2), Lesson(2026, 12, 16), Lesson(2026, 12, 23)]);

        var stats = heatmap.ForYear(2026, new DateOnly(2026, 12, 8));

        Assert.Equal(1, stats.CurrentStreak);
        Assert.Equal(1, stats.LongestStreak);
        Assert.Equal(3, stats.TotalLessons);
    }

    [Fact]
    public void SeveralLessonsInOneWeek_CountAsOneStreakWeek()
    {
        var heatmap = new HeatmapStats([Lesson(2026, 12, 1), Lesson(2026, 12, 3), Lesson(2026, 12, 5)]);

        var stats = heatmap.ForYear(2026, new DateOnly(2026, 12, 8));

        Assert.Equal(1, stats.CurrentStreak);
        Assert.Equal(1, stats.LongestStreak);
    }

    // ── Year grid and totals (past bug: totals and grid covered different dates) ──

    [Theory]
    [InlineData(2025)]
    [InlineData(2026)]
    public void YearTotals_MatchTheSumOfTheGridWeeks(int year)
    {
        var heatmap = new HeatmapStats(
        [
            Lesson(2024, 12, 30, 45), // same Monday→Sunday week as 1 Jan 2025
            Lesson(2025, 1, 1, 30),
            Lesson(2025, 6, 15, 90),
            Lesson(2025, 12, 31, 60), // same week as 1 Jan 2026
            Lesson(2026, 1, 1, 60),
            Lesson(2026, 1, 4, null),
            Lesson(2026, 12, 31, 120),
        ]);

        var grid = heatmap.Years.Single(y => y.Year == year);
        var stats = heatmap.ForYear(year, new DateOnly(2027, 1, 1));

        Assert.Equal(stats.TotalLessons, grid.Weeks.Sum(w => w.LessonCount));
        Assert.Equal(stats.TotalHours, Math.Round(grid.Weeks.Sum(w => w.TotalMinutes) / 60.0, 1));
    }

    [Fact]
    public void YearGrid_CoversJan1ToDec31WithClippedBoundaryWeeks()
    {
        var heatmap = new HeatmapStats([Lesson(2025, 12, 31), Lesson(2026, 1, 1)]);

        var grid2026 = heatmap.Years.Single(y => y.Year == 2026).Weeks;

        // 1 Jan 2026 is a Thursday, 31 Dec 2026 a Thursday
        Assert.Equal(new DateOnly(2026, 1, 1), grid2026[0].StartDate);
        Assert.Equal(new DateOnly(2026, 1, 4), grid2026[0].EndDate);
        Assert.Equal(new DateOnly(2026, 12, 28), grid2026[^1].StartDate);
        Assert.Equal(new DateOnly(2026, 12, 31), grid2026[^1].EndDate);
        Assert.Equal(53, grid2026.Count);
        Assert.Equal(1, grid2026[0].LessonCount); // 31 Dec 2025 stays in 2025's grid
        Assert.Equal(1, heatmap.Years.Single(y => y.Year == 2025).Weeks[^1].LessonCount);
    }

    [Fact]
    public void Totals_RoundHoursAndTreatMissingMinutesAsZero()
    {
        var heatmap = new HeatmapStats([Lesson(2026, 3, 2, 50), Lesson(2026, 3, 4, null), Lesson(2026, 4, 1, 45)]);

        var stats = heatmap.ForYear(2026, new DateOnly(2026, 12, 8));

        Assert.Equal(3, stats.TotalLessons);
        Assert.Equal(1.6, stats.TotalHours); // 95 minutes
        Assert.Equal(2, stats.Months[2].LessonCount);
        Assert.Equal(25, stats.Months[2].AverageMinutes); // the lesson without minutes still counts
        Assert.Equal(2, stats.MaxMonthlyLessons);
        Assert.Equal(45, stats.MaxAvgMinutes);
    }

    // ── Helpers ──

    [Theory]
    [InlineData(2026, 12, 7, 2026, 12, 7)]  // Monday
    [InlineData(2026, 12, 13, 2026, 12, 7)] // Sunday
    [InlineData(2026, 1, 1, 2025, 12, 29)]  // Thursday, week starts in the previous year
    public void MondayOf_ReturnsTheWeeksMonday(int y, int m, int d, int ey, int em, int ed)
        => Assert.Equal(new DateOnly(ey, em, ed), HeatmapStats.MondayOf(new DateOnly(y, m, d)));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(5, 2)]
    public void GetIntensity_CapsAtTwo(int lessons, int expected)
        => Assert.Equal(expected, HeatmapStats.GetIntensity(lessons));

    [Fact]
    public void FormatWeekRange_ShowsDayAndMonthWithoutYear()
        => Assert.Equal("29/12 - 4/1",
            HeatmapStats.FormatWeekRange(new HeatmapWeek(new DateOnly(2025, 12, 29), new DateOnly(2026, 1, 4), 0, 0)));
}
