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
/// Управление cookies для YouTube и Яндекс.Музыки. Содержимое cookies никогда
/// не возвращается и не логируется.
/// </summary>
[ApiController]
[Route("api/YouTube/cookies")]
[Authorize(Policy = ServiceAuthExtensionsConstants.PolicyName)]
public sealed class YouTubeCookiesController(
    IManagedCookiesService cookies,
    ICookieHealthService health,
    ICookieLogsService logs
) : ControllerBase
{
    private const long MaxRequestBytes = 512 * 1024;

    [HttpGet]
    public async Task<ActionResult<OperationResult<CookieManagementStatusDto>>> GetStatus(
        CancellationToken cancellationToken = default
    )
    {
        var status = await cookies.GetStatusAsync(cancellationToken);

        return Ok(OperationResult<CookieManagementStatusDto>.Ok(status));
    }

    [HttpGet("health")]
    public async Task<ActionResult<OperationResult<CookieHealthDto>>> GetHealth(
        CancellationToken cancellationToken = default
    )
    {
        var result = await health.GetHealthAsync(cancellationToken);

        return Ok(OperationResult<CookieHealthDto>.Ok(result));
    }

    [HttpPut("{provider}")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public async Task<ActionResult<OperationResult<CookieOperationResultDto>>> Upload(
        string provider,
        [FromForm(Name = "file")] IFormFile? file,
        CancellationToken cancellationToken = default
    )
    {
        if (!CookieProviderIds.TryParse(provider, out _))
        {
            return InvalidProvider(provider);
        }

        await using var stream = file?.OpenReadStream() ?? Stream.Null;
        var result = await cookies.UploadAsync(provider, stream, cancellationToken);

        return ToResponse(result);
    }

    [HttpDelete("{provider}")]
    public async Task<ActionResult<OperationResult<CookieOperationResultDto>>> Delete(
        string provider,
        CancellationToken cancellationToken = default
    )
    {
        if (!CookieProviderIds.TryParse(provider, out _))
        {
            return InvalidProvider(provider);
        }

        var result = await cookies.DeleteAsync(provider, cancellationToken);

        return ToResponse(result);
    }

    [HttpPost("{provider}/verify")]
    public async Task<ActionResult<OperationResult<CookieOperationResultDto>>> Verify(
        string provider,
        CancellationToken cancellationToken = default
    )
    {
        if (!CookieProviderIds.TryParse(provider, out _))
        {
            return InvalidProvider(provider);
        }

        var result = await cookies.VerifyAsync(provider, cancellationToken);

        return ToResponse(result);
    }

    [HttpPost("{provider}/userscript/sync-request")]
    public async Task<ActionResult<OperationResult>> RequestUserscriptSync(
        string provider,
        CancellationToken cancellationToken = default
    )
    {
        if (!CookieProviderIds.TryParse(provider, out _))
        {
            return InvalidProvider(provider);
        }

        return Ok(await logs.RequestUserscriptSyncAsync(provider, cancellationToken));
    }

    [HttpPost("{provider}/userscript/ping")]
    public async Task<ActionResult<OperationResult>> RequestUserscriptPing(
        string provider,
        CancellationToken cancellationToken = default
    )
    {
        if (!CookieProviderIds.TryParse(provider, out _))
        {
            return InvalidProvider(provider);
        }

        return Ok(await logs.RequestUserscriptPingAsync(provider, cancellationToken));
    }

    private ActionResult<OperationResult<CookieOperationResultDto>> ToResponse(
        CookieOperationResultDto result
    )
    {
        var response = result.Succeeded
            ? OperationResult<CookieOperationResultDto>.Ok(result)
            : OperationResult<CookieOperationResultDto>.Fail(result.Message);
        response.Result = result;

        return Ok(response);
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
