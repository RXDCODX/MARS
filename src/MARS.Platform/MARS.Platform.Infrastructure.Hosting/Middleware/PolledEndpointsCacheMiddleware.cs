using System.Collections.Concurrent;
using System.IO;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MARS.Platform.Infrastructure.Hosting.Middleware;

/// <summary>
/// Кэширует ответы «горячих» эндпоинтов (<c>/metrics</c>, <c>/health*</c>), которые
/// опрашиваются Prometheus, Docker healthcheck и панелью администратора с высокой
/// частотой и одновременно. Без кэша каждая волна опроса заставляет сервис
/// заново сериализовать все метрики и повторно выполнять проверки БД/RabbitMQ,
/// что даёт пики CPU.
///
/// Кэш короткий (по умолчанию ~2.5с) и объединяет параллельные запросы
/// (singleflight): пока идёт вычисление ответа, остальные ждут его результата,
/// а не запускают второе вычисление.
/// </summary>
public sealed class PolledEndpointsCacheMiddleware
{
    private readonly RequestDelegate _next;

    public PolledEndpointsCacheMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var cache = context.RequestServices.GetService<IMemoryCache>();
        var options =
            context.RequestServices.GetService<IOptions<PolledEndpointsCacheOptions>>()?.Value
            ?? context.RequestServices.GetService<PolledEndpointsCacheOptions>();

        // Если кэш не зарегистрирован (тонкий тестовый хост), просто пропускаем.
        if (cache is null || options is null)
        {
            await _next(context);
            return;
        }

        if (!HttpMethods.IsGet(context.Request.Method))
        {
            await _next(context);
            return;
        }

        var path = context.Request.Path.Value ?? string.Empty;
        if (!options.Paths.Contains(path, StringComparer.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        var cacheKey = $"polled:{path}";
        var ttl = options.Ttl <= TimeSpan.Zero ? TimeSpan.FromSeconds(2.5) : options.Ttl;

        if (TryGetCached(cache, cacheKey, ttl, out var cached) && cached is not null)
        {
            await WriteCachedAsync(context, cached);
            return;
        }

        var gate = PolledEndpointsCacheExtensions.PolledEndpointsCacheGates.GetOrAdd(
            cacheKey,
            _ => new SemaphoreSlim(1, 1)
        );
        await gate.WaitAsync(context.RequestAborted);
        try
        {
            if (TryGetCached(cache, cacheKey, ttl, out cached) && cached is not null)
            {
                await WriteCachedAsync(context, cached);
                return;
            }

            var originalBody = context.Response.Body;
            using var buffer = new MemoryStream();
            context.Response.Body = buffer;

            await _next(context);

            buffer.Position = 0;
            var bytes = buffer.ToArray();

            var entry = new CachedResponse(
                context.Response.StatusCode,
                context.Response.ContentType ?? "text/plain; charset=utf-8",
                bytes,
                DateTimeOffset.UtcNow
            );

            if (context.Response.StatusCode >= 200 && context.Response.StatusCode < 300)
            {
                cache.Set(cacheKey, entry, ttl);
            }

            context.Response.Body = originalBody;
            context.Response.ContentLength = bytes.Length;
            await originalBody.WriteAsync(bytes, context.RequestAborted);
        }
        finally
        {
            gate.Release();
        }
    }

    private static bool TryGetCached(
        IMemoryCache cache,
        string key,
        TimeSpan ttl,
        out CachedResponse? cached
    )
    {
        if (
            cache.TryGetValue(key, out cached)
            && cached is not null
            && DateTimeOffset.UtcNow - cached.Created < ttl
        )
        {
            return true;
        }

        cached = null;
        return false;
    }

    private static async Task WriteCachedAsync(HttpContext context, CachedResponse cached)
    {
        context.Response.StatusCode = cached.StatusCode;
        context.Response.ContentType = cached.ContentType;
        context.Response.ContentLength = cached.Body.Length;
        await context.Response.Body.WriteAsync(cached.Body, context.RequestAborted);
    }

    private sealed record CachedResponse(
        int StatusCode,
        string ContentType,
        byte[] Body,
        DateTimeOffset Created
    );
}

/// <summary>
/// Настройки кэша «горячих» эндпоинтов.
/// </summary>
public sealed class PolledEndpointsCacheOptions
{
    public TimeSpan Ttl { get; set; } = TimeSpan.FromSeconds(2.5);

    public string[] Paths { get; set; } = ["/metrics", "/health", "/health/ready", "/health/live"];
}

/// <summary>
/// Точки расширения DI для кэша «горячих» эндпоинтов.
/// </summary>
public static class PolledEndpointsCacheExtensions
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new(
        StringComparer.Ordinal
    );

    internal static ConcurrentDictionary<string, SemaphoreSlim> PolledEndpointsCacheGates => Gates;

    public static IServiceCollection AddPolledEndpointsCache(
        this IServiceCollection services,
        Action<PolledEndpointsCacheOptions>? configure = null
    )
    {
        var options = new PolledEndpointsCacheOptions();
        configure?.Invoke(options);
        services.AddSingleton(options);
        services.AddSingleton<IOptions<PolledEndpointsCacheOptions>>(
            new OptionsWrapper<PolledEndpointsCacheOptions>(options)
        );
        return services;
    }
}
