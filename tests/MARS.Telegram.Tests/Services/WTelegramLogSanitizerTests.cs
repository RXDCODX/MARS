using MARS.Telegram.Infrastructure.MTProto.WTelegram;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Журнал WTelegram: числовые уровни библиотеки и вырезание секретов перед
/// записью в общий журнал сервиса.
/// </summary>
public class WTelegramLogSanitizerTests
{
    [Theory]
    [InlineData(-1, LogLevel.Trace)]
    [InlineData(0, LogLevel.Trace)]
    [InlineData(1, LogLevel.Debug)]
    [InlineData(2, LogLevel.Information)]
    [InlineData(3, LogLevel.Warning)]
    [InlineData(4, LogLevel.Error)]
    [InlineData(5, LogLevel.Critical)]
    [InlineData(6, LogLevel.Critical)]
    public void SeverityMapsToMicrosoftLogLevel(int severity, LogLevel expected)
    {
        Assert.Equal(expected, WTelegramLogSanitizer.MapSeverity(severity));
    }

    [Theory]
    [InlineData("phone +79991234567", "+79991234567")]
    [InlineData("phone 8 (999) 123-45-67", "999")]
    [InlineData("phone 79991234567", "79991234567")]
    [InlineData("tg://login?token=secret-token", "secret-token")]
    [InlineData("https://user:pass@example.com/path?token=secret&x=1", "user:pass")]
    [InlineData("https://example.com/path?token=secret&x=1", "secret")]
    [InlineData("Authorization: Bearer secret-token", "secret-token")]
    [InlineData("Bearer another-secret", "another-secret")]
    public void SecretsAreRedacted(string message, string secret)
    {
        var redacted = WTelegramLogSanitizer.Redact(message);

        Assert.DoesNotContain(secret, redacted, StringComparison.Ordinal);
    }

    [Fact]
    public void OrdinaryLogTextIsKept()
    {
        const string message = "Connected to 149.154.167.50:443, api_id=1234567";

        Assert.Equal(message, WTelegramLogSanitizer.Redact(message));
    }

    [Fact]
    public void CriticalIsMappedToSerilogFatal()
    {
        var sink = new RecordingSink();
        using var serilog = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .WriteTo.Sink(sink)
            .CreateLogger();
        using var provider = new SerilogLoggerProvider(serilog);
        var logger = provider.CreateLogger("WTelegram");

        logger.LogCritical("boom");

        Assert.Equal(LogEventLevel.Fatal, Assert.Single(sink.Levels));
    }

    private sealed class RecordingSink : ILogEventSink
    {
        public List<LogEventLevel> Levels { get; } = [];

        public void Emit(LogEvent logEvent) => Levels.Add(logEvent.Level);
    }
}
