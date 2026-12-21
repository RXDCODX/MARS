using MARS.Shared.Constants.WaifuGacha;
using MARS.WaifuGacha.Application.Caching;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace MARS.WaifuGacha.Infrastructure.Redis;

public static class RouletteImageCacheServiceCollectionExtensions
{
    public static IServiceCollection AddWaifuRouletteImageCache(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.Configure<RouletteImageCacheOptions>(
            configuration.GetSection(RouletteImageCacheOptionsConstants.SectionName)
        );
        services.AddSingleton<RouletteImageCacheStore>();
        services.AddSingleton<IRouletteImageCacheStore>(sp =>
            sp.GetRequiredService<RouletteImageCacheStore>()
        );
        return services;
    }
}
