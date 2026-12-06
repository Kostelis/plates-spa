using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Plates.Api.Tests.Infrastructure;

/// <summary>
/// Makes parallel requests really race: while armed, every database command whose text contains the armed SQL fragment
/// waits until the armed number of commands has reached it, so every request has done its reads before any of them
/// writes. Commands after the release pass straight through. Tests in the API collection run one at a time, so an
/// armed gate never holds another test's commands.
/// </summary>
public sealed class CommandGate : DbCommandInterceptor
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly Lock _lock = new();
    private Armed? _armed;

    /// <summary>
    /// Holds commands containing <paramref name="sqlFragment"/> until <paramref name="count"/> of them have arrived; a
    /// command still waiting after <see cref="Timeout"/> throws, so a request that never arrives fails the test instead
    /// of hanging it. Dispose the handle to disarm.
    /// </summary>
    public IDisposable Arm(string sqlFragment, int count)
    {
        lock (_lock)
        {
            if (_armed is not null)
            {
                throw new InvalidOperationException("The gate is already armed.");
            }

            _armed = new Armed(sqlFragment, count);
        }

        return new Disarm(this);
    }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        await WaitAsync(command, cancellationToken);
        return result;
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        await WaitAsync(command, cancellationToken);
        return result;
    }

    private async Task WaitAsync(DbCommand command, CancellationToken cancellationToken)
    {
        Task release;
        lock (_lock)
        {
            if (_armed is not { } armed || !command.CommandText.Contains(armed.SqlFragment, StringComparison.Ordinal))
            {
                return;
            }

            if (++armed.Arrived >= armed.Count)
            {
                armed.Release.TrySetResult();
            }

            release = armed.Release.Task;
        }

        try
        {
            await release.WaitAsync(Timeout, cancellationToken);
        }
        catch (TimeoutException e)
        {
            throw new TimeoutException($"The command gate waited {Timeout.TotalSeconds} s for its commands to arrive.", e);
        }
    }

    private sealed class Armed(string sqlFragment, int count)
    {
        public string SqlFragment { get; } = sqlFragment;

        public int Count { get; } = count;

        public int Arrived { get; set; }

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class Disarm(CommandGate gate) : IDisposable
    {
        public void Dispose()
        {
            lock (gate._lock)
            {
                gate._armed = null;
            }
        }
    }
}
