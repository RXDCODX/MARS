using System.Collections.Concurrent;
using System.IO;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MARS.Platform.Infrastructure.Hosting.Middleware;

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
