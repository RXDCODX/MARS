using MARS.Platform.Infrastructure.Hosting.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MARS.Shared.Tests.Middleware;

/// <summary>
/// Кэш «горячих» эндпоинтов: Prometheus и health-check'и опрашивают сервис
/// постоянно, поэтому повторный GET в пределах TTL не должен повторять работу.
/// </summary>
public sealed class PolledEndpointsCacheMiddlewareTests
{
    [Fact]
    public async Task SecondRequestIsServedFromCacheWithoutInvokingNext()
    {
        var calls = 0;
        var middleware = new PolledEndpointsCacheMiddleware(context =>
        {
            calls++;
            context.Response.StatusCode = StatusCodes.Status200OK;
            context.Response.ContentType = "text/plain";
            return context.Response.WriteAsync("payload");
        });
        await using var services = CreateServices();

        var first = CreateContext(services, "/metrics");
        await middleware.InvokeAsync(first);

        var second = CreateContext(services, "/metrics");
        await middleware.InvokeAsync(second);

        Assert.Equal(1, calls);
        Assert.Equal(StatusCodes.Status200OK, second.Response.StatusCode);
        Assert.Equal("text/plain", second.Response.ContentType);
        Assert.Equal("payload", ReadBody(second));
        Assert.Equal(first.Response.ContentLength, second.Response.ContentLength);
    }

    [Theory]
    [InlineData("POST", "/metrics")]
    [InlineData("GET", "/api/Media/info")]
    public async Task NonGetOrUnlistedPathPassesThrough(string method, string path)
    {
        var calls = 0;
        var middleware = new PolledEndpointsCacheMiddleware(_ =>
        {
            calls++;
            return Task.CompletedTask;
        });
        await using var services = CreateServices();

        var context = CreateContext(services, path, method);
        await middleware.InvokeAsync(context);

        var second = CreateContext(services, path, method);
        await middleware.InvokeAsync(second);

        Assert.Equal(2, calls);
    }

    /// <summary>
    /// Семафоры кэша общие для процесса: словарь должен существовать даже без
    /// зарегистрированного middleware, иначе первый же запрос создавал бы его
    /// заново под гонкой.
    /// </summary>
    [Fact]
    public void GatesDictionaryIsSharedAndAvailable()
    {
        var gates = PolledEndpointsCacheExtensions.PolledEndpointsCacheGates;

        Assert.NotNull(gates);
        Assert.Same(gates, PolledEndpointsCacheExtensions.PolledEndpointsCacheGates);
    }

    private static ServiceProvider CreateServices()
    {
        var services = new ServiceCollection();
        services.AddMemoryCache();
        services.AddSingleton<IOptions<PolledEndpointsCacheOptions>>(
            Options.Create(
                new PolledEndpointsCacheOptions
                {
                    Ttl = TimeSpan.FromSeconds(30),
                    Paths = ["/metrics"],
                }
            )
        );

        return services.BuildServiceProvider();
    }

    private static DefaultHttpContext CreateContext(
        IServiceProvider services,
        string path,
        string method = "GET"
    )
    {
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();

        return context;
    }

    private static string ReadBody(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);

        return reader.ReadToEnd();
    }
}
