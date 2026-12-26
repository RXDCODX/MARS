using System.Net;
using System.Text;
using MARS.Shared.Constants.YouTube;
using MARS.Shared.Contracts.YouTube.Rest;
using MARS.Shared.Kernel;
using MARS.TestKit;
using MARS.YouTube.Api.Rest.Controllers;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MARS.YouTube.Tests;

public class YouTubeCookiesPublicControllerTests
{
    [Fact]
    public async Task SyncRequiresPlainTextAndMapsEnvelopeWithResult()
    {
        var cookies = new StubManagedCookiesService();
        var controller = Create(cookies);

        using var wrong = new MemoryStream(Encoding.UTF8.GetBytes("{}"));
        controller = Create(cookies, contentType: "application/json", body: wrong);
        var unsupported = await controller.Sync("youtube", TestContext.Current.CancellationToken);
        var problemResult = Assert.IsType<ObjectResult>(unsupported.Result);
        Assert.Equal(415, problemResult.StatusCode);
        Assert.Contains("application/problem+json", problemResult.ContentTypes);

        var invalidProvider = await controller.Sync(
            "unknown",
            TestContext.Current.CancellationToken
        );
        Assert.Equal(400, Assert.IsType<ObjectResult>(invalidProvider.Result).StatusCode);

        using var body = new MemoryStream(Encoding.UTF8.GetBytes("cookie-line"));
        controller = Create(cookies, contentType: "text/plain; charset=utf-8", body: body);
        cookies.SyncResult = new CookieOperationResultDto(
            false,
            "rejected",
            "no",
            new CookieManagementStatusDto([], true, null)
        );

        var result = await controller.Sync("youtube", TestContext.Current.CancellationToken);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var envelope = Assert.IsType<OperationResult<CookieOperationResultDto>>(ok.Value);
        Assert.False(envelope.Success);
        Assert.NotNull(envelope.Result);
        Assert.Equal("rejected", envelope.Result!.Outcome);
        Assert.Equal("youtube", cookies.LastSyncProvider);
    }

    [Fact]
    public async Task SyncReadsAndClampsUserscriptHeaders()
    {
        var cookies = new StubManagedCookiesService();
        using var body = new MemoryStream(Encoding.UTF8.GetBytes("cookie-line"));
        var controller = Create(cookies, contentType: "text/plain", body: body);
        controller.Request.Headers["X-MARS-Loader-Version"] = "  " + new string('v', 70) + " ";
        controller.Request.Headers["X-MARS-Script-Revision"] = " 12 ";

        await controller.Sync("youtube", TestContext.Current.CancellationToken);

        Assert.Equal(new string('v', 64), cookies.LastLoaderVersion);
        Assert.Equal(12, cookies.LastScriptRevision);

        using var legacyBody = new MemoryStream(Encoding.UTF8.GetBytes("cookie-line"));
        var legacy = Create(cookies, contentType: "text/plain", body: legacyBody);
        legacy.Request.Headers["X-MARS-Loader-Version"] = "1.1.4";
        legacy.Request.Headers["X-MARS-Script-Revision"] = "not-a-number";

        await legacy.Sync("youtube", TestContext.Current.CancellationToken);

        Assert.Equal("1.1.4", cookies.LastLoaderVersion);
        Assert.Null(cookies.LastScriptRevision);

        using var missingBody = new MemoryStream(Encoding.UTF8.GetBytes("cookie-line"));
        var missing = Create(cookies, contentType: "text/plain", body: missingBody);

        await missing.Sync("youtube", TestContext.Current.CancellationToken);

        Assert.Null(cookies.LastLoaderVersion);
        Assert.Null(cookies.LastScriptRevision);
    }

