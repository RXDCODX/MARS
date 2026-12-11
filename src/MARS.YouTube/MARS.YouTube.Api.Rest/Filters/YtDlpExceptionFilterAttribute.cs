using MARS.YouTube.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MARS.YouTube.Api.Rest.Filters;

/// <summary>
/// Переводит ошибки yt-dlp в ProblemDetails с согласованными статусами.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class YtDlpExceptionFilterAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        var (statusCode, title, detail) = context.Exception switch
        {
            YtDlpException { Kind: YtDlpFailureKind.NotFound } exception => (
                StatusCodes.Status404NotFound,
                "YouTube video is not available",
                exception.Detail
            ),
            YtDlpException { Kind: YtDlpFailureKind.Timeout } exception => (
                StatusCodes.Status504GatewayTimeout,
                "yt-dlp timed out",
                exception.Detail
            ),
            YtDlpException { Kind: YtDlpFailureKind.BinaryUnavailable } exception => (
                StatusCodes.Status502BadGateway,
                "yt-dlp is not available",
                exception.Detail
            ),
            YtDlpException { Kind: YtDlpFailureKind.InvalidResponse } exception => (
                StatusCodes.Status502BadGateway,
                "yt-dlp returned an unexpected response",
                exception.Detail
            ),
            YtDlpException exception => (
                StatusCodes.Status502BadGateway,
                "yt-dlp failed",
                exception.Detail
            ),
            ArgumentException exception => (
                StatusCodes.Status400BadRequest,
                "Invalid YouTube request",
                exception.Message
            ),
            UriFormatException exception => (
                StatusCodes.Status400BadRequest,
                "Invalid YouTube request",
                exception.Message
            ),
            _ => (0, string.Empty, string.Empty),
        };

        if (statusCode == 0)
        {
            return;
        }

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.HttpContext.Request.Path,
        };
        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;

        context.Result = new ObjectResult(problem)
        {
            StatusCode = statusCode,
            ContentTypes = { "application/problem+json" },
        };
        context.ExceptionHandled = true;
    }
}
