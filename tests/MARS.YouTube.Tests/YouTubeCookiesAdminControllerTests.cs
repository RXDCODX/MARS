using System.Text;
using MARS.Shared.Constants.YouTube;
using MARS.Shared.Contracts.YouTube.Rest;
using MARS.Shared.Kernel;
using MARS.YouTube.Api.Rest.Controllers;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MARS.YouTube.Tests;

public class YouTubeCookiesAdminControllerTests
{
    [Fact]
    public async Task UserscriptEndpointsDelegateAndReturnEnvelopes()
    {
        var userscripts = new StubUserscriptService();
        var controller = Create(userscripts, new StubLogsService());
        var ct = TestContext.Current.CancellationToken;

        Assert.IsType<OkObjectResult>((await controller.GetUserscript(ct)).Result);
        Assert.IsType<OkObjectResult>(
            (await controller.SaveUserscript(new CookieUserscriptSaveRequest("body"), ct)).Result
        );
        Assert.Equal("body", userscripts.LastSavedContent);
        Assert.IsType<OkObjectResult>((await controller.ResetUserscript(ct)).Result);
        Assert.IsType<OkObjectResult>((await controller.GetRevisions(ct)).Result);
        Assert.IsType<OkObjectResult>((await controller.GetRevision(2, ct)).Result);
        Assert.Equal(2, userscripts.LastRevision);
        Assert.IsType<OkObjectResult>((await controller.RestoreRevision(2, ct)).Result);
        Assert.IsType<OkObjectResult>(
            (await controller.PinRevision(2, new CookieUserscriptPinRequest(true), ct)).Result
        );
        Assert.True(userscripts.LastPinned);
    }

    [Fact]
    public async Task NullBodiesReturnFailEnvelopes()
    {
        var controller = Create(new StubUserscriptService(), new StubLogsService());
        var ct = TestContext.Current.CancellationToken;

        var save = Assert.IsType<OkObjectResult>(
            (await controller.SaveUserscript(null, ct)).Result
        );
        var pin = Assert.IsType<OkObjectResult>((await controller.PinRevision(1, null, ct)).Result);

        Assert.False(
            Assert.IsType<OperationResult<CookieUserscriptDocumentDto>>(save.Value).Success
        );
        Assert.False(
            Assert.IsType<OperationResult<CookieUserscriptRevisionDto>>(pin.Value).Success
        );
    }

    [Fact]
    public async Task LogsEndpointValidatesProviderAndDelegatesFilters()
    {
        var logs = new StubLogsService();
        var controller = Create(new StubUserscriptService(), logs);
        var ct = TestContext.Current.CancellationToken;

        var ok = await controller.GetLogs("youtube", "client", 10, ct);
        Assert.IsType<OkObjectResult>(ok.Result);
        Assert.Equal("youtube", logs.LastProvider);
        Assert.Equal("client", logs.LastSource);
        Assert.Equal(10, logs.LastLimit);

        var invalid = await controller.GetLogs("unknown", null, null, ct);
        var problem = Assert.IsType<ObjectResult>(invalid.Result);
        Assert.Equal(400, problem.StatusCode);
        Assert.Contains("application/problem+json", problem.ContentTypes);
    }

    private static YouTubeCookiesAdminController Create(
        ICookieUserscriptService userscripts,
        ICookieLogsService logs
    ) =>
        new(userscripts, logs)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

    private static OperationResult<CookieUserscriptDocumentDto> Document(int revision = 1) =>
        OperationResult<CookieUserscriptDocumentDto>.Ok(
            new CookieUserscriptDocumentDto(
                revision,
                "body",
                false,
                false,
                null,
                Encoding.UTF8.GetByteCount("body")
            )
        );

    private sealed class StubUserscriptService : ICookieUserscriptService
    {
        public string? LastSavedContent { get; private set; }

        public int LastRevision { get; private set; }

        public bool LastPinned { get; private set; }

        public Task<OperationResult<CookieUserscriptDocumentDto>> GetActiveAsync(
            CancellationToken cancellationToken
        ) => Task.FromResult(Document());

        public Task<OperationResult<CookieUserscriptDocumentDto>> SaveAsync(
            string? content,
            CancellationToken cancellationToken
        )
        {
            LastSavedContent = content;

            return Task.FromResult(Document());
        }

        public Task<OperationResult<CookieUserscriptDocumentDto>> ResetAsync(
            CancellationToken cancellationToken
        ) => Task.FromResult(Document());

        public Task<OperationResult<IReadOnlyList<CookieUserscriptRevisionDto>>> ListRevisionsAsync(
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                OperationResult<IReadOnlyList<CookieUserscriptRevisionDto>>.Ok([
                    new CookieUserscriptRevisionDto(1, false, true, 4, DateTimeOffset.UtcNow),
                ])
            );

        public Task<OperationResult<CookieUserscriptDocumentDto>> GetRevisionAsync(
            int revision,
            CancellationToken cancellationToken
        )
        {
            LastRevision = revision;

            return Task.FromResult(Document(revision));
        }

        public Task<OperationResult<CookieUserscriptDocumentDto>> RestoreAsync(
            int revision,
            CancellationToken cancellationToken
        ) => Task.FromResult(Document());

        public Task<OperationResult<CookieUserscriptRevisionDto>> SetPinnedAsync(
            int revision,
            bool pinned,
            CancellationToken cancellationToken
        )
        {
            LastPinned = pinned;

            return Task.FromResult(
                OperationResult<CookieUserscriptRevisionDto>.Ok(
                    new CookieUserscriptRevisionDto(
                        revision,
                        pinned,
                        true,
                        4,
                        DateTimeOffset.UtcNow
                    )
                )
            );
        }

        public Task<OperationResult<CookieUserscriptRuntimeDto>> GetRuntimeAsync(
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                OperationResult<CookieUserscriptRuntimeDto>.Ok(
                    new CookieUserscriptRuntimeDto(0, UserscriptTemplateConstants.DefaultBody, null)
                )
            );
    }

    private sealed class StubLogsService : ICookieLogsService
    {
        public string? LastProvider { get; private set; }

        public string? LastSource { get; private set; }

        public int? LastLimit { get; private set; }

        public Task<OperationResult<IReadOnlyList<CookieEventDto>>> GetLogsAsync(
            string? provider,
            string? source,
            int? limit,
            CancellationToken cancellationToken
        )
        {
            LastProvider = provider;
            LastSource = source;
            LastLimit = limit;

            return Task.FromResult(
                OperationResult<IReadOnlyList<CookieEventDto>>.Ok([
                    new CookieEventDto(
                        1,
                        DateTimeOffset.UtcNow,
                        "youtube",
                        "client",
                        "test",
                        "recorded",
                        "info",
                        "message",
                        null,
                        null
                    ),
                ])
            );
        }

        public Task<OperationResult> RecordClientLogAsync(
            CookieClientLogRequest? request,
            CancellationToken cancellationToken
        ) => Task.FromResult(OperationResult.Ok());

        public Task<
            OperationResult<CookieUserscriptHeartbeatResultDto>
        > RecordUserscriptHeartbeatAsync(
            CookieUserscriptHeartbeatRequest? request,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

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
