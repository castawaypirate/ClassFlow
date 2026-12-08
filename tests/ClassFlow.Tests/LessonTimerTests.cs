using System.Data.Common;
using ClassFlow.Infrastructure.Data;
using ClassFlow.Models;
using ClassFlow.Utilities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ClassFlow.Tests;

/// <summary>
/// <see cref="LessonTimer"/> against a real SQLite file. Two <see cref="LessonTimer"/>s stand for two
/// pages open on the same lesson; each action uses its own context, as the Timer page does.
/// </summary>
public sealed class LessonTimerTests : IDisposable
{
    private static readonly DateTime T0 = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    private readonly string _dir = Directory.CreateTempSubdirectory("classflow-timer-").FullName;
    private readonly string _connectionString;
    private readonly Guid _id = Guid.NewGuid();

    public LessonTimerTests()
    {
        _connectionString = $"Data Source={Path.Combine(_dir, "t.db")};Pooling=False";
        using var db = new Factory(_connectionString).CreateDbContext();
        db.Database.Migrate();
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private LessonTimer NewPage(IInterceptor? interceptor = null) => new(new Factory(_connectionString, interceptor));

    private void Seed(int? minutes, int accumulatedSeconds, DateTime? startedAt = null)
    {
        using var db = new Factory(_connectionString).CreateDbContext();
        db.Entries.Add(new Entry
        {
            Id = _id,
            Content = "lesson 08-12-26",
            CreatedAt = T0,
            UpdatedAt = T0,
            Minutes = minutes,
            AccumulatedSeconds = accumulatedSeconds,
            TimerStartedAt = startedAt
        });
        db.SaveChanges();
    }

    private Entry Row()
    {
        using var db = new Factory(_connectionString).CreateDbContext();
        return db.Entries.AsNoTracking().Single(e => e.Id == _id);
    }

    private void Sql(string sql)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private void SetMinutes(int? minutes)
    {
        using var db = new Factory(_connectionString).CreateDbContext();
        db.Entries.Where(e => e.Id == _id).ExecuteUpdate(s => s.SetProperty(e => e.Minutes, minutes));
    }

    // ── Two pages on the same lesson ──

    [Fact]
    public async Task Save_FromTwoPagesOfAPausedTimer_CreditsItOnce()
    {
        Seed(minutes: 0, accumulatedSeconds: 600);

        var first = await NewPage().SaveAsync(_id, T0);
        var second = await NewPage().SaveAsync(_id, T0.AddSeconds(5));

        Assert.Equal(new TimerSaveResult(TimerSaveOutcome.Saved, 10), first);
        Assert.Equal(new TimerSaveResult(TimerSaveOutcome.NothingToSave, 0), second);
        var row = Row();
        Assert.Equal(10, row.Minutes);
        Assert.Equal(0, row.AccumulatedSeconds);
        Assert.Null(row.TimerStartedAt);
    }

    [Fact]
    public async Task Save_FromTwoPagesOfARunningTimer_CreditsItOnce()
    {
        Seed(minutes: null, accumulatedSeconds: 0, startedAt: T0);

        var first = await NewPage().SaveAsync(_id, T0.AddMinutes(10));
        var second = await NewPage().SaveAsync(_id, T0.AddMinutes(10).AddSeconds(3));

        Assert.Equal(10, first.CreditedMinutes);
        Assert.Equal(TimerSaveOutcome.NothingToSave, second.Outcome);
        Assert.Equal(10, Row().Minutes);
        Assert.Null(Row().TimerStartedAt);
    }

    [Fact]
    public async Task Save_FromTwoPagesAtTheSameTime_CreditsItOnce()
    {
        for (var run = 0; run < 20; run++)
        {
            Sql("DELETE FROM Entries");
            Seed(minutes: 0, accumulatedSeconds: 600);

            var results = await Task.WhenAll(
                Task.Run(() => NewPage().SaveAsync(_id, T0)),
                Task.Run(() => NewPage().SaveAsync(_id, T0)));

            Assert.Equal(10, Row().Minutes);
            Assert.Equal(10, results.Sum(r => r.CreditedMinutes));
            Assert.Single(results, r => r.Outcome == TimerSaveOutcome.Saved);
        }
    }

    [Fact]
    public async Task PauseAndSave_AtTheSameTime_CreditTheTimeOnce()
    {
        for (var run = 0; run < 20; run++)
        {
            Sql("DELETE FROM Entries");
            Seed(minutes: 0, accumulatedSeconds: 0, startedAt: T0);
            var now = T0.AddMinutes(10);

            await Task.WhenAll(
                Task.Run(() => NewPage().PauseAsync(_id, now)),
                Task.Run(() => NewPage().SaveAsync(_id, now)));

            var row = Row();
            Assert.Equal(10, row.Minutes);
            Assert.Equal(0, row.AccumulatedSeconds);   // a pause landing after the save finds nothing to bank
            Assert.Null(row.TimerStartedAt);
        }
    }

    [Fact]
    public async Task StalePage_StartAndPauseAfterTheOtherPageSaved_DoesNotBringBackTheSavedSeconds()
    {
        Seed(minutes: 0, accumulatedSeconds: 600);
        var stale = NewPage();   // showed 10:00 paused before the other page saved
        await NewPage().SaveAsync(_id, T0);

        var started = await stale.StartAsync(_id, T0.AddSeconds(10));
        var paused = await stale.PauseAsync(_id, T0.AddSeconds(12));
        var saved = await stale.SaveAsync(_id, T0.AddSeconds(13));

        Assert.Equal(new TimerState(T0.AddSeconds(10), 0), started);
        Assert.Equal(new TimerState(null, 2), paused);
        Assert.Equal(new TimerSaveResult(TimerSaveOutcome.Saved, 0), saved);
        Assert.Equal(10, Row().Minutes);
    }

    [Fact]
    public async Task StalePage_PauseAfterTheOtherPageSaved_LeavesTheTimerCleared()
    {
        Seed(minutes: 0, accumulatedSeconds: 0, startedAt: T0);
        var stale = NewPage();   // showed the timer running
        await NewPage().SaveAsync(_id, T0.AddMinutes(10));

        var paused = await stale.PauseAsync(_id, T0.AddMinutes(11));

        Assert.Equal(TimerState.Cleared, paused);
        Assert.Equal(10, Row().Minutes);
        Assert.Equal(0, Row().AccumulatedSeconds);
    }

    [Fact]
    public async Task Save_WhenTheTimerChangesBetweenReadAndWrite_ReadsAgainAndCreditsOnce()
    {
        Seed(minutes: 0, accumulatedSeconds: 600);
        // Just before this page's update runs, another page saves the same timer
        var otherPageSaves = new BeforeFirstUpdate(() =>
            Sql($"UPDATE Entries SET Minutes = Minutes + 10, AccumulatedSeconds = 0 WHERE Id = '{_id.ToString().ToUpperInvariant()}'"));

        var result = await NewPage(otherPageSaves).SaveAsync(_id, T0);

        Assert.True(otherPageSaves.Fired);
        Assert.Equal(new TimerSaveResult(TimerSaveOutcome.NothingToSave, 0), result);
        Assert.Equal(10, Row().Minutes);
    }

    [Fact]
    public async Task Pause_WhenTheTimerChangesBetweenReadAndWrite_BanksOnlyTheStoredTime()
    {
        Seed(minutes: 0, accumulatedSeconds: 0, startedAt: T0);
        // Just before this page's update runs, another page saves the same timer
        var otherPageSaves = new BeforeFirstUpdate(() =>
            Sql($"UPDATE Entries SET Minutes = 10, AccumulatedSeconds = 0, TimerStartedAt = NULL WHERE Id = '{_id.ToString().ToUpperInvariant()}'"));

        var paused = await NewPage(otherPageSaves).PauseAsync(_id, T0.AddMinutes(10));

        Assert.True(otherPageSaves.Fired);
        Assert.Equal(TimerState.Cleared, paused);
        Assert.Equal(0, Row().AccumulatedSeconds);
    }

    // ── Single page behaviour ──

    [Fact]
    public async Task Save_AddsToMinutesEditedElsewhereWhileTheTimerRan()
    {
        Seed(minutes: null, accumulatedSeconds: 0);
        var page = NewPage();
        await page.StartAsync(_id, T0);
        SetMinutes(50);   // typed into the entry modal meanwhile

        var result = await page.SaveAsync(_id, T0.AddMinutes(10));

        Assert.Equal(10, result.CreditedMinutes);
        Assert.Equal(60, Row().Minutes);
    }

    [Fact]
    public async Task Save_Under30Seconds_ClearsTheTimerAndLeavesNoMinutes()
    {
        Seed(minutes: null, accumulatedSeconds: 29);

        var result = await NewPage().SaveAsync(_id, T0);

        Assert.Equal(new TimerSaveResult(TimerSaveOutcome.Saved, 0), result);
        Assert.Null(Row().Minutes);
        Assert.Equal(0, Row().AccumulatedSeconds);
    }

    [Fact]
    public async Task Save_30Seconds_CreditsAMinute()
    {
        Seed(minutes: null, accumulatedSeconds: 30);

        var result = await NewPage().SaveAsync(_id, T0);

        Assert.Equal(1, result.CreditedMinutes);
        Assert.Equal(1, Row().Minutes);
    }

    [Fact]
    public async Task Save_ARunningTimerUnderASecond_StopsIt()
    {
        Seed(minutes: 5, accumulatedSeconds: 0, startedAt: T0);

        var result = await NewPage().SaveAsync(_id, T0.AddMilliseconds(400));

        Assert.Equal(new TimerSaveResult(TimerSaveOutcome.Saved, 0), result);
        Assert.Equal(5, Row().Minutes);
        Assert.Null(Row().TimerStartedAt);
    }

    [Fact]
    public async Task Save_AnEmptyTimer_WritesNothing()
    {
        Seed(minutes: 7, accumulatedSeconds: 0);

        var result = await NewPage().SaveAsync(_id, T0.AddHours(1));

        Assert.Equal(TimerSaveOutcome.NothingToSave, result.Outcome);
        Assert.Equal(T0, Row().UpdatedAt);
        Assert.Equal(7, Row().Minutes);
    }

    [Fact]
    public async Task Save_OfAMissingLesson_ReportsNotFound()
    {
        Assert.Equal(TimerSaveOutcome.NotFound, (await NewPage().SaveAsync(_id, T0)).Outcome);
        Assert.Null(await NewPage().StartAsync(_id, T0));
        Assert.Null(await NewPage().PauseAsync(_id, T0));
        Assert.False(await NewPage().ResetAsync(_id, T0));
    }

    [Fact]
    public async Task Save_WhenTheWriteFails_KeepsTheTimerSoARetryWorks()
    {
        Seed(minutes: 0, accumulatedSeconds: 600);
        Sql("CREATE TRIGGER fail_writes BEFORE UPDATE ON Entries BEGIN SELECT RAISE(ABORT, 'disk full'); END;");
        var page = NewPage();

        await Assert.ThrowsAnyAsync<Exception>(() => page.SaveAsync(_id, T0));
        Assert.Equal(600, Row().AccumulatedSeconds);
        Assert.Equal(0, Row().Minutes);

        Sql("DROP TRIGGER fail_writes");
        var retry = await page.SaveAsync(_id, T0.AddSeconds(5));

        Assert.Equal(10, retry.CreditedMinutes);
        Assert.Equal(10, Row().Minutes);
        Assert.Equal(0, Row().AccumulatedSeconds);
    }

    [Fact]
    public async Task StartPauseStart_BanksEachRun()
    {
        Seed(minutes: null, accumulatedSeconds: 100);
        var page = NewPage();

        await page.StartAsync(_id, T0);
        var paused = await page.PauseAsync(_id, T0.AddSeconds(50.5));
        var restarted = await page.StartAsync(_id, T0.AddMinutes(5));

        Assert.Equal(new TimerState(null, 150), paused);
        Assert.Equal(new TimerState(T0.AddMinutes(5), 150), restarted);
        Assert.Equal(T0.AddMinutes(5), Row().TimerStartedAt);
    }

    [Fact]
    public async Task Start_WhenAlreadyRunning_KeepsTheStoredStart()
    {
        Seed(minutes: null, accumulatedSeconds: 20, startedAt: T0);

        var started = await NewPage().StartAsync(_id, T0.AddMinutes(3));

        Assert.Equal(new TimerState(T0, 20), started);
        Assert.Equal(T0, Row().TimerStartedAt);
    }

    [Fact]
    public async Task Pause_WhenAlreadyPaused_ChangesNothing()
    {
        Seed(minutes: null, accumulatedSeconds: 42);

        var paused = await NewPage().PauseAsync(_id, T0.AddMinutes(3));

        Assert.Equal(new TimerState(null, 42), paused);
        Assert.Equal(T0, Row().UpdatedAt);
    }

    [Fact]
    public async Task Reset_ClearsTheTimerWithoutSaving()
    {
        Seed(minutes: 5, accumulatedSeconds: 300, startedAt: T0);

        Assert.True(await NewPage().ResetAsync(_id, T0.AddMinutes(1)));

        var row = Row();
        Assert.Equal(5, row.Minutes);
        Assert.Equal(0, row.AccumulatedSeconds);
        Assert.Null(row.TimerStartedAt);
    }

    private sealed class Factory(string connectionString, IInterceptor? interceptor = null) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connectionString);
            if (interceptor != null)
            {
                options.AddInterceptors(interceptor);
            }
            return new AppDbContext(options.Options);
        }
    }

    /// <summary>Runs an action once, just before the first UPDATE command is sent.</summary>
    private sealed class BeforeFirstUpdate(Action action) : DbCommandInterceptor
    {
        public bool Fired { get; private set; }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!Fired && command.CommandText.TrimStart().StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase))
            {
                Fired = true;
                action();
            }
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
