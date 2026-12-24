using MARS.YouTube.Application;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using MARS.YouTube.Infrastructure.YtDlp.Cookies;
using MARS.YouTube.Infrastructure.YtDlp.Processes;
using MARS.YouTube.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Tests;

public class YtDlpCookieProbeTests : IDisposable
{
    private const string YouTubeJar =
        ".youtube.com\tTRUE\t/\tTRUE\t1893456000\t__Secure-3PSID\tsecret-cookie-value";

    private const string YouTubeJson =
        """{ "id": "dQw4w9WgXcQ", "title": "Reference", "formats": [] }""";

    private const string YandexJson =
        """{ "id": "143540328", "title": "VIBE COP", "artist": "HEALTH", "formats": [ { "format_id": "mp3-320k", "ext": "mp3", "vcodec": "none", "acodec": "mp3" } ] }""";

    private const string YandexPreviewJson =
        """{ "id": "143540328", "title": "VIBE COP", "artist": "HEALTH", "formats": [ { "format_id": "mp3-preview", "ext": "mp3", "vcodec": "none", "acodec": "mp3" } ] }""";

    private readonly TemporaryDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task ProbeWritesCandidateInsidePrivateTempAndRemovesIt()
    {
        var options = CreateOptions();
        string? candidatePath = null;
        string? candidateContent = null;
        UnixFileMode? candidateMode = null;
        var executor = new FakeYtDlpProcessExecutor
        {
            OnExecute = arguments =>
            {
                candidatePath = arguments[arguments.ToList().IndexOf("--cookies") + 1];
                candidateContent = File.ReadAllText(candidatePath);
                if (!OperatingSystem.IsWindows())
                {
                    candidateMode = File.GetUnixFileMode(candidatePath);
                }
            },
            Result = new YtDlpProcessResult(0, YouTubeJson, string.Empty, false),
        };
        var probe = CreateProbe(executor, options);

        var result = await probe.ProbeAsync(
            CookieProvider.YouTube,
            YouTubeJar,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Verified, result.Outcome);
        Assert.NotNull(candidatePath);
        Assert.StartsWith(
            options.PrivateCookiesDirectory,
            candidatePath!,
            StringComparison.Ordinal
        );
        Assert.Equal(YouTubeJar, candidateContent);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, candidateMode);
        }
        Assert.False(Directory.Exists(Path.GetDirectoryName(candidatePath!)!));
        Assert.Contains("--skip-download", executor.LastArguments);
        Assert.Contains("--dump-single-json", executor.LastArguments);
        Assert.Contains("--no-playlist", executor.LastArguments);
        Assert.DoesNotContain("--no-warnings", executor.LastArguments);
        Assert.Contains("--proxy", executor.LastArguments);
        Assert.Contains("http://proxy.test:7890", executor.LastArguments);
        Assert.DoesNotContain("--extractor-args", executor.LastArguments);
    }

    [Fact]
    public async Task YouTubeCandidateWithoutAuthCookieIsRejectedBeforeYtDlp()
    {
        var options = CreateOptions();
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(0, YouTubeJson, string.Empty, false),
        };
        var probe = CreateProbe(executor, options);

        var result = await probe.ProbeAsync(
            CookieProvider.YouTube,
            ".youtube.com\tTRUE\t/\tTRUE\t1893456000\tSID\tanonymous-value",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Rejected, result.Outcome);
        Assert.Equal(CookieProbeStage.Precheck, result.Stage);
        Assert.Null(result.FailedTarget);
        Assert.Equal(0, executor.Calls);
        Assert.Contains("__Secure-3PSID", result.Message, StringComparison.Ordinal);
        Assert.Contains("Войдите", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("userscript", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("anonymous-value", result.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("__Secure-3PSID")]
    [InlineData("LOGIN_INFO")]
    public async Task YouTubeAuthCookieNamesAreAccepted(string cookieName)
    {
        var options = CreateOptions();
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(0, YouTubeJson, string.Empty, false),
        };
        var probe = CreateProbe(executor, options);

        var result = await probe.ProbeAsync(
            CookieProvider.YouTube,
            $".youtube.com\tTRUE\t/\tTRUE\t1893456000\t{cookieName}\tvalue",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Verified, result.Outcome);
        Assert.Equal(1, executor.Calls);
    }

    [Fact]
    public async Task YouTubeBotCheckIsRejectedWithoutLeakingPath()
    {
        var options = CreateOptions();
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                1,
                string.Empty,
                "ERROR: Sign in to confirm you're not a bot. Use --cookies /run/cookies/private/probe-secret/candidate-cookies.txt",
                false
            ),
        };
        var probe = CreateProbe(executor, options);

        var result = await probe.ProbeAsync(
            CookieProvider.YouTube,
            YouTubeJar,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Rejected, result.Outcome);
        Assert.Equal(CookieProbeStage.Reference, result.Stage);
        Assert.Equal(options.CookieProbeYouTubeUrl, result.FailedTarget);
        Assert.DoesNotContain("probe-secret", result.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-cookie-value", result.Message, StringComparison.Ordinal);
        Assert.Contains("отклонена", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task InfrastructureFailureIsUnavailableAndSanitized()
    {
        var options = CreateOptions();
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                1,
                string.Empty,
                "ERROR: Unable to download webpage via http://user:secret@proxy:7890 using "
                    + Path.Combine(
                        options.PrivateCookiesDirectory,
                        "probe-secret",
                        "candidate-cookies.txt"
                    ),
                false
            ),
        };
        var probe = CreateProbe(executor, options);

        var result = await probe.ProbeAsync(
            CookieProvider.YouTube,
            YouTubeJar,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Unavailable, result.Outcome);
        Assert.DoesNotContain("probe-secret", result.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("user:secret", result.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-cookie-value", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProbeErrorTruncationKeepsStartAndEnd()
    {
        var options = CreateOptions();
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                1,
                string.Empty,
                "ERROR: start-marker " + new string('x', 300) + " end-marker",
                false
            ),
        };
        var probe = CreateProbe(executor, options);

        var result = await probe.ProbeAsync(
            CookieProvider.YouTube,
            YouTubeJar,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Unavailable, result.Outcome);
        Assert.Contains("start-marker", result.Message, StringComparison.Ordinal);
        Assert.Contains("end-marker", result.Message, StringComparison.Ordinal);
        Assert.Contains("…", result.Message, StringComparison.Ordinal);
        Assert.Equal("Проверка cookies не выполнена: ".Length + 300, result.Message.Length);
    }

    [Fact]
    public async Task TimeoutAndBinaryUnavailableAreUnavailable()
    {
        var options = CreateOptions();
        var timeoutProbe = CreateProbe(
            new FakeYtDlpProcessExecutor
            {
                Result = new YtDlpProcessResult(-1, string.Empty, string.Empty, true),
            },
            options
        );
        var timeout = await timeoutProbe.ProbeAsync(
            CookieProvider.YouTube,
            YouTubeJar,
            TestContext.Current.CancellationToken
        );
        Assert.Equal(CookieProbeOutcome.Unavailable, timeout.Outcome);
        Assert.Contains("отведённое время", timeout.Message, StringComparison.Ordinal);

        var probe = new YtDlpCookieProbe(
            new ThrowingBinaryManager(),
            new FakeYtDlpProcessExecutor(),
            Options.Create(options),
            NullLogger<YtDlpCookieProbe>.Instance
        );
        var unavailable = await probe.ProbeAsync(
            CookieProvider.YouTube,
            YouTubeJar,
            TestContext.Current.CancellationToken
        );
        Assert.Equal(CookieProbeOutcome.Unavailable, unavailable.Outcome);
        Assert.Contains("yt-dlp", unavailable.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task YandexSmartPreviewIsRejected()
    {
        var options = CreateOptions();
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                0,
                YandexJson,
                "WARNING: [yandexmusic:track] server served a 'smart_preview' stream — the Yandex session may be stale.",
                false
            ),
        };
        var probe = CreateProbe(executor, options);

        var result = await probe.ProbeAsync(
            CookieProvider.YandexMusic,
            "cookies",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Rejected, result.Outcome);
        Assert.Contains("preview", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task YandexFullTrackIsVerified()
    {
        var options = CreateOptions();
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(0, YandexJson, string.Empty, false),
        };
        var probe = CreateProbe(executor, options);

        var result = await probe.ProbeAsync(
            CookieProvider.YandexMusic,
            "cookies",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Verified, result.Outcome);
        Assert.Contains(
            "https://music.yandex.ru/album/39688866/track/143540328",
            executor.LastArguments
        );
    }

    [Fact]
    public async Task CanaryPassMarksCheckedAndKeepsVerified()
    {
        var options = CreateOptions();
        var store = new InMemoryCookieProbeTargetStore();
        const string target = "https://www.youtube.com/watch?v=i9lYwVm1NDg";
        var failedAt = new DateTimeOffset(2026, 2, 1, 10, 0, 0, TimeSpan.Zero);
        store.Add(
            new CookieProbeTarget(CookieProvider.YouTube, target, 2, failedAt, failedAt, null)
        );
        var time = new ManualTimeProvider(new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero));
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(0, YouTubeJson, string.Empty, false),
        };
        var probe = CreateProbe(executor, options, store, time);

        var result = await probe.ProbeAsync(
            CookieProvider.YouTube,
            YouTubeJar,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Verified, result.Outcome);
        Assert.Equal(2, executor.Calls);
        Assert.Contains(target, executor.LastArguments);
        var marked = Assert.Single(store.MarkedChecked);
        Assert.Equal(CookieProvider.YouTube, marked.Provider);
        Assert.Equal(target, marked.Target);
        Assert.Equal(time.GetUtcNow(), marked.CheckedAtUtc);
        var checkResult = Assert.Single(store.CheckResults);
        Assert.Equal(CookieProbeOutcome.Verified, checkResult.Outcome);
        Assert.Null(checkResult.Message);
        Assert.Null(result.Stage);
        Assert.Null(result.FailedTarget);
        Assert.Empty(store.Removed);
    }

    [Fact]
    public async Task CanaryCookieFailureRejectsAndMarksChecked()
    {
        var options = CreateOptions();
        var store = new InMemoryCookieProbeTargetStore();
        const string target = "https://www.youtube.com/watch?v=i9lYwVm1NDg";
        var failedAt = new DateTimeOffset(2026, 2, 1, 10, 0, 0, TimeSpan.Zero);
        store.Add(
            new CookieProbeTarget(CookieProvider.YouTube, target, 1, failedAt, failedAt, null)
        );
        var executor = new FakeYtDlpProcessExecutor
        {
            ResultByCall = (call, _) =>
                call == 1
                    ? new YtDlpProcessResult(0, YouTubeJson, string.Empty, false)
                    : new YtDlpProcessResult(
                        1,
                        string.Empty,
                        "ERROR: Sign in to confirm you're not a bot",
                        false
                    ),
        };
        var probe = CreateProbe(executor, options, store, new ManualTimeProvider(failedAt));

        var result = await probe.ProbeAsync(
            CookieProvider.YouTube,
            YouTubeJar,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Rejected, result.Outcome);
        Assert.Equal(CookieProbeStage.Canary, result.Stage);
        Assert.Equal(target, result.FailedTarget);
        Assert.Equal(2, executor.Calls);
        var marked = Assert.Single(store.MarkedChecked);
        Assert.Equal(target, marked.Target);
        var checkResult = Assert.Single(store.CheckResults);
        Assert.Equal(CookieProbeOutcome.Rejected, checkResult.Outcome);
        Assert.Equal(result.Message, checkResult.Message);
        Assert.Empty(store.Removed);
    }

    [Fact]
    public async Task CanaryUnavailableVideoIsRemovedAndProbeContinues()
    {
        var options = CreateOptions();
        var store = new InMemoryCookieProbeTargetStore();
        var failedAt = new DateTimeOffset(2026, 2, 1, 10, 0, 0, TimeSpan.Zero);
        const string removedTarget = "https://www.youtube.com/watch?v=gone1234567";
        const string workingTarget = "https://www.youtube.com/watch?v=i9lYwVm1NDg";
        store.Add(
            new CookieProbeTarget(
                CookieProvider.YouTube,
                removedTarget,
                1,
                failedAt,
                failedAt,
                null
            )
        );
        store.Add(
            new CookieProbeTarget(
                CookieProvider.YouTube,
                workingTarget,
                1,
                failedAt.AddMinutes(1),
                failedAt.AddMinutes(1),
                null
            )
        );
        var executor = new FakeYtDlpProcessExecutor
        {
            ResultByCall = (call, _) =>
                call == 2
                    ? new YtDlpProcessResult(
                        1,
                        string.Empty,
                        "ERROR: [youtube] gone1234567: Video unavailable",
                        false
                    )
                    : new YtDlpProcessResult(0, YouTubeJson, string.Empty, false),
        };
        var probe = CreateProbe(executor, options, store, new ManualTimeProvider(failedAt));

        var result = await probe.ProbeAsync(
            CookieProvider.YouTube,
            YouTubeJar,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Verified, result.Outcome);
        Assert.Equal(3, executor.Calls);
        var removed = Assert.Single(store.Removed);
        Assert.Equal(removedTarget, removed.Target);
        var marked = Assert.Single(store.MarkedChecked);
        Assert.Equal(workingTarget, marked.Target);
    }

    [Fact]
    public async Task CanaryInfrastructureFailureIsUnavailable()
    {
        var options = CreateOptions();
        var store = new InMemoryCookieProbeTargetStore();
        var failedAt = new DateTimeOffset(2026, 2, 1, 10, 0, 0, TimeSpan.Zero);
        const string target = "https://www.youtube.com/watch?v=i9lYwVm1NDg";
        store.Add(
            new CookieProbeTarget(CookieProvider.YouTube, target, 1, failedAt, failedAt, null)
        );
        var executor = new FakeYtDlpProcessExecutor
        {
            ResultByCall = (call, _) =>
                call == 1
                    ? new YtDlpProcessResult(0, YouTubeJson, string.Empty, false)
                    : new YtDlpProcessResult(
                        1,
                        string.Empty,
                        "ERROR: Unable to download webpage",
                        false
                    ),
        };
        var probe = CreateProbe(executor, options, store, new ManualTimeProvider(failedAt));

        var result = await probe.ProbeAsync(
            CookieProvider.YouTube,
            YouTubeJar,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Unavailable, result.Outcome);
        Assert.Equal(CookieProbeStage.Canary, result.Stage);
        Assert.Equal(target, result.FailedTarget);
        var marked = Assert.Single(store.MarkedChecked);
        Assert.Equal(target, marked.Target);
        var checkResult = Assert.Single(store.CheckResults);
        Assert.Equal(CookieProbeOutcome.Unavailable, checkResult.Outcome);
        Assert.False(string.IsNullOrWhiteSpace(checkResult.Message));
        Assert.Empty(store.Removed);
    }

    [Fact]
    public async Task CanaryTimeoutIsUnavailable()
    {
        var options = CreateOptions();
        var store = new InMemoryCookieProbeTargetStore();
        var failedAt = new DateTimeOffset(2026, 2, 1, 10, 0, 0, TimeSpan.Zero);
        const string target = "https://www.youtube.com/watch?v=i9lYwVm1NDg";
        store.Add(
            new CookieProbeTarget(CookieProvider.YouTube, target, 1, failedAt, failedAt, null)
        );
        var executor = new FakeYtDlpProcessExecutor
        {
            ResultByCall = (call, _) =>
                call == 1
                    ? new YtDlpProcessResult(0, YouTubeJson, string.Empty, false)
                    : new YtDlpProcessResult(-1, string.Empty, string.Empty, true),
        };
        var probe = CreateProbe(executor, options, store, new ManualTimeProvider(failedAt));

        var result = await probe.ProbeAsync(
            CookieProvider.YouTube,
            YouTubeJar,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Unavailable, result.Outcome);
        Assert.Equal(CookieProbeStage.Canary, result.Stage);
        Assert.Equal(target, result.FailedTarget);
        Assert.Single(store.CheckResults, item => item.Outcome == CookieProbeOutcome.Unavailable);
        Assert.Empty(store.Removed);
    }

    [Fact]
    public async Task CanaryTimeoutWithUnavailableMarkerStaysUnavailableAndIsNotRemoved()
    {
        var options = CreateOptions();
        var store = new InMemoryCookieProbeTargetStore();
        var failedAt = new DateTimeOffset(2026, 2, 1, 10, 0, 0, TimeSpan.Zero);
        const string target = "https://www.youtube.com/watch?v=i9lYwVm1NDg";
        store.Add(
            new CookieProbeTarget(CookieProvider.YouTube, target, 1, failedAt, failedAt, null)
        );
        var executor = new FakeYtDlpProcessExecutor
        {
            ResultByCall = (call, _) =>
                call == 1
                    ? new YtDlpProcessResult(0, YouTubeJson, string.Empty, false)
                    : new YtDlpProcessResult(-1, string.Empty, "ERROR: Video unavailable", true),
        };
        var probe = CreateProbe(executor, options, store, new ManualTimeProvider(failedAt));

        var result = await probe.ProbeAsync(
            CookieProvider.YouTube,
            YouTubeJar,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Unavailable, result.Outcome);
        Assert.Equal(CookieProbeStage.Canary, result.Stage);
        Assert.Equal(target, result.FailedTarget);
        var checkResult = Assert.Single(store.CheckResults);
        Assert.Equal(CookieProbeOutcome.Unavailable, checkResult.Outcome);
        Assert.Equal(target, checkResult.Target);
        Assert.False(string.IsNullOrWhiteSpace(checkResult.Message));
        Assert.Empty(store.Removed);
    }

    [Fact]
    public async Task YandexCanaryPreviewFormatIsRejected()
    {
        var options = CreateOptions();
        var store = new InMemoryCookieProbeTargetStore();
        var failedAt = new DateTimeOffset(2026, 2, 1, 10, 0, 0, TimeSpan.Zero);
        const string target = "https://music.yandex.ru/album/1/track/2";
        store.Add(
            new CookieProbeTarget(CookieProvider.YandexMusic, target, 1, failedAt, failedAt, null)
        );
        var executor = new FakeYtDlpProcessExecutor
        {
            ResultByCall = (call, _) =>
                call == 1
                    ? new YtDlpProcessResult(0, YandexJson, string.Empty, false)
                    : new YtDlpProcessResult(0, YandexPreviewJson, string.Empty, false),
        };
        var probe = CreateProbe(executor, options, store, new ManualTimeProvider(failedAt));

        var result = await probe.ProbeAsync(
            CookieProvider.YandexMusic,
            "cookies",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Rejected, result.Outcome);
        Assert.Contains("preview", result.Message, StringComparison.OrdinalIgnoreCase);
        var marked = Assert.Single(store.MarkedChecked);
        Assert.Equal(CookieProvider.YandexMusic, marked.Provider);
        Assert.Equal(target, marked.Target);
    }

    [Fact]
    public async Task CanaryStoreFailureIsUnavailable()
    {
        var options = CreateOptions();
        var store = new InMemoryCookieProbeTargetStore { FailReads = true };
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(0, YouTubeJson, string.Empty, false),
        };
        var probe = CreateProbe(
            executor,
            options,
            store,
            new ManualTimeProvider(DateTimeOffset.UtcNow)
        );

        var result = await probe.ProbeAsync(
            CookieProvider.YouTube,
            YouTubeJar,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Unavailable, result.Outcome);
    }

    private YouTubeOptions CreateOptions() =>
        new()
        {
            CookiesDirectory = Path.Combine(_directory.Root, "cookies"),
            ProxyUrl = "http://proxy.test:7890",
            CookieProbeTimeoutSeconds = 1,
            CookieProbeMaxConcurrency = 1,
        };

    private static YtDlpCookieProbe CreateProbe(
        FakeYtDlpProcessExecutor executor,
        YouTubeOptions options,
        ICookieProbeTargetStore? store = null,
        TimeProvider? timeProvider = null
    ) =>
        new(
            new FakeYtDlpBinaryManager(),
            executor,
            Options.Create(options),
            NullLogger<YtDlpCookieProbe>.Instance,
            store,
            timeProvider
        );

    private sealed class ThrowingBinaryManager : MARS.YouTube.Application.Ports.IYtDlpBinaryManager
    {
        public Task<string> GetExecutablePathAsync(CancellationToken cancellationToken) =>
            Task.FromException<string>(YtDlpException.BinaryUnavailable("binary is unavailable"));

        public Task<MARS.YouTube.Application.Models.YtDlpUpdateOutcome> UpdateAsync(
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public MARS.YouTube.Application.Models.YtDlpBinaryStatus GetStatus() =>
            new(null, "stable", null, null, false);
    }
}
