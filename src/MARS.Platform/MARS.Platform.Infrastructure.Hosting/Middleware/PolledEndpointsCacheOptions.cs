using System.Collections.Concurrent;
using System.IO;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MARS.Platform.Infrastructure.Hosting.Middleware;

public sealed class PolledEndpointsCacheOptions
{
    public TimeSpan Ttl { get; set; } = TimeSpan.FromSeconds(2.5);

    public string[] Paths { get; set; } = ["/metrics", "/health", "/health/ready", "/health/live"];
}

/// <summary>
/// Точки расширения DI для кэша «горячих» эндпоинтов.
/// </summary>
