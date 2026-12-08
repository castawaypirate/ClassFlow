using ClassFlow.Models;
using ClassFlow.Utilities;

namespace ClassFlow.Tests;

public class DateParserTests
{
    [Theory]
    [InlineData("Lesson 5/3/26", 2026, 3, 5)]
    [InlineData("Lesson 5.3.2026", 2026, 3, 5)]
    [InlineData("Lesson 5-3-26", 2026, 3, 5)]
    [InlineData("Lesson 05-03-26", 2026, 3, 5)]
    [InlineData("Lesson 25/12/2025", 2025, 12, 25)]
    [InlineData("1/1/99", 2099, 1, 1)] // two-digit years are 2000-2099
    public void ParseFromTitle_ReadsDayMonthYear(string title, int year, int month, int day)
        => Assert.Equal(new DateOnly(year, month, day), DateParser.ParseFromTitle(title));

    [Fact]
    public void ParseFromTitle_UsesTheLastDateInTheTitle()
        => Assert.Equal(new DateOnly(2026, 4, 2), DateParser.ParseFromTitle("Moved from 1/4/26 to 2/4/26"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Algebra revision")]
    [InlineData("Lesson 5/3.26")]   // the two separators must match
    [InlineData("Lesson 32/1/26")]  // no such day
    [InlineData("Lesson 30/2/26")]  // no such day in February
    [InlineData("Lesson 1/13/26")]  // no such month
    [InlineData("Lesson 5/3/202")]  // three-digit year
    public void ParseFromTitle_ReturnsNullWithoutAValidDate(string? title)
        => Assert.Null(DateParser.ParseFromTitle(title));

    [Fact]
    public void GetLessonDate_PrefersTheDateInTheTitle()
    {
        var entry = new Entry { Content = "Lesson 5/3/26", CreatedAt = new DateTime(2026, 6, 1, 12, 0, 0) };

        Assert.Equal(new DateOnly(2026, 3, 5), DateParser.GetLessonDate(entry));
    }

    [Theory]
    [InlineData("Algebra revision")]
    [InlineData("Lesson 32/1/26")]
    public void GetLessonDate_FallsBackToTheCreationDateNotToday(string title)
    {
        // Noon UTC is the same calendar date in every time zone from UTC-12 to UTC+11,
        // and a date years in the past can never be mistaken for today
        var entry = new Entry { Content = title, CreatedAt = new DateTime(2020, 3, 5, 12, 0, 0, DateTimeKind.Unspecified) };

        Assert.Equal(new DateOnly(2020, 3, 5), DateParser.GetLessonDate(entry));
    }

    [Fact]
    public void GetLessonDate_TreatsTheStoredCreationTimeAsUtcAndUsesTheLocalDate()
    {
        // SQLite hands CreatedAt back with an unspecified kind; it was saved as UTC
        var created = new DateTime(2026, 12, 31, 23, 30, 0, DateTimeKind.Unspecified);
        var entry = new Entry { Content = "No date", CreatedAt = created };

        var expected = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(created, TimeZoneInfo.Local));

        Assert.Equal(expected, DateParser.GetLessonDate(entry));
    }
}
