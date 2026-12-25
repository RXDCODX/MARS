using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Журнал в памяти: проверяет предупреждения, которые не видны по побочным
/// эффектам — например, отброшенную фразу переполненной очереди.
/// </summary>
internal sealed class RecordingLogger<T> : ILogger<T>
{
    public ConcurrentQueue<LogEntry> Entries { get; } = new();

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    ) => Entries.Enqueue(new LogEntry(logLevel, formatter(state, exception), exception));

    internal sealed record LogEntry(LogLevel Level, string Message, Exception? Exception = null);
}
