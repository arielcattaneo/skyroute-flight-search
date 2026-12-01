namespace SkyRoute.Tests.TestDoubles;

/// <summary>
/// A clock that always reads the same instant, so tests that depend on
/// "today" keep passing after the dates in them are in the past. Timers still
/// run on real time.
/// </summary>
public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => now;
}
