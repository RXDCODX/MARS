using System.Diagnostics;
using System.Reflection;
using MARS.Discord.Infrastructure.Services.Media;
using Microsoft.Extensions.Logging;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Запуск ffmpeg.
///
/// Фильтр задаётся одной строкой и содержит пробелы в кавычках: наивное разбиение
/// по пробелу разорвало бы <c>-vf scale='min(1280,iw)':...</c> на три аргумента, и
/// нарезка не работала бы. Проверяется разбор аргументов и то, что отсутствие
/// ffmpeg в окружении считается отказом, а не падением.
/// </summary>
public class FfmpegRunnerTests
{
    [Fact]
    public void ArgumentsAreSplitBySpace()
    {
        var parts = Split("-i input.mp4 -c copy output.mp4");

        Assert.Equal(["-i", "input.mp4", "-c", "copy", "output.mp4"], parts);
    }

    /// <summary>
    /// Кучки в кавычках остаются целыми: фильтр с пробелом должен доехать до ffmpeg
    /// одним аргументом.
    /// </summary>
    [Fact]
    public void QuotedFilterStaysInOneArgument()
    {
        var parts = Split("-vf scale='min(1280,iw)':-2 -y out.mp4");

        Assert.Equal(["-vf", "scale=min(1280,iw):-2", "-y", "out.mp4"], parts);
    }

    [Theory]
    [InlineData("\"")]
    [InlineData("")]
    [InlineData("   ")]
    public void NothingToSplitYieldsNoArguments(string arguments)
    {
        Assert.Empty(Split(arguments));
    }

    /// <summary>
    /// Отменённый запуск не стартует процесс: нарезка после отмены не нужна.
    /// </summary>
    [Fact]
    public async Task CancelledRunIsRejected()
    {
        var runner = new FfmpegRunner();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            runner.RunAsync("-version", cts.Token)
        );
    }

    /// <summary>
    /// Отсутствие ffmpeg в окружении — это отказ, а не исключение: сервис должен
    /// пережить стенд без ffmpeg.
    /// </summary>
    [Fact]
    public async Task MissingFfmpegIsReportedAsFailure()
    {
        var result = await new FfmpegRunner().RunAsync(
            "-definitely-not-a-real-flag",
            TestContext.Current.CancellationToken
        );

        Assert.False(result);
    }

    /// <summary>
    /// Несуществующий файл не роняет сервис: длительность просто неизвестна.
    /// </summary>
    [Fact]
    public async Task MissingFileHasNoDuration()
    {
        var duration = await new FfmpegRunner().GetDurationAsync(
            Path.Combine(Path.GetTempPath(), $"нет-{Guid.NewGuid():N}.mp3"),
            TestContext.Current.CancellationToken
        );

        Assert.Equal(TimeSpan.Zero, duration);
    }

    private static IReadOnlyList<string> Split(string arguments)
    {
        var method = typeof(FfmpegRunner).GetMethod(
            "SplitArguments",
            BindingFlags.Static | BindingFlags.NonPublic
        )!;

        return [.. (IEnumerable<string>)method.Invoke(null, [arguments])!];
    }

    [Fact]
    public void StderrRedactionRemovesCredentialsQueryAndAuthorization()
    {
        var sanitized = FfmpegRunner.SanitizeStderr(
            "Input http://user:pass@example.com/live?token=secret\n"
                + "Authorization: Bearer top-secret\n"
                + "s3://key:secret@bucket/object"
        );

        Assert.Contains("http://<credentials>@example.com/live", sanitized);
        Assert.Contains("s3://<credentials>@bucket/object", sanitized);
        Assert.Contains("Authorization: <redacted>", sanitized);
        Assert.DoesNotContain("user:pass", sanitized);
        Assert.DoesNotContain("token=secret", sanitized);
        Assert.DoesNotContain("top-secret", sanitized);
        Assert.DoesNotContain("key:secret", sanitized);
    }

    [Fact]
    public async Task FailedRunLogsSanitizedStderrTail()
    {
        var logger = new RecordingLogger();
        var runner = new FfmpegRunner(logger, OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/sh");
        var arguments = OperatingSystem.IsWindows()
            ? "/c \"echo boom 1>&2 & exit /b 1\""
            : "-c \"echo boom >&2; exit 1\"";

        var result = await runner.RunAsync(arguments, TestContext.Current.CancellationToken);

        Assert.False(result);
        var entry = Assert.Single(logger.Entries, item => item.Level == LogLevel.Warning);
        Assert.Contains("boom", entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StderrCaptureKeepsOnlyBoundedTail()
    {
        var logger = new RecordingLogger();
        var runner = new FfmpegRunner(logger, OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/sh");
        var arguments = OperatingSystem.IsWindows()
            ? "/c \"for /L %i in (1,1,2000) do @echo xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx 1>&2 & echo TAIL_MARKER 1>&2 & exit /b 1\""
            : "-c \"i=0; while [ $i -lt 2000 ]; do echo xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx >&2; i=$((i+1)); done; echo TAIL_MARKER >&2; exit 1\"";

        var result = await runner.RunAsync(arguments, TestContext.Current.CancellationToken);

        Assert.False(result);
        var entry = Assert.Single(logger.Entries, item => item.Level == LogLevel.Warning);
        Assert.Contains("TAIL_MARKER", entry.Message, StringComparison.Ordinal);
        Assert.True(entry.Message.Length < 4500, $"stderr tail too long: {entry.Message.Length}");
    }

    [Fact]
    public async Task CancellationKillsRunningProcess()
    {
        var runner = new FfmpegRunner(
            new RecordingLogger(),
            OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/sh"
        );
        var arguments = OperatingSystem.IsWindows()
            ? "/c \"ping -n 30 127.0.0.1 > nul\""
            : "-c \"sleep 30\"";
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        var stopwatch = Stopwatch.StartNew();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            runner.RunAsync(arguments, cts.Token)
        );

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(10));
    }

    private sealed class RecordingLogger : ILogger<FfmpegRunner>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Entries.Add((logLevel, formatter(state, exception)));
    }
}
