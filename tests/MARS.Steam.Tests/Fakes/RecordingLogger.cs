using Microsoft.Extensions.Logging;

namespace MARS.Steam.Tests.Fakes;

/// <summary>
/// Логгер, складывающий записи в список: так проверяется, что секреты не
/// попадают в журнал, а шумные сообщения не пишутся каждый тик.
/// </summary>
internal sealed class RecordingLogger<T> : ILogger<T>
{
    public List<string> Messages { get; } = [];

    public List<LogLevel> Levels { get; } = [];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    )
    {
        Levels.Add(logLevel);
        Messages.Add(
            formatter(state, exception) + (exception is null ? string.Empty : exception.Message)
        );
    }
}
