using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Contracts.YouTube.Rest;
using MARS.Shared.Kernel;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MARS.YouTube.Api.Rest.Controllers;

/// <summary>
/// Защищённое управление редактируемым userscript, его ревизиями и журналом cookies.
/// </summary>
[ApiController]
[Route("api/YouTube/cookies")]
[Authorize(Policy = ServiceAuthExtensionsConstants.PolicyName)]
public sealed class YouTubeCookiesAdminController(
    ICookieUserscriptService userscripts,
    ICookieLogsService logs
) : ControllerBase
{
    [HttpGet("userscript")]
    public async Task<ActionResult<OperationResult<CookieUserscriptDocumentDto>>> GetUserscript(
        CancellationToken cancellationToken = default
    )
    {
        return Ok(await userscripts.GetActiveAsync(cancellationToken));
    }

    [HttpPut("userscript")]
    public async Task<ActionResult<OperationResult<CookieUserscriptDocumentDto>>> SaveUserscript(
        [FromBody] CookieUserscriptSaveRequest? request,
        CancellationToken cancellationToken = default
    )
    {
        if (request is null)
        {
            return Ok(
                OperationResult<CookieUserscriptDocumentDto>.Fail(
                    "Тело запроса с содержимым скрипта обязательно."
                )
            );
        }

        return Ok(await userscripts.SaveAsync(request.Content, cancellationToken));
    }

    [HttpPost("userscript/reset")]
    public async Task<ActionResult<OperationResult<CookieUserscriptDocumentDto>>> ResetUserscript(
        CancellationToken cancellationToken = default
    )
    {
        return Ok(await userscripts.ResetAsync(cancellationToken));
    }

    [HttpGet("userscript/revisions")]
    public async Task<
        ActionResult<OperationResult<IReadOnlyList<CookieUserscriptRevisionDto>>>
    > GetRevisions(CancellationToken cancellationToken = default)
    {
        return Ok(await userscripts.ListRevisionsAsync(cancellationToken));
    }

    [HttpGet("userscript/revisions/{revision:int}")]
    public async Task<ActionResult<OperationResult<CookieUserscriptDocumentDto>>> GetRevision(
        int revision,
        CancellationToken cancellationToken = default
    )
    {
        return Ok(await userscripts.GetRevisionAsync(revision, cancellationToken));
    }

    [HttpPost("userscript/revisions/{revision:int}/restore")]
    public async Task<ActionResult<OperationResult<CookieUserscriptDocumentDto>>> RestoreRevision(
        int revision,
        CancellationToken cancellationToken = default
    )
    {
        return Ok(await userscripts.RestoreAsync(revision, cancellationToken));
    }

    [HttpPut("userscript/revisions/{revision:int}/pin")]
    public async Task<ActionResult<OperationResult<CookieUserscriptRevisionDto>>> PinRevision(
        int revision,
        [FromBody] CookieUserscriptPinRequest? request,
        CancellationToken cancellationToken = default
    )
    {
        if (request is null)
        {
            return Ok(
                OperationResult<CookieUserscriptRevisionDto>.Fail(
                    "Тело запроса с флагом закрепления обязательно."
                )
            );
        }

        return Ok(await userscripts.SetPinnedAsync(revision, request.Pinned, cancellationToken));
    }

    [HttpGet("logs")]
    public async Task<ActionResult<OperationResult<IReadOnlyList<CookieEventDto>>>> GetLogs(
        [FromQuery] string? provider = null,
        [FromQuery] string? source = null,
        [FromQuery] int? limit = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!string.IsNullOrWhiteSpace(provider) && !CookieProviderIds.TryParse(provider, out _))
        {
            return InvalidProvider(provider);
        }

        return Ok(await logs.GetLogsAsync(provider, source, limit, cancellationToken));
    }

    private ObjectResult InvalidProvider(string provider)
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Invalid cookie provider",
            Detail = $"Unknown cookie provider '{provider}'. Expected 'youtube' or 'yandex-music'.",
            Instance = Request.Path,
        };
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;

        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentTypes = { "application/problem+json" },
        };
    }
}