    [Fact]
    public async Task LoaderUsesForwardedOriginAndNoStore()
    {
        var controller = Create(new StubManagedCookiesService(), environmentName: "Development");
        var context = new DefaultHttpContext();
        context.Request.Scheme = "http";
        context.Request.Host = new HostString("localhost:5000");
        context.Request.Headers["X-Forwarded-Proto"] = "https";
        context.Request.Headers["X-Forwarded-Host"] = "mars.example.com, proxy";
        controller.ControllerContext = new ControllerContext { HttpContext = context };

        var result = await controller.GetUserscriptLoader(TestContext.Current.CancellationToken);

        Assert.Equal("application/javascript; charset=utf-8", result.ContentType);
        Assert.Equal("no-store", context.Response.Headers.CacheControl.ToString());
        Assert.Contains("https://mars.example.com", result.Content, StringComparison.Ordinal);
        Assert.Contains("@connect      mars.example.com", result.Content, StringComparison.Ordinal);
        Assert.Contains(
            "@name         MARS Cookies Sync Loader (dev · mars.example.com)",
            result.Content,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "@namespace    https://github.com/RXDCODX/MARS/mars.example.com",
            result.Content,
            StringComparison.Ordinal
        );
        Assert.Contains("@version      2.0.0.0", result.Content, StringComparison.Ordinal);
        Assert.Contains(
            UserscriptTemplateConstants.DefaultBody,
            result.Content,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain("new Function", result.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("eval", result.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("trustedTypes", result.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("userscript-runtime", result.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LoaderEmbedsActiveRevisionAndBodyVerbatim()
    {
        const string content = "const marker = '__NAME__';\nreturn;\n";
        var userscripts = new StubUserscriptService
        {
            ActiveResult = OperationResult<CookieUserscriptDocumentDto>.Ok(
                new CookieUserscriptDocumentDto(
                    7,
                    content,
                    false,
                    false,
                    DateTimeOffset.UtcNow,
                    content.Length
                )
            ),
        };
        var controller = Create(new StubManagedCookiesService(), userscripts: userscripts);
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("mars.example.com");
        controller.ControllerContext = new ControllerContext { HttpContext = context };

        var result = await controller.GetUserscriptLoader(TestContext.Current.CancellationToken);

        Assert.Equal(1, userscripts.ActiveCalls);
        Assert.Equal("no-store", context.Response.Headers.CacheControl.ToString());
        Assert.Contains("@version      2.0.0.7", result.Content, StringComparison.Ordinal);
        Assert.Contains("var scriptRevision = 7;", result.Content, StringComparison.Ordinal);
        Assert.Contains("const marker = '__NAME__';", result.Content, StringComparison.Ordinal);
        Assert.DoesNotContain(
            UserscriptTemplateConstants.DefaultBody,
            result.Content,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task LoaderFallsBackToBuiltinRevisionWhenStorageFails()
    {
        var userscripts = new StubUserscriptService
        {
            ActiveResult = OperationResult<CookieUserscriptDocumentDto>.Fail("storage unavailable"),
        };
        var controller = Create(new StubManagedCookiesService(), userscripts: userscripts);
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("mars.example.com");
        controller.ControllerContext = new ControllerContext { HttpContext = context };

        var result = await controller.GetUserscriptLoader(TestContext.Current.CancellationToken);

        Assert.Equal(1, userscripts.ActiveCalls);
        Assert.Equal("application/javascript; charset=utf-8", result.ContentType);
        Assert.Equal("no-store", context.Response.Headers.CacheControl.ToString());
        Assert.Contains("@version      2.0.0.0", result.Content, StringComparison.Ordinal);
        Assert.Contains("var scriptRevision = 0;", result.Content, StringComparison.Ordinal);
        Assert.Contains(
            UserscriptTemplateConstants.DefaultBody,
            result.Content,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task LoaderIdentityFollowsEnvironmentAndRequestHost()
    {
        var devController = Create(new StubManagedCookiesService(), environmentName: "Development");
        var devContext = new DefaultHttpContext();
        devContext.Request.Scheme = "http";
        devContext.Request.Host = new HostString("localhost:6001");
        devController.ControllerContext = new ControllerContext { HttpContext = devContext };

        var prodController = Create(new StubManagedCookiesService(), environmentName: "Production");
        var prodContext = new DefaultHttpContext();
        prodContext.Request.Scheme = "https";
        prodContext.Request.Host = new HostString("mars.example.com");
        prodController.ControllerContext = new ControllerContext { HttpContext = prodContext };

        var ct = TestContext.Current.CancellationToken;
        var devLoader = (await devController.GetUserscriptLoader(ct)).Content;
        var prodLoader = (await prodController.GetUserscriptLoader(ct)).Content;

        Assert.Contains(
            "@name         MARS Cookies Sync Loader (dev · localhost:6001)",
            devLoader,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "@namespace    https://github.com/RXDCODX/MARS/localhost:6001",
            devLoader,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "@name         MARS Cookies Sync Loader (prod · mars.example.com)",
            prodLoader,
            StringComparison.Ordinal
        );
        Assert.NotEqual(devLoader, prodLoader);
    }

    [Fact]
    public async Task LoaderFallsBackOnInvalidForwardedHeaders()
    {
        var controller = Create(new StubManagedCookiesService());
        var context = new DefaultHttpContext();
        context.Request.Scheme = "http";
        context.Request.Host = new HostString("localhost:5000");
        context.Request.Headers["X-Forwarded-Proto"] = "javascript";
        context.Request.Headers["X-Forwarded-Host"] = "bad host\r\n;alert(1)";
        controller.ControllerContext = new ControllerContext { HttpContext = context };

        var result = await controller.GetUserscriptLoader(TestContext.Current.CancellationToken);

        Assert.Contains("http://localhost:5000", result.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("alert(1)", result.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RuntimeAndClientLogReturnServiceEnvelope()
    {
        var userscripts = new StubUserscriptService();
        var logs = new StubLogsService();
        var controller = Create(
            new StubManagedCookiesService(),
            userscripts: userscripts,
            logs: logs
        );
        var ct = TestContext.Current.CancellationToken;

        var runtime = await controller.GetRuntime(ct);
        Assert.IsType<OkObjectResult>(runtime.Result);
        Assert.Equal(1, userscripts.RuntimeCalls);

        var okEnvelope = Assert.IsType<OkObjectResult>(
            (
                await controller.ClientLog(
                    new CookieClientLogRequest("youtube", "info", "test", "msg"),
                    ct
                )
            ).Result
        );
        Assert.True(Assert.IsType<OperationResult>(okEnvelope.Value).Success);

        logs.ClientLogResult = OperationResult.Fail("bad");
        var failedEnvelope = Assert.IsType<OkObjectResult>(
            (await controller.ClientLog(null, ct)).Result
        );
        Assert.False(Assert.IsType<OperationResult>(failedEnvelope.Value).Success);
    }

    [Fact]
    public async Task HeartbeatReturnsServiceEnvelopeAndDelegatesRequest()
    {
        var logs = new StubLogsService
        {
            HeartbeatResult = OperationResult<CookieUserscriptHeartbeatResultDto>.Ok(
                new CookieUserscriptHeartbeatResultDto(true)
            ),
        };
        var controller = Create(new StubManagedCookiesService(), logs: logs);
        var request = new CookieUserscriptHeartbeatRequest(
            "youtube",
            "1.1.4",
            3,
            ["gm-cookie", "gm-xmlhttp-request"]
        );

        var result = await controller.UserscriptHeartbeat(
            request,
            TestContext.Current.CancellationToken
        );

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var envelope = Assert.IsType<OperationResult<CookieUserscriptHeartbeatResultDto>>(ok.Value);
        Assert.True(envelope.Success);
        Assert.True(envelope.Result!.SyncRequested);
        Assert.Same(request, logs.LastHeartbeatRequest);

        logs.HeartbeatResult = OperationResult<CookieUserscriptHeartbeatResultDto>.Fail("bad");
        var failed = Assert.IsType<OkObjectResult>(
            (
                await controller.UserscriptHeartbeat(null, TestContext.Current.CancellationToken)
            ).Result
        );
        Assert.False(
            Assert.IsType<OperationResult<CookieUserscriptHeartbeatResultDto>>(failed.Value).Success
        );
        Assert.Null(logs.LastHeartbeatRequest);
        Assert.NotNull(logs);
    }

    private static YouTubeCookiesPublicController Create(
        IManagedCookiesService cookies,
        string? contentType = "text/plain",
        Stream? body = null,
        ICookieUserscriptService? userscripts = null,
        ICookieLogsService? logs = null,
        string environmentName = "Development"
    )
    {
        var context = new DefaultHttpContext();
        context.Request.ContentType = contentType;

        if (body is not null)
        {
            context.Request.Body = body;
        }

        return new YouTubeCookiesPublicController(
            cookies,
            userscripts ?? new StubUserscriptService(),
            logs ?? new StubLogsService(),
            new TestHostEnvironment { EnvironmentName = environmentName }
        )
        {
            ControllerContext = new ControllerContext { HttpContext = context },
        };
    }

    private sealed class StubManagedCookiesService : IManagedCookiesService
    {
        public CookieOperationResultDto SyncResult { get; set; } =
            new(true, "saved", "ok", new CookieManagementStatusDto([], true, null));

        public string? LastSyncProvider { get; private set; }

        public string? LastLoaderVersion { get; private set; }

        public int? LastScriptRevision { get; private set; }

        public Task<CookieManagementStatusDto> GetStatusAsync(
            CancellationToken cancellationToken
        ) => Task.FromResult(new CookieManagementStatusDto([], true, null));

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
        )
        {
            LastSyncProvider = provider;
            LastLoaderVersion = loaderVersion;
            LastScriptRevision = scriptRevision;

            return Task.FromResult(SyncResult);
        }

        public Task<CookieOperationResultDto> DeleteAsync(
            string provider,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<CookieOperationResultDto> VerifyAsync(
            string provider,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<CookieOperationResultDto> VerifyScheduledAsync(
            string provider,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();
    }

    private sealed class StubUserscriptService : ICookieUserscriptService
    {
        public int RuntimeCalls { get; private set; }

        public int ActiveCalls { get; private set; }

        public OperationResult<CookieUserscriptDocumentDto> ActiveResult { get; set; } =
            OperationResult<CookieUserscriptDocumentDto>.Ok(
                new CookieUserscriptDocumentDto(
                    0,
                    UserscriptTemplateConstants.DefaultBody,
                    true,
                    false,
                    null,
                    UserscriptTemplateConstants.DefaultBody.Length
                )
            );

        public Task<OperationResult<CookieUserscriptDocumentDto>> GetActiveAsync(
            CancellationToken cancellationToken
        )
        {
            ActiveCalls++;

            return Task.FromResult(ActiveResult);
        }

        public Task<OperationResult<CookieUserscriptDocumentDto>> SaveAsync(
            string? content,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<OperationResult<CookieUserscriptDocumentDto>> ResetAsync(
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<OperationResult<IReadOnlyList<CookieUserscriptRevisionDto>>> ListRevisionsAsync(
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<OperationResult<CookieUserscriptDocumentDto>> GetRevisionAsync(
            int revision,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<OperationResult<CookieUserscriptDocumentDto>> RestoreAsync(
            int revision,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<OperationResult<CookieUserscriptRevisionDto>> SetPinnedAsync(
            int revision,
            bool pinned,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<OperationResult<CookieUserscriptRuntimeDto>> GetRuntimeAsync(
            CancellationToken cancellationToken
        )
        {
            RuntimeCalls++;

            return Task.FromResult(
                OperationResult<CookieUserscriptRuntimeDto>.Ok(
                    new CookieUserscriptRuntimeDto(1, "body", DateTimeOffset.UtcNow)
                )
            );
        }
    }

    private sealed class StubLogsService : ICookieLogsService
    {
        public OperationResult ClientLogResult { get; set; } = OperationResult.Ok();

        public OperationResult<CookieUserscriptHeartbeatResultDto> HeartbeatResult { get; set; } =
            OperationResult<CookieUserscriptHeartbeatResultDto>.Ok(
                new CookieUserscriptHeartbeatResultDto(false)
            );

        public CookieUserscriptHeartbeatRequest? LastHeartbeatRequest { get; private set; }

        public Task<OperationResult<IReadOnlyList<CookieEventDto>>> GetLogsAsync(
            string? provider,
            string? source,
            int? limit,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<OperationResult> RecordClientLogAsync(
            CookieClientLogRequest? request,
            CancellationToken cancellationToken
        ) => Task.FromResult(ClientLogResult);

        public Task<
            OperationResult<CookieUserscriptHeartbeatResultDto>
        > RecordUserscriptHeartbeatAsync(
            CookieUserscriptHeartbeatRequest? request,
            CancellationToken cancellationToken
        )
        {
            LastHeartbeatRequest = request;

            return Task.FromResult(HeartbeatResult);
        }

        public Task<OperationResult> RequestUserscriptSyncAsync(
            string provider,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<OperationResult> RequestUserscriptPingAsync(
            string provider,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();
    }
}
