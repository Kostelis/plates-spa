using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Plates.Api.Tests.Infrastructure;

/// <summary>
/// Makes parallel requests really race: while armed, every database command whose text contains the armed SQL fragment
/// waits until the armed number of commands has reached it, so every request has done its reads before any of them
/// writes. <see cref="Hold"/> instead keeps such commands waiting until the test releases them. Commands after the
/// release pass straight through. Tests in the API collection run one at a time, so an armed gate never holds another
/// test's commands.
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
    public Handle Arm(string sqlFragment, int count)
    {
        lock (_lock)
        {
            if (_armed is not null)
            {
                throw new InvalidOperationException("The gate is already armed.");
            }

            var armed = new Armed(sqlFragment, count);
            _armed = armed;
            return new Handle(this, armed);
        }
    }

    /// <summary>
    /// Holds every command containing <paramref name="sqlFragment"/> until <see cref="Handle.Release"/> or Dispose;
    /// <see cref="Handle.Arrived"/> completes when the first one reaches the gate. A command still waiting after
    /// <see cref="Timeout"/> throws, as with <see cref="Arm"/>.
    /// </summary>
    public Handle Hold(string sqlFragment) => Arm(sqlFragment, int.MaxValue);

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

            armed.FirstArrived.TrySetResult();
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

    internal sealed class Armed(string sqlFragment, int count)
    {
        public string SqlFragment { get; } = sqlFragment;

        public int Count { get; } = count;

        public int Arrived { get; set; }

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource FirstArrived { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>An armed gate: dispose it to disarm, which also releases any command still waiting.</summary>
    public sealed class Handle : IDisposable
    {
        private readonly CommandGate _gate;
        private readonly Armed _armed;

        internal Handle(CommandGate gate, Armed armed)
        {
            _gate = gate;
            _armed = armed;
        }

        /// <summary>Completes when the first matching command reaches the gate.</summary>
        public Task Arrived => _armed.FirstArrived.Task;

        /// <summary>Lets every waiting matching command, and every later one, pass.</summary>
        public void Release() => _armed.Release.TrySetResult();

        public void Dispose()
        {
            lock (_gate._lock)
            {
                _gate._armed = null;
            }

            Release();
        }
    }
}
