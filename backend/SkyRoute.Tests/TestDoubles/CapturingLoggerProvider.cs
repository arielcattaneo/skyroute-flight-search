using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace SkyRoute.Tests.TestDoubles;

/// <summary>
/// Keeps every log entry written through it, with its message and its
/// structured values, so tests can check what is logged and what is not.
/// </summary>
public sealed class CapturingLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<CapturedLog> entries = new();

    /// <summary>Every entry written so far, in order.</summary>
    public IReadOnlyList<CapturedLog> Entries => entries.ToList();

    /// <summary>A typed logger that writes here, for code built by hand in a test.</summary>
    public ILogger<T> LoggerFor<T>() => new Logger<T>(new LoggerFactory([this]));

    public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, entries);

    public void Dispose()
    {
    }

    private sealed class CapturingLogger(string category, ConcurrentQueue<CapturedLog> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var values = state is IEnumerable<KeyValuePair<string, object?>> pairs
                ? pairs.ToDictionary(pair => pair.Key, pair => pair.Value)
                : [];

            entries.Enqueue(new CapturedLog(category, logLevel, formatter(state, exception), values));
        }
    }
}

/// <summary>One log entry: where it came from, its level, its message and its structured values.</summary>
public sealed record CapturedLog(
    string Category,
    LogLevel Level,
    string Message,
    IReadOnlyDictionary<string, object?> Values)
{
    /// <summary>The message and every value as text, to search for what must never appear.</summary>
    public string AllText => string.Join(" ", [Message, .. Values.Select(value => $"{value.Key}={value.Value}")]);
}
