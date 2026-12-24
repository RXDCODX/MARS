using MARS.Shared.Contracts.YouTube.Rest;
using MARS.Shared.Kernel;
using MARS.YouTube.Api.Rest.Controllers;
using MARS.YouTube.Application.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MARS.YouTube.Tests;

public class YouTubeCookiesControllerTests
{
    [Fact]
    public async Task GetStatusWrapsResultInOperationResult()
    {
        var service = new StubManagedCookiesService();
        var controller = Create(service);

        var result = await controller.GetStatus(TestContext.Current.CancellationToken);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var envelope = Assert.IsType<MARS.Shared.Kernel.OperationResult<CookieManagementStatusDto>>(
            ok.Value
        );
        Assert.True(envelope.Success);
        Assert.True(envelope.Result!.DatabaseAvailable);
    }

    [Fact]
    public async Task GetHealthWrapsResultInOperationResult()
    {
        var controller = Create(new StubManagedCookiesService());

        var result = await controller.GetHealth(TestContext.Current.CancellationToken);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var envelope = Assert.IsType<MARS.Shared.Kernel.OperationResult<CookieHealthDto>>(ok.Value);
        Assert.True(envelope.Success);
        Assert.True(envelope.Result!.DatabaseAvailable);
    }

    [Fact]
    public async Task InvalidProviderReturnsProblemDetails400()
    {
        var controller = Create(new StubManagedCookiesService());

        var upload = await controller.Upload(
            "unknown",
            file: null,
            TestContext.Current.CancellationToken
        );
        var delete = await controller.Delete("unknown", TestContext.Current.CancellationToken);
        var verify = await controller.Verify("unknown", TestContext.Current.CancellationToken);
        var syncRequest = await controller.RequestUserscriptSync(
            "unknown",
            TestContext.Current.CancellationToken
        );
        var pingRequest = await controller.RequestUserscriptPing(
            "unknown",
            TestContext.Current.CancellationToken
        );

        AssertProblem(upload.Result);
        AssertProblem(delete.Result);
        AssertProblem(verify.Result);
        AssertProblem(syncRequest.Result);
        AssertProblem(pingRequest.Result);
    }

    [Fact]
    public async Task UserscriptCommandsDelegateAndReturnEnvelope()
    {
        var logs = new StubLogsService();
        var controller = Create(new StubManagedCookiesService(), logs);

        var sync = await controller.RequestUserscriptSync(
            "youtube",
            TestContext.Current.CancellationToken
        );
        var ping = await controller.RequestUserscriptPing(
            "yandex-music",
            TestContext.Current.CancellationToken
        );

        var syncOk = Assert.IsType<OkObjectResult>(sync.Result);
        Assert.True(Assert.IsType<MARS.Shared.Kernel.OperationResult>(syncOk.Value).Success);
        var pingOk = Assert.IsType<OkObjectResult>(ping.Result);
        Assert.True(Assert.IsType<MARS.Shared.Kernel.OperationResult>(pingOk.Value).Success);
        Assert.Equal(["youtube", "yandex-music"], logs.RequestedProviders);

        logs.CommandResult = MARS.Shared.Kernel.OperationResult.Fail("storage down");
        var failed = await controller.RequestUserscriptSync(
            "youtube",
            TestContext.Current.CancellationToken
        );
        var failedOk = Assert.IsType<OkObjectResult>(failed.Result);
        var envelope = Assert.IsType<MARS.Shared.Kernel.OperationResult>(failedOk.Value);
        Assert.False(envelope.Success);
        Assert.Equal("storage down", envelope.ErrorMessage);
    }

    [Fact]
    public async Task UploadMapsServiceResultAndPassesFileStream()
    {
        var service = new StubManagedCookiesService
        {
            UploadResult = new CookieOperationResultDto(
                true,
                "saved",
                "Cookies проверены и сохранены.",
                StubManagedCookiesService.Status
            ),
        };
        var controller = Create(service);
        var file = new FormFile(
            new MemoryStream("cookie-content"u8.ToArray()),
            0,
            14,
            "file",
            "cookies.txt"
        );

        var result = await controller.Upload(
            "youtube",
            file,
            TestContext.Current.CancellationToken
        );

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var envelope = Assert.IsType<MARS.Shared.Kernel.OperationResult<CookieOperationResultDto>>(
            ok.Value
        );
        Assert.True(envelope.Success);
        Assert.Equal("saved", envelope.Result!.Outcome);
        Assert.Equal(1, service.UploadCalls);
    }

    [Fact]
    public async Task FailedResultStillCarriesStatusForFrontend()
    {
        var service = new StubManagedCookiesService
        {
            DeleteResult = new CookieOperationResultDto(
                false,
                "storage-unavailable",
                "Storage unavailable.",
                StubManagedCookiesService.Status
            ),
        };
        var controller = Create(service);

        var result = await controller.Delete("youtube", TestContext.Current.CancellationToken);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var envelope = Assert.IsType<MARS.Shared.Kernel.OperationResult<CookieOperationResultDto>>(
            ok.Value
        );
        Assert.False(envelope.Success);
        Assert.NotNull(envelope.Result);
        Assert.Equal("storage-unavailable", envelope.Result!.Outcome);
    }

