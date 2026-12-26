using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using MARS.Shared.Constants.YouTube;
using MARS.Shared.Contracts.YouTube.Rest;
using MARS.Shared.Kernel;
using MARS.YouTube.Api.Rest.RateLimiting;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Hosting;

namespace MARS.YouTube.Api.Rest.Controllers;

/// <summary>
/// Открытые эндпоинты userscript: sync cookies, загрузчик, runtime и клиентский журнал.
/// </summary>
[ApiController]
[Route("api/YouTube/cookies")]
public sealed class YouTubeCookiesPublicController(
    IManagedCookiesService cookies,
    ICookieUserscriptService userscripts,
    ICookieLogsService logs,
    IHostEnvironment environment
) : ControllerBase
{
    private const long MaxSyncRequestBytes = 512 * 1024;
    private const long MaxClientLogRequestBytes = 8 * 1024;
    private const int MaxLoaderVersionLength = 64;

    private static readonly Regex HostPattern = new(
        @"^(?:[A-Za-z0-9.-]+|\[[0-9A-Fa-f:]+\])(?::[0-9]{1,5})?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    [HttpPost("{provider}/sync")]
    [RequestSizeLimit(MaxSyncRequestBytes)]
    [EnableRateLimiting(CookieRateLimitPolicies.Sync)]
    public async Task<ActionResult<OperationResult<CookieOperationResultDto>>> Sync(
        string provider,
        CancellationToken cancellationToken = default
    )
    {
        if (!CookieProviderIds.TryParse(provider, out _))
        {
            return InvalidProvider(provider);
        }

        if (!IsPlainTextContentType(Request.ContentType))
        {
            return ProblemResult(
                StatusCodes.Status415UnsupportedMediaType,
                "Unsupported Media Type",
                "Ожидается Content-Type: text/plain с Netscape cookies."
            );
        }

        var loaderVersion = ParseLoaderVersion(Request.Headers["X-MARS-Loader-Version"].ToString());
        var scriptRevision = ParseScriptRevision(
            Request.Headers["X-MARS-Script-Revision"].ToString()
        );
        var result = await cookies.SyncAsync(
            provider,
            Request.Body,
            loaderVersion,
            scriptRevision,
            cancellationToken
        );

        return ToResponse(result);
    }

    [HttpGet("userscript.user.js")]
    public async Task<ContentResult> GetUserscriptLoader(
        CancellationToken cancellationToken = default
    )
    {
        var active = await userscripts.GetActiveAsync(cancellationToken);
        var hasActive = active.Success && active.Result is not null;
        var script = UserscriptTemplate.BuildUserscript(
            ResolvePublicBaseUrl(),
            environment.EnvironmentName,
            hasActive ? active.Result!.Content : UserscriptTemplateConstants.DefaultBody,
            hasActive ? active.Result!.Revision : 0
        );
        Response.Headers.CacheControl = "no-store";

        return Content(script, "application/javascript; charset=utf-8");
    }

    [HttpGet("userscript-runtime")]
    public async Task<ActionResult<OperationResult<CookieUserscriptRuntimeDto>>> GetRuntime(
        CancellationToken cancellationToken = default
    )
    {
        return Ok(await userscripts.GetRuntimeAsync(cancellationToken));
    }

    [HttpPost("userscript/client-log")]
    [RequestSizeLimit(MaxClientLogRequestBytes)]
    [EnableRateLimiting(CookieRateLimitPolicies.ClientLog)]
    public async Task<ActionResult<OperationResult>> ClientLog(
        [FromBody] CookieClientLogRequest? request,
        CancellationToken cancellationToken = default
    )
    {
        return Ok(await logs.RecordClientLogAsync(request, cancellationToken));
    }

    [HttpPost("userscript/heartbeat")]
    [RequestSizeLimit(MaxClientLogRequestBytes)]
    [EnableRateLimiting(CookieRateLimitPolicies.Heartbeat)]
    public async Task<
        ActionResult<OperationResult<CookieUserscriptHeartbeatResultDto>>
    > UserscriptHeartbeat(
        [FromBody] CookieUserscriptHeartbeatRequest? request,
        CancellationToken cancellationToken = default
    )
    {
        return Ok(await logs.RecordUserscriptHeartbeatAsync(request, cancellationToken));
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

    private ObjectResult InvalidProvider(string provider) =>
        ProblemResult(
            StatusCodes.Status400BadRequest,
            "Invalid cookie provider",
            $"Unknown cookie provider '{provider}'. Expected 'youtube' or 'yandex-music'."
        );

    private ObjectResult ProblemResult(int statusCode, string title, string detail)
    {
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = Request.Path,
        };
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;

        return new ObjectResult(problem)
        {
            StatusCode = statusCode,
            ContentTypes = { "application/problem+json" },
        };
    }

    private string ResolvePublicBaseUrl()
    {
        var proto = FirstForwardedValue("X-Forwarded-Proto");
        var scheme =
            string.Equals(proto, "http", StringComparison.OrdinalIgnoreCase)
            || string.Equals(proto, "https", StringComparison.OrdinalIgnoreCase)
                ? proto!.ToLowerInvariant()
                : Request.Scheme;
        var host =
            SanitizeHost(FirstForwardedValue("X-Forwarded-Host"))
            ?? SanitizeHost(Request.Host.Value)
            ?? "localhost";

        return $"{scheme}://{host}";
    }

    private string? FirstForwardedValue(string headerName)
    {
        var raw = Request.Headers[headerName].ToString();

        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var first = raw.Split(',')[0].Trim();

        return first.Length == 0 ? null : first;
    }

    private static string? SanitizeHost(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();

        return HostPattern.IsMatch(trimmed) ? trimmed : null;
    }

    private static string? ParseLoaderVersion(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var sanitized = new string(
            raw.Select(character => char.IsControl(character) ? ' ' : character).ToArray()
        ).Trim();

        if (sanitized.Length == 0)
        {
            return null;
        }

        return sanitized.Length <= MaxLoaderVersionLength
            ? sanitized
            : sanitized[..MaxLoaderVersionLength];
    }

    private static int? ParseScriptRevision(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return int.TryParse(
            raw.Trim(),
            System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,
            out var revision
        )
            ? revision
            : null;
    }

    private static bool IsPlainTextContentType(string? contentType)
    {
        if (
            string.IsNullOrWhiteSpace(contentType)
            || !MediaTypeHeaderValue.TryParse(contentType, out var parsed)
            || parsed.MediaType is null
        )
        {
            return false;
        }

        return string.Equals(parsed.MediaType, "text/plain", StringComparison.OrdinalIgnoreCase);
    }
}
