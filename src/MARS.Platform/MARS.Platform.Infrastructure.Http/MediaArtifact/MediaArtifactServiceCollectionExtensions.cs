using System;
using System.Diagnostics.CodeAnalysis;
using MARS.Shared.Constants.Platform;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using static MARS.Shared.Constants.Platform.MediaArtifactServiceCollectionExtensionsConstants;

namespace MARS.Platform.Infrastructure.Http.MediaArtifact;

[ExcludeFromCodeCoverage]
public static class MediaArtifactServiceCollectionExtensions
{
    public static IServiceCollection AddMediaArtifactDownloader(this IServiceCollection services)
    {
        services
            .AddHttpClient(
                HttpClientName,
                client =>
                {
                    client.Timeout = TimeSpan.FromMinutes(5);
                }
            )
            .ConfigurePrimaryHttpMessageHandler(() =>
                new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                }
            );

        services.AddHttpClient<IMediaArtifactDownloader, MediaArtifactDownloader>(HttpClientName);
        return services;
    }
}