    [Fact]
    public async Task DeleteAndVerifyCallService()
    {
        var service = new StubManagedCookiesService();
        var controller = Create(service);

        await controller.Delete("yandex-music", TestContext.Current.CancellationToken);
        await controller.Verify("yandex-music", TestContext.Current.CancellationToken);

        Assert.Equal("yandex-music", service.LastDeleteProvider);
        Assert.Equal("yandex-music", service.LastVerifyProvider);
    }

    private static YouTubeCookiesController Create(
        IManagedCookiesService service,
        ICookieLogsService? logs = null
    ) =>
        new(service, new StubCookieHealthService(), logs ?? new StubLogsService())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

    private static void AssertProblem(IActionResult? result)
    {
        var objectResult = Assert.IsType<ObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(objectResult.Value);
        Assert.Equal(400, objectResult.StatusCode);
        Assert.Equal(400, problem.Status);
    }

    private sealed class StubCookieHealthService : ICookieHealthService
    {
        public static readonly CookieHealthDto Health = new([], true, null);

        public Task<CookieHealthDto> GetHealthAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Health);
    }

    private sealed class StubLogsService : ICookieLogsService
    {
        public List<string> RequestedProviders { get; } = [];

        public MARS.Shared.Kernel.OperationResult CommandResult { get; set; } =
            MARS.Shared.Kernel.OperationResult.Ok();

        public Task<OperationResult<IReadOnlyList<CookieEventDto>>> GetLogsAsync(
            string? provider,
            string? source,
            int? limit,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<OperationResult> RecordClientLogAsync(
            CookieClientLogRequest? request,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<
            OperationResult<CookieUserscriptHeartbeatResultDto>
        > RecordUserscriptHeartbeatAsync(
            CookieUserscriptHeartbeatRequest? request,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<OperationResult> RequestUserscriptSyncAsync(
            string provider,
            CancellationToken cancellationToken
        )
        {
            RequestedProviders.Add(provider);

            return Task.FromResult(CommandResult);
        }

        public Task<OperationResult> RequestUserscriptPingAsync(
            string provider,
            CancellationToken cancellationToken
        )
        {
            RequestedProviders.Add(provider);

            return Task.FromResult(CommandResult);
        }
    }

    private sealed class StubManagedCookiesService : IManagedCookiesService
    {
        public static readonly CookieManagementStatusDto Status = new(
            [
                new CookieProviderStatusDto(
                    "youtube",
                    false,
                    false,
                    "none",
                    null,
                    null,
                    "never",
                    null,
                    0,
                    [],
                    0,
                    false,
                    0
                ),
                new CookieProviderStatusDto(
                    "yandex-music",
                    false,
                    false,
                    "none",
                    null,
                    null,
                    "never",
                    null,
                    0,
                    [],
                    0,
                    false,
                    0
                ),
            ],
            true,
            null
        );

        public CookieOperationResultDto UploadResult { get; set; } =
            new(true, "saved", "saved", Status);

        public CookieOperationResultDto DeleteResult { get; set; } =
            new(true, "deleted", "deleted", Status);

        public CookieOperationResultDto VerifyResult { get; set; } =
            new(true, "verified", "verified", Status);

        public int UploadCalls { get; private set; }

        public string? LastDeleteProvider { get; private set; }

        public string? LastVerifyProvider { get; private set; }

        public Task<CookieManagementStatusDto> GetStatusAsync(
            CancellationToken cancellationToken
        ) => Task.FromResult(Status);

        public Task<CookieOperationResultDto> UploadAsync(
            string provider,
            Stream content,
            CancellationToken cancellationToken
        )
        {
            UploadCalls++;
            _ = content.ReadByte();

            return Task.FromResult(UploadResult);
        }

        public Task<CookieOperationResultDto> SyncAsync(
            string provider,
            Stream content,
            string? loaderVersion,
            int? scriptRevision,
            CancellationToken cancellationToken
        ) => UploadAsync(provider, content, cancellationToken);

        public Task<CookieOperationResultDto> DeleteAsync(
            string provider,
            CancellationToken cancellationToken
        )
        {
            LastDeleteProvider = provider;

            return Task.FromResult(DeleteResult);
        }

        public Task<CookieOperationResultDto> VerifyAsync(
            string provider,
            CancellationToken cancellationToken
        )
        {
            LastVerifyProvider = provider;

            return Task.FromResult(VerifyResult);
        }

        public Task<CookieOperationResultDto> VerifyScheduledAsync(
            string provider,
            CancellationToken cancellationToken
        ) => VerifyAsync(provider, cancellationToken);
    }
}
