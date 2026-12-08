using ClassFlow.Infrastructure.Data;
using ClassFlow.Utilities;
using Microsoft.EntityFrameworkCore;

namespace ClassFlow;

public enum TimerSaveOutcome
{
    /// <summary>The timer's time was added to the lesson and the timer cleared.</summary>
    Saved,
    /// <summary>The stored timer held no time, so nothing was written.</summary>
    NothingToSave,
    /// <summary>The lesson no longer exists.</summary>
    NotFound
}

/// <param name="Outcome">What the save did.</param>
/// <param name="CreditedMinutes">The minutes added to the lesson (0 when under 30 s were saved).</param>
public sealed record TimerSaveResult(TimerSaveOutcome Outcome, int CreditedMinutes);

/// <summary>
/// Starts, pauses, resets and saves a lesson's timer. The lesson's row is the one timer: every action
/// works from the row as it is when the action runs, never from what a page showed earlier, so two
/// pages open on the same lesson can't credit its time twice or bring back time already saved.
/// </summary>
/// <remarks>
/// Each change is written with an update that only applies while the row's timer still holds the values
/// just read. If another page changed the timer in between, the row is read again and the action
/// redone, so the read and the write act as one step without holding a lock.
/// Callers pass the current UTC time, so tests can control it.
/// </remarks>
public class LessonTimer(IDbContextFactory<AppDbContext> dbFactory)
{
    // Each retry means another page changed the same timer in the moment between our read and write
    private const int MaxAttempts = 5;

    /// <summary>The lesson's stored timer, or null if the lesson no longer exists.</summary>
    public async Task<TimerState?> GetAsync(Guid entryId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await ReadAsync(db, entryId);
    }

    /// <summary>
    /// Starts the timer, or leaves it be if it's already running (on another page, say).
    /// Returns the stored timer, or null if the lesson no longer exists.
    /// </summary>
    public async Task<TimerState?> StartAsync(Guid entryId, DateTime nowUtc)
        => (await ChangeAsync(entryId, nowUtc, read => read.IsRunning ? read : read with { StartedAt = nowUtc }, credit: false))?.Stored;

    /// <summary>
    /// Pauses the timer, banking the seconds since the stored start, or leaves it be if it's already
    /// paused. Returns the stored timer, or null if the lesson no longer exists.
    /// </summary>
    public async Task<TimerState?> PauseAsync(Guid entryId, DateTime nowUtc)
        => (await ChangeAsync(entryId, nowUtc, read => read.IsRunning ? read.PausedAt(nowUtc) : read, credit: false))?.Stored;

    /// <summary>Clears the timer without saving its time. Returns false if the lesson no longer exists.</summary>
    public async Task<bool> ResetAsync(Guid entryId, DateTime nowUtc)
        => await ChangeAsync(entryId, nowUtc, _ => TimerState.Cleared, credit: false) != null;

    /// <summary>
    /// Adds the stored timer's time, rounded to the nearest minute, to the lesson's minutes as they are
    /// at the moment of writing (so a change made in the entry modal meanwhile is kept), and clears the timer.
    /// </summary>
    public async Task<TimerSaveResult> SaveAsync(Guid entryId, DateTime nowUtc)
    {
        var change = await ChangeAsync(entryId, nowUtc, _ => TimerState.Cleared, credit: true);
        if (change == null)
        {
            return new TimerSaveResult(TimerSaveOutcome.NotFound, 0);
        }
        return change.Read.IsCleared
            ? new TimerSaveResult(TimerSaveOutcome.NothingToSave, 0)
            : new TimerSaveResult(TimerSaveOutcome.Saved, change.CreditedMinutes);
    }

    private sealed record Change(TimerState Read, TimerState Stored, int CreditedMinutes);

    /// <summary>
    /// Reads the row's timer, works out the timer to store with <paramref name="next"/> and writes it
    /// (with the credited minutes, if <paramref name="credit"/>) only if the row's timer is still as read.
    /// Returns null if the lesson no longer exists.
    /// </summary>
    private async Task<Change?> ChangeAsync(Guid entryId, DateTime nowUtc, Func<TimerState, TimerState> next, bool credit)
    {
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            await using var db = await dbFactory.CreateDbContextAsync();
            var read = await ReadAsync(db, entryId);
            if (read == null)
            {
                return null;
            }

            var stored = next(read);
            var creditedMinutes = credit ? TimerCredit.ToMinutes(read.TotalSeconds(nowUtc)) : 0;
            if (stored == read && creditedMinutes == 0)
            {
                return new Change(read, stored, 0);
            }

            var rows = await db.Entries
                .Where(e => e.Id == entryId
                            && e.TimerStartedAt == read.StartedAt
                            && e.AccumulatedSeconds == read.AccumulatedSeconds)
                .ExecuteUpdateAsync(s =>
                {
                    s.SetProperty(e => e.TimerStartedAt, stored.StartedAt);
                    s.SetProperty(e => e.AccumulatedSeconds, stored.AccumulatedSeconds);
                    s.SetProperty(e => e.UpdatedAt, nowUtc);
                    if (creditedMinutes > 0)
                    {
                        // Added in SQL, to the minutes as they are now
                        s.SetProperty(e => e.Minutes, e => (e.Minutes ?? 0) + creditedMinutes);
                    }
                });
            if (rows == 1)
            {
                return new Change(read, stored, creditedMinutes);
            }
            // 0 rows: the timer changed since we read it, or the lesson was deleted. Read again.
        }

        throw new DbUpdateConcurrencyException(
            $"The timer of entry {entryId} kept changing while being updated; gave up after {MaxAttempts} attempts.");
    }

    private static Task<TimerState?> ReadAsync(AppDbContext db, Guid entryId)
        => db.Entries
            .AsNoTracking()
            .Where(e => e.Id == entryId)
            .Select(e => new TimerState(e.TimerStartedAt, e.AccumulatedSeconds))
            .SingleOrDefaultAsync();
}
