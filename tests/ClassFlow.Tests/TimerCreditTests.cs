using ClassFlow.Utilities;

namespace ClassFlow.Tests;

public class TimerCreditTests
{
    private static readonly DateTime T0 = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    // ── ToMinutes ──

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-5, 0)]
    [InlineData(1, 0)]
    [InlineData(29, 0)]    // under half a minute is dropped
    [InlineData(30, 1)]    // 30 s and up count as a minute
    [InlineData(89, 1)]
    [InlineData(90, 2)]
    [InlineData(600, 10)]
    [InlineData(3629, 60)]
    [InlineData(3630, 61)]
    public void ToMinutes_RoundsToTheNearestMinute(int seconds, int expected)
        => Assert.Equal(expected, TimerCredit.ToMinutes(seconds));

    // ── ElapsedSeconds ──

    [Fact]
    public void ElapsedSeconds_CountsWholeSeconds()
        => Assert.Equal(2, TimerCredit.ElapsedSeconds(T0, T0.AddSeconds(2.9)));

    [Fact]
    public void ElapsedSeconds_IsNeverNegative()
        => Assert.Equal(0, TimerCredit.ElapsedSeconds(T0, T0.AddSeconds(-30)));

    // ── TimerState ──

    [Fact]
    public void TotalSeconds_OfAPausedTimerIsItsBankedSeconds()
        => Assert.Equal(600, new TimerState(null, 600).TotalSeconds(T0.AddHours(1)));

    [Fact]
    public void TotalSeconds_OfARunningTimerAddsTheCurrentRun()
        => Assert.Equal(650, new TimerState(T0, 600).TotalSeconds(T0.AddSeconds(50.7)));

    [Fact]
    public void PausedAt_BanksTheCurrentRun()
        => Assert.Equal(new TimerState(null, 650), new TimerState(T0, 600).PausedAt(T0.AddSeconds(50)));

    [Theory]
    [InlineData(false, 0, true)]
    [InlineData(false, 1, false)]
    [InlineData(true, 0, false)]
    public void IsCleared_OnlyWithNoTimeAndNotRunning(bool running, int seconds, bool expected)
        => Assert.Equal(expected, new TimerState(running ? T0 : null, seconds).IsCleared);
}
