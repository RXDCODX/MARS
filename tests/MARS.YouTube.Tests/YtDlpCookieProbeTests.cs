using MARS.YouTube.Application;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using MARS.YouTube.Infrastructure.YtDlp.Cookies;
using MARS.YouTube.Infrastructure.YtDlp.Processes;
using MARS.YouTube.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Tests;

public class YtDlpCookieProbeTests : IDisposable
{
    private const string YouTubeJson =
        """{ "id": "dQw4w9WgXcQ", "title": "Reference", "formats": [] }""";

    private const string YandexJson =
        """{ "id": "143540328", "title": "VIBE COP", "artist": "HEALTH", "formats": [ { "format_id": "mp3-320k", "ext": "mp3", "vcodec": "none", "acodec": "mp3" } ] }""";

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
            "cookie-file-content",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Verified, result.Outcome);
        Assert.NotNull(candidatePath);
        Assert.StartsWith(
            options.PrivateCookiesDirectory,
            candidatePath!,
            StringComparison.Ordinal
        );
        Assert.Equal("cookie-file-content", candidateContent);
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
        Assert.Contains(
            "youtubepot-bgutilhttp:base_url=http://bgutil.test:4416",
            executor.LastArguments
        );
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
            "secret-cookie-value",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Rejected, result.Outcome);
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
            "secret-cookie-value",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(CookieProbeOutcome.Unavailable, result.Outcome);
        Assert.DoesNotContain("probe-secret", result.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("user:secret", result.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-cookie-value", result.Message, StringComparison.Ordinal);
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
            "cookies",
            TestContext.Current.CancellationToken
        );
        Assert.Equal(CookieProbeOutcome.Unavailable, timeout.Outcome);

        var probe = new YtDlpCookieProbe(
            new ThrowingBinaryManager(),
            new FakeYtDlpProcessExecutor(),
            Options.Create(options),
            NullLogger<YtDlpCookieProbe>.Instance
        );
        var unavailable = await probe.ProbeAsync(
            CookieProvider.YouTube,
            "cookies",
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

    private YouTubeOptions CreateOptions() =>
        new()
        {
            CookiesDirectory = Path.Combine(_directory.Root, "cookies"),
            ProxyUrl = "http://proxy.test:7890",
            PoTokenProviderUrl = "http://bgutil.test:4416",
            CookieProbeTimeoutSeconds = 1,
            CookieProbeMaxConcurrency = 1,
        };

    private static YtDlpCookieProbe CreateProbe(
        FakeYtDlpProcessExecutor executor,
        YouTubeOptions options
    ) =>
        new(
            new FakeYtDlpBinaryManager(),
            executor,
            Options.Create(options),
            NullLogger<YtDlpCookieProbe>.Instance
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
