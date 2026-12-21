using MARS.Shared.Constants.Admin;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MARS.Admin.Api.Services;

/// <summary>
/// Регистрация именованного HttpClient для Loki. Таймаут задаётся здесь один
/// раз (<c>Loki:QueryTimeoutSeconds</c>), а не переписывается в сервисе на
/// каждый запрос.
/// </summary>
public static class LokiServiceCollectionExtensions
{
    public static IServiceCollection AddLokiLogQueryClient(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services
            .AddOptions<LokiOptions>()
            .Bind(configuration.GetSection(LokiOptionsConstants.SectionName));

        services.AddHttpClient(
            LokiOptionsConstants.HttpClientName,
            (provider, client) =>
                client.Timeout = provider
                    .GetRequiredService<IOptions<LokiOptions>>()
                    .Value.ResolveQueryTimeout()
        );

        return services;
    }
}
