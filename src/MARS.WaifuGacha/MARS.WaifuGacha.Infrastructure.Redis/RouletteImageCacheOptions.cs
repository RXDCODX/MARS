using MARS.WaifuGacha.Application.Caching;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace MARS.WaifuGacha.Infrastructure.Redis;

public sealed class RouletteImageCacheOptions
{
    public const string SectionName = "Redis";

    public string ConnectionString { get; set; } = "redis:6379";

    public string ImageCacheKeyPrefix { get; set; } = "waifu:image:";

    public TimeSpan ImageCacheTtl { get; set; } = TimeSpan.FromDays(7);

    public int OperationTimeoutMs { get; set; } = 1000;

    public bool Enabled { get; set; } = true;
}

public static class RouletteImageCacheServiceCollectionExtensions
{
    public static IServiceCollection AddWaifuRouletteImageCache(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.Configure<RouletteImageCacheOptions>(
            configuration.GetSection(RouletteImageCacheOptions.SectionName)
        );
        services.AddSingleton<RouletteImageCacheStore>();
        services.AddSingleton<IRouletteImageCacheStore>(sp =>
            sp.GetRequiredService<RouletteImageCacheStore>()
        );
        return services;
    }
}
