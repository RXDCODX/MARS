using MARS.WaifuGacha.Application.Caching;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using static MARS.Shared.Constants.WaifuGacha.RouletteImageCacheOptionsConstants;

namespace MARS.WaifuGacha.Infrastructure.Redis;

public sealed class RouletteImageCacheOptions
{
    public string ConnectionString { get; set; } = "redis:6379";

    public string ImageCacheKeyPrefix { get; set; } = "waifu:image:";

    public TimeSpan ImageCacheTtl { get; set; } = TimeSpan.FromDays(7);

    public int OperationTimeoutMs { get; set; } = 1000;

    public bool Enabled { get; set; } = true;
}
