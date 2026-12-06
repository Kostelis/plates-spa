using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Plates.Api.Tests.Infrastructure;

/// <summary>A logger provider that keeps every message the host logs, by category, so a test can assert a log line.</summary>
public sealed class LogCapture : ILoggerProvider
{
    private readonly ConcurrentQueue<(string Category, string Message)> _entries = new();

    /// <summary>The messages logged under <paramref name="category"/>, in order.</summary>
    public string[] MessagesOf(string category) => [.. _entries.Where(e => e.Category == category).Select(e => e.Message)];

    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

    public void Dispose()
    {
    }

    private sealed class Logger(LogCapture capture, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            capture._entries.Enqueue((category, formatter(state, exception)));
    }
}
