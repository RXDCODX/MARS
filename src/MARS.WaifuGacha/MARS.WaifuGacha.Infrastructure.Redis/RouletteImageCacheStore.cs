using System.Security.Cryptography;
using System.Text;
using MARS.WaifuGacha.Application.Caching;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace MARS.WaifuGacha.Infrastructure.Redis;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class RouletteImageCacheStore(
    IOptions<RouletteImageCacheOptions> options,
    ILogger<RouletteImageCacheStore> logger
) : IRouletteImageCacheStore
{
    private const byte Version = 1;

    private readonly RouletteImageCacheOptions _options = options.Value;
    private ConnectionMultiplexer? _connection;
    private readonly object _gate = new();

    private ConnectionMultiplexer Connection
    {
        get
        {
            if (_connection is { IsConnected: true })
            {
                return _connection;
            }

            lock (_gate)
            {
                if (_connection is { IsConnected: true })
                {
                    return _connection;
                }

                var cfg = ConfigurationOptions.Parse(_options.ConnectionString);
                cfg.AbortOnConnectFail = false;
                cfg.ConnectTimeout = _options.OperationTimeoutMs;
                cfg.SyncTimeout = _options.OperationTimeoutMs;
                _connection = ConnectionMultiplexer.Connect(cfg);
                return _connection;
            }
        }
    }

    public async Task<CachedImage?> GetAsync(
        string url,
        CancellationToken cancellationToken = default
    )
    {
        if (!_options.Enabled || string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        try
        {
            var db = Connection.GetDatabase();
            var value = await db.StringGetAsync(Key(url)).WaitAsync(cancellationToken);
            if (value.IsNullOrEmpty)
            {
                return null;
            }

            var bytes = (byte[])value!;
            if (bytes.Length < 3)
            {
                return null;
            }

            var version = bytes[0];
            if (version != Version)
            {
                return null;
            }

            var ctLen = bytes[1];
            if (ctLen == 0 || 2 + ctLen > bytes.Length)
            {
                return null;
            }

            var contentType = Encoding.UTF8.GetString(bytes, 2, ctLen);
            var image = new byte[bytes.Length - 2 - ctLen];
            Buffer.BlockCopy(bytes, 2 + ctLen, image, 0, image.Length);
            return new CachedImage(image, contentType);
        }
        catch (Exception ex)
            when (ex is RedisException or TimeoutException or OperationCanceledException)
        {
            logger.LogDebug(ex, "Redis cache get failed; treating as miss");
            return null;
        }
    }

    public async Task SetAsync(
        string url,
        CachedImage image,
        TimeSpan? ttl = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!_options.Enabled || string.IsNullOrWhiteSpace(url) || image.Bytes.Length == 0)
        {
            return;
        }

        try
        {
            var ctBytes = Encoding.UTF8.GetBytes(image.ContentType);
            if (ctBytes.Length > byte.MaxValue)
            {
                return;
            }

            var payload = new byte[2 + ctBytes.Length + image.Bytes.Length];
            payload[0] = Version;
            payload[1] = (byte)ctBytes.Length;
            Buffer.BlockCopy(ctBytes, 0, payload, 2, ctBytes.Length);
            Buffer.BlockCopy(image.Bytes, 0, payload, 2 + ctBytes.Length, image.Bytes.Length);

            var db = Connection.GetDatabase();
            await db.StringSetAsync(
                    Key(url),
                    payload,
                    ttl ?? _options.ImageCacheTtl,
                    When.NotExists
                )
                .WaitAsync(cancellationToken);
        }
        catch (Exception ex)
            when (ex is RedisException or TimeoutException or OperationCanceledException)
        {
            logger.LogDebug(ex, "Redis cache set failed; ignoring");
        }
    }

    private string Key(string url)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(url));
        return _options.ImageCacheKeyPrefix + Convert.ToHexString(hash).ToLowerInvariant();
    }
}
