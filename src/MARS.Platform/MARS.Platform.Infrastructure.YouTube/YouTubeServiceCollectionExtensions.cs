using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Constants.Platform;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MARS.Platform.Infrastructure.YouTube;

/// <summary>
/// Регистрация клиента <c>MARS.YouTube</c>.
/// </summary>
public static class YouTubeServiceCollectionExtensions
{
    public static IServiceCollection AddYtDlpYouTube(this IServiceCollection services)
    {
        services
            .AddOptions<YouTubeClientOptions>()
            .BindConfiguration(YouTubeClientOptionsConstants.SectionName);

        services
            .AddHttpClient(
                YtDlpYouTubeApiConstants.HttpClientName,
                (provider, client) =>
                {
                    var options = provider
                        .GetRequiredService<IOptions<YouTubeClientOptions>>()
                        .Value;
                    client.BaseAddress = new Uri(EnsureTrailingSlash(options.BaseUrl));
                    client.Timeout = options.Timeout;

                    var auth = provider.GetRequiredService<IOptions<ServiceAuthOptions>>().Value;
                    if (auth.IsEnabled)
                    {
                        client.DefaultRequestHeaders.TryAddWithoutValidation(
                            auth.ApiKeyHeaderName,
                            auth.ApiKey
                        );
                    }
                }
            )
            .ConfigurePrimaryHttpMessageHandler(() =>
                new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) }
            );

        services.AddHttpClient<IYouTubeApi, YtDlpYouTubeApi>(
            YtDlpYouTubeApiConstants.HttpClientName
        );
        services.AddHttpClient<IYtDlpMediaApi, YtDlpYouTubeApi>(
            YtDlpYouTubeApiConstants.HttpClientName
        );

        return services;
    }

    private static string EnsureTrailingSlash(string baseUrl) =>
        baseUrl.EndsWith('/') ? baseUrl : string.Concat(baseUrl, '/');
}
