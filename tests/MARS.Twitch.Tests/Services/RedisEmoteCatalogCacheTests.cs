using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Infrastructure.Services.Emotes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using StackExchange.Redis;
using Testcontainers.Redis;

namespace MARS.Twitch.Tests.Services;

public class RedisEmoteCatalogCacheTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RoundTripsCatalogImagesAndSevenTvNames()
    {
        var container = new RedisBuilder("redis:7-alpine").Build();
        await container.StartAsync(Token);
        try
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Redis:ConnectionString"] = container.GetConnectionString(),
                    }
                )
                .Build();
            var cache = new RedisEmoteCatalogCache(
                configuration,
                NullLogger<RedisEmoteCatalogCache>.Instance
            );

            await cache.SetCatalogAsync(
                [
                    new EmoteCatalogEntry
                    {
                        Provider = EmoteProviderConstants.SevenTv,
                        Scope = EmoteProviderConstants.ChannelScope,
                        EmoteId = "e1",
                        Name = "pepeLaugh",
                        ContentType = "image/webp",
                    },
                ],
                Token
            );
            var catalog = await cache.GetCatalogAsync(Token);
            Assert.NotNull(catalog);
            Assert.Equal("pepeLaugh", Assert.Single(catalog).Name);

            await cache.SetImageAsync("7tv", "channel", "e1", [1, 2, 3], "image/webp", Token);
            var image = await cache.GetImageAsync("7tv", "channel", "e1", Token);
            Assert.NotNull(image);
            Assert.Equal([1, 2, 3], image.Value.Bytes);
            Assert.Equal("image/webp", image.Value.ContentType);

            await cache.SetSevenTvNamesAsync(["pepeLaugh", "PogChamp"], Token);
            using var redis = ConnectionMultiplexer.Connect(container.GetConnectionString());
            var members = await redis.GetDatabase().SetMembersAsync("sevenTv:emotes");
            Assert.Equal(
                ["PogChamp", "pepeLaugh"],
                members.Select(m => m.ToString()).OrderBy(value => value, StringComparer.Ordinal)
            );
        }
        finally
        {
            await container.DisposeAsync();
        }
    }
}
