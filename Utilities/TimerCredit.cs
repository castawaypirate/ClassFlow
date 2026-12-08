namespace ClassFlow.Utilities;

/// <summary>
/// A lesson's timer as stored on its row: when the current run started (null while paused)
/// and the whole seconds banked by earlier runs.
/// </summary>
public sealed record TimerState(DateTime? StartedAt, int AccumulatedSeconds)
{
    public static readonly TimerState Cleared = new(null, 0);

    public bool IsRunning => StartedAt.HasValue;

    /// <summary>True when the timer holds no time and isn't running.</summary>
    public bool IsCleared => !IsRunning && AccumulatedSeconds <= 0;

    /// <summary>The seconds on the timer at <paramref name="nowUtc"/>, the current run included.</summary>
    public int TotalSeconds(DateTime nowUtc)
        => AccumulatedSeconds + (StartedAt is { } startedAt ? TimerCredit.ElapsedSeconds(startedAt, nowUtc) : 0);

    /// <summary>The timer paused at <paramref name="nowUtc"/>: the current run's whole seconds are banked.</summary>
    public TimerState PausedAt(DateTime nowUtc) => new(null, TotalSeconds(nowUtc));
}

/// <summary>
/// How timer seconds become lesson minutes.
/// </summary>
public static class TimerCredit
{
    /// <summary>Whole seconds from <paramref name="startedAt"/> to <paramref name="nowUtc"/>, never negative.</summary>
    public static int ElapsedSeconds(DateTime startedAt, DateTime nowUtc)
        => Math.Max(0, (int)(nowUtc - startedAt).TotalSeconds);

    /// <summary>Rounds to the nearest minute: 30 s and up count as a minute.</summary>
    public static int ToMinutes(int seconds)
        => seconds <= 0 ? 0 : (int)Math.Round(seconds / 60.0, MidpointRounding.AwayFromZero);
}
