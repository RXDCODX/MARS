using System.Text;
using System.Text.Json;
using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Application.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace MARS.Twitch.Infrastructure.Services.Emotes;

internal sealed class RedisEmoteCatalogCache(
    IConfiguration configuration,
    ILogger<RedisEmoteCatalogCache> logger
) : IEmoteCatalogCache
{
    private const byte Version = 1;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private ConnectionMultiplexer? _redis;
    private readonly object _redisGate = new();

    private ConnectionMultiplexer? RedisConnection
    {
        get
        {
            var connectionString = configuration["Redis:ConnectionString"];
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return null;
            }

            if (_redis is { IsConnected: true })
            {
                return _redis;
            }

            lock (_redisGate)
            {
                if (_redis is { IsConnected: true })
                {
                    return _redis;
                }

                try
                {
                    var cfg = ConfigurationOptions.Parse(connectionString);
                    cfg.AbortOnConnectFail = false;
                    cfg.ConnectTimeout = 2000;
                    cfg.SyncTimeout = 2000;
                    _redis = ConnectionMultiplexer.Connect(cfg);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to connect to Redis for emote cache");
                    _redis = null;
                }

                return _redis;
            }
        }
    }

    public async Task<IReadOnlyList<EmoteCatalogEntry>?> GetCatalogAsync(
        CancellationToken cancellationToken
    )
    {
        var redis = RedisConnection;
        if (redis is null)
        {
            return null;
        }

        try
        {
            var value = await redis
                .GetDatabase()
                .StringGetAsync(EmoteCatalogRedisKeys.Catalog)
                .WaitAsync(cancellationToken);
            if (value.IsNullOrEmpty)
            {
                return null;
            }

            return JsonSerializer.Deserialize<List<EmoteCatalogEntry>>(
                value.ToString(),
                JsonOptions
            );
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException or JsonException)
        {
            logger.LogDebug(ex, "Emote catalog Redis get failed; treating as miss");
            return null;
        }
    }

    public async Task SetCatalogAsync(
        IReadOnlyList<EmoteCatalogEntry> entries,
        CancellationToken cancellationToken
    )
    {
        var redis = RedisConnection;
        if (redis is null)
        {
            return;
        }

        try
        {
            var json = JsonSerializer.Serialize(entries, JsonOptions);
            await redis
                .GetDatabase()
                .StringSetAsync(EmoteCatalogRedisKeys.Catalog, json)
                .WaitAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogDebug(ex, "Emote catalog Redis set failed; ignoring");
        }
    }

    public async Task<(byte[] Bytes, string ContentType)?> GetImageAsync(
        string provider,
        string scope,
        string emoteId,
        CancellationToken cancellationToken
    )
    {
        var redis = RedisConnection;
        if (redis is null)
        {
            return null;
        }

        try
        {
            var value = await redis
                .GetDatabase()
                .StringGetAsync(ImageKey(provider, scope, emoteId))
                .WaitAsync(cancellationToken);
            if (value.IsNullOrEmpty)
            {
                return null;
            }

            var payload = (byte[])value!;
            if (payload.Length < 3 || payload[0] != Version)
            {
                return null;
            }

            var contentTypeLength = payload[1];
            if (contentTypeLength == 0 || 2 + contentTypeLength > payload.Length)
            {
                return null;
            }

            var contentType = Encoding.UTF8.GetString(payload, 2, contentTypeLength);
            var bytes = new byte[payload.Length - 2 - contentTypeLength];
            Buffer.BlockCopy(payload, 2 + contentTypeLength, bytes, 0, bytes.Length);
            return (bytes, contentType);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogDebug(ex, "Emote image Redis get failed; treating as miss");
            return null;
        }
    }

    public async Task SetImageAsync(
        string provider,
        string scope,
        string emoteId,
        byte[] bytes,
        string contentType,
        CancellationToken cancellationToken
    )
    {
        var redis = RedisConnection;
        if (redis is null || bytes.Length == 0)
        {
            return;
        }

        try
        {
            var contentTypeBytes = Encoding.UTF8.GetBytes(contentType);
            if (contentTypeBytes.Length > byte.MaxValue)
            {
                return;
            }

            var payload = new byte[2 + contentTypeBytes.Length + bytes.Length];
            payload[0] = Version;
            payload[1] = (byte)contentTypeBytes.Length;
            Buffer.BlockCopy(contentTypeBytes, 0, payload, 2, contentTypeBytes.Length);
            Buffer.BlockCopy(bytes, 0, payload, 2 + contentTypeBytes.Length, bytes.Length);

            await redis
                .GetDatabase()
                .StringSetAsync(ImageKey(provider, scope, emoteId), payload)
                .WaitAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogDebug(ex, "Emote image Redis set failed; ignoring");
        }
    }

    public async Task SetSevenTvNamesAsync(
        IReadOnlyCollection<string> names,
        CancellationToken cancellationToken
    )
    {
        var redis = RedisConnection;
        if (redis is null)
        {
            return;
        }

        try
        {
            var database = redis.GetDatabase();
            await database
                .KeyDeleteAsync(EmoteCatalogRedisKeys.SevenTvNames)
                .WaitAsync(cancellationToken);

            if (names.Count > 0)
            {
                var values = names.Select(name => (RedisValue)name).ToArray();
                await database
                    .SetAddAsync(EmoteCatalogRedisKeys.SevenTvNames, values)
                    .WaitAsync(cancellationToken);
            }

            await redis
                .GetSubscriber()
                .PublishAsync(
                    RedisChannel.Literal(EmoteCatalogRedisKeys.SevenTvUpdatedChannel),
                    "refreshed"
                )
                .WaitAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogWarning(ex, "Failed to publish 7TV emotes to Redis");
        }
    }

    private static string ImageKey(string provider, string scope, string emoteId) =>
        $"{EmoteCatalogRedisKeys.ImagePrefix}{provider}:{scope}:{emoteId}";
}
