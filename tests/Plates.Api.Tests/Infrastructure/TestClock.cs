namespace Plates.Api.Tests.Infrastructure;

/// <summary>
/// The real time, until a test freezes it. It freezes at the current real time (whole seconds, so values
/// round-trip through PostgreSQL exactly), so JWTs issued or validated meanwhile stay valid.
/// Tests in the API collection run one at a time, so a frozen clock never leaks into another test.
/// </summary>
public sealed class TestClock : TimeProvider
{
    private DateTimeOffset? _frozenAt;

    public override DateTimeOffset GetUtcNow() => _frozenAt ?? System.GetUtcNow();

    /// <summary>Freezes the clock until the returned handle is disposed; returns the frozen time.</summary>
    public IDisposable Freeze(out DateTimeOffset frozenAt) => Freeze(TimeSpan.Zero, out frozenAt);

    /// <summary>
    /// Freezes the clock at the current real time plus <paramref name="offset"/> (whole seconds) until the returned handle
    /// is disposed; returns the frozen time. Freezes with offsets whole seconds apart give distinct instants, e.g. one
    /// SubmittedAt per workout. Keep the offset small: JWTs are still validated against the real time.
    /// </summary>
    public IDisposable Freeze(TimeSpan offset, out DateTimeOffset frozenAt)
    {
        var now = System.GetUtcNow() + offset;
        frozenAt = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond));
        _frozenAt = frozenAt;
        return new Unfreeze(this);
    }

    private sealed class Unfreeze(TestClock clock) : IDisposable
    {
        public void Dispose() => clock._frozenAt = null;
    }
}
