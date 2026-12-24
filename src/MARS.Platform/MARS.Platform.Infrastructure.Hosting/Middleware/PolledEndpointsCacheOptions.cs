using System.Collections.Concurrent;
using System.IO;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MARS.Platform.Infrastructure.Hosting.Middleware;

public sealed class PolledEndpointsCacheOptions
{
    // TTL согласован с интервалом опроса (прогрев Admin 30 s, scrape Prometheus 30 s): при 2.5 s кэш не перехватывал ни один из опросов.
    public TimeSpan Ttl { get; set; } = TimeSpan.FromSeconds(30);

    public string[] Paths { get; set; } = ["/metrics", "/health", "/health/ready", "/health/live"];
}

/// <summary>
/// Точки расширения DI для кэша «горячих» эндпоинтов.
/// </summary>
