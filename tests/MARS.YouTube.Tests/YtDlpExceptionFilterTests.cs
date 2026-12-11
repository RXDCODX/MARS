using MARS.YouTube.Api.Rest.Filters;
using MARS.YouTube.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;

namespace MARS.YouTube.Tests;

public class YtDlpExceptionFilterTests
{
    [Theory]
    [InlineData(YtDlpFailureKind.NotFound, 404)]
    [InlineData(YtDlpFailureKind.Timeout, 504)]
    [InlineData(YtDlpFailureKind.ProcessFailed, 502)]
    [InlineData(YtDlpFailureKind.InvalidResponse, 502)]
    [InlineData(YtDlpFailureKind.BinaryUnavailable, 502)]
    public void MapsYtDlpFailuresToProblemDetails(YtDlpFailureKind kind, int expectedStatus)
    {
        var context = CreateContext(new YtDlpException(kind, "detail"));

        new YtDlpExceptionFilterAttribute().OnException(context);

        Assert.True(context.ExceptionHandled);
        var result = Assert.IsType<ObjectResult>(context.Result);
        var problem = Assert.IsType<ProblemDetails>(result.Value);

        Assert.Equal(expectedStatus, result.StatusCode);
        Assert.Equal(expectedStatus, problem.Status);
        Assert.Equal("detail", problem.Detail);
    }

    [Fact]
    public void MapsArgumentErrorsToBadRequest()
    {
        var context = CreateContext(new ArgumentException("bad query"));

        new YtDlpExceptionFilterAttribute().OnException(context);

        var result = Assert.IsType<ObjectResult>(context.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, result.StatusCode);
    }

    [Fact]
    public void LeavesUnrelatedExceptionsToTheFramework()
    {
        var context = CreateContext(new InvalidOperationException("boom"));

        new YtDlpExceptionFilterAttribute().OnException(context);

        Assert.False(context.ExceptionHandled);
        Assert.Null(context.Result);
    }

    private static ExceptionContext CreateContext(Exception exception)
    {
        var httpContext = new DefaultHttpContext();
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());

        return new ExceptionContext(actionContext, []) { Exception = exception };
    }
}
