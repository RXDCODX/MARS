using MARS.Shared.Contracts.YouTube.Rest;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using MARS.YouTube.Infrastructure.YtDlp.Cookies;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Tests;

public class CookieVerificationWorkerTests
{
    [Fact]
    public async Task CycleVerifiesOnlyProvidersWithManagedJarsAndHandlesErrors()
    {
        var youtube = State(CookieProvider.YouTube, hasManagedJar: true);
        var yandex = State(CookieProvider.YandexMusic, hasManagedJar: false);
        var runtime = new StubRuntime(youtube, yandex);
        var cookies = new StubManagedCookiesService
        {
            OnVerify = (provider, _) =>
            {
                if (provider == "yandex-music")
                {
                    throw new InvalidOperationException("should not be called");
                }

                return Task.FromResult(
                    new CookieOperationResultDto(
                        false,
                        "storage-unavailable",
                        "db down",
                        EmptyStatus()
                    )
                );
            },
        };
        var worker = CreateWorker(cookies, runtime);

        await worker.RunCycleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["youtube"], cookies.VerifiedProviders);
    }

    [Fact]
    public async Task CycleContinuesAfterProviderException()
    {
        var runtime = new StubRuntime(
            State(CookieProvider.YouTube, hasManagedJar: true),
            State(CookieProvider.YandexMusic, hasManagedJar: true)
        );
        var cookies = new StubManagedCookiesService
        {
            OnVerify = (provider, _) =>
            {
                if (provider == "youtube")
                {
                    throw new InvalidOperationException("boom");
                }

                return Task.FromResult(
                    new CookieOperationResultDto(true, "verified", "ok", EmptyStatus())
                );
            },
        };
        var worker = CreateWorker(cookies, runtime);

        await worker.RunCycleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["youtube", "yandex-music"], cookies.VerifiedProviders);
    }

    [Fact]
    public async Task BackgroundLoopStopsGracefullyOnCancellation()
    {
        var worker = CreateWorker(new StubManagedCookiesService(), new StubRuntime());

        await worker.StartAsync(TestContext.Current.CancellationToken);
        await worker.StopAsync(TestContext.Current.CancellationToken);

        Assert.True(true);
    }

    private static CookieVerificationWorker CreateWorker(
        IManagedCookiesService cookies,
        IManagedCookieRuntime runtime
    ) =>
        new(
            cookies,
            runtime,
            Options.Create(new YouTubeOptions { CookieVerificationIntervalHours = 1 }),
            NullLogger<CookieVerificationWorker>.Instance
        );

    private static ManagedCookieProviderState State(CookieProvider provider, bool hasManagedJar) =>
        hasManagedJar
            ? new ManagedCookieProviderState(
                provider,
                true,
                true,
                1,
                1,
                ["example.com"],
                null,
                null,
                "verified",
                null
            )
            : ManagedCookieProviderState.Empty(provider);

    private static CookieManagementStatusDto EmptyStatus() => new([], true, null);

    private sealed class StubRuntime(params ManagedCookieProviderState[] states)
        : IManagedCookieRuntime
    {
        public ManagedCookiesSnapshot GetSnapshot() =>
            new(
                true,
                null,
                states,
                states.Any(item => item.HasManagedJar),
                states.Any(item => item.HasManagedJar),
                true,
                false,
                null,
                Enum.GetValues<CookieProvider>().ToDictionary(provider => provider, _ => 0)
            );

        public CookieSourceResolution Resolve() => new(CookieSourceKind.None, null);

        public Task RefreshAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void MarkDatabaseUnavailable() { }
    }

    private sealed class StubManagedCookiesService : IManagedCookiesService
    {
        public Func<
            string,
            CancellationToken,
            Task<CookieOperationResultDto>
        >? OnVerify { get; set; }

        public List<string> VerifiedProviders { get; } = [];

        public Task<CookieManagementStatusDto> GetStatusAsync(
            CancellationToken cancellationToken
        ) => Task.FromResult(EmptyStatus());

        public Task<CookieOperationResultDto> UploadAsync(
            string provider,
            Stream content,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<CookieOperationResultDto> SyncAsync(
            string provider,
            Stream content,
            string? loaderVersion,
            int? scriptRevision,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<CookieOperationResultDto> DeleteAsync(
            string provider,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<CookieOperationResultDto> VerifyAsync(
            string provider,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public async Task<CookieOperationResultDto> VerifyScheduledAsync(
            string provider,
            CancellationToken cancellationToken
        )
        {
            VerifiedProviders.Add(provider);

            return OnVerify is null
                ? new CookieOperationResultDto(true, "verified", "ok", EmptyStatus())
                : await OnVerify(provider, cancellationToken);
        }
    }
}
