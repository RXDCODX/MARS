using System.Diagnostics.CodeAnalysis;
using MARS.Commands.Application.Services.TekkenFrameData;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace MARS.Commands.Infrastructure.Services.TekkenFrameData;

/// <summary>
/// Необязательный Redis-кеш метаданных и картинок. Сервис работает и без него:
/// ошибки подключения/операций логируются и превращаются в промах кеша.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class RedisTekkenCache(
    IOptions<TekkenRedisOptions> options,
    ILogger<RedisTekkenCache> logger
) : ITekkenRedisCache
{
    private readonly object _gate = new();
    private bool _initialized;
    private ConnectionMultiplexer? _connection;

    /// <summary>
    /// Соединение создаётся один раз. При недоступном Redis Connect не бросает
    /// (AbortOnConnectFail=false), а переподключение идёт фоном; операции на
    /// разорванном соединении превращаются в промах кеша.
    /// </summary>
    private ConnectionMultiplexer? Connection
    {
        get
        {
            if (_initialized)
            {
                return _connection;
            }

            lock (_gate)
            {
                if (_initialized)
                {
                    return _connection;
                }

                _initialized = true;
                var connectionString = options.Value.ConnectionString;

                if (string.IsNullOrWhiteSpace(connectionString))
                {
                    return null;
                }

                try
                {
                    var config = ConfigurationOptions.Parse(connectionString);
                    config.AbortOnConnectFail = false;
                    config.ConnectTimeout = options.Value.OperationTimeoutMs;
                    config.SyncTimeout = options.Value.OperationTimeoutMs;
                    _connection = ConnectionMultiplexer.Connect(config);
                }
                catch (Exception ex)
                {
                    logger.LogDebug(ex, "Redis connection for Tekken cache failed");
                    _connection = null;
                }

                return _connection;
            }
        }
    }

    public async Task<string?> GetStringAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var connection = Connection;
            if (connection is not { IsConnected: true })
            {
                return null;
            }

            var value = await connection
                .GetDatabase()
                .StringGetAsync(key)
                .WaitAsync(cancellationToken);

            return value.IsNullOrEmpty ? null : (string?)value;
        }
        catch (Exception ex) when (IsCacheFailure(ex, cancellationToken))
        {
            logger.LogDebug(ex, "Redis get string failed for {Key}", key);
            return null;
        }
    }

    public async Task SetStringAsync(
        string key,
        string value,
        TimeSpan ttl,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var connection = Connection;
            if (connection is not { IsConnected: true })
            {
                return;
            }

            await connection
                .GetDatabase()
                .StringSetAsync(key, value, ttl)
                .WaitAsync(cancellationToken);
        }
        catch (Exception ex) when (IsCacheFailure(ex, cancellationToken))
        {
            logger.LogDebug(ex, "Redis set string failed for {Key}", key);
        }
    }

    public async Task<byte[]?> GetBytesAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var connection = Connection;
            if (connection is not { IsConnected: true })
            {
                return null;
            }

            var value = await connection
                .GetDatabase()
                .StringGetAsync(key)
                .WaitAsync(cancellationToken);

            return value.IsNullOrEmpty ? null : (byte[]?)value;
        }
        catch (Exception ex) when (IsCacheFailure(ex, cancellationToken))
        {
            logger.LogDebug(ex, "Redis get bytes failed for {Key}", key);
            return null;
        }
    }

    public async Task SetBytesAsync(
        string key,
        byte[] value,
        TimeSpan ttl,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var connection = Connection;
            if (connection is not { IsConnected: true })
            {
                return;
            }

            await connection
                .GetDatabase()
                .StringSetAsync(key, value, ttl)
                .WaitAsync(cancellationToken);
        }
        catch (Exception ex) when (IsCacheFailure(ex, cancellationToken))
        {
            logger.LogDebug(ex, "Redis set bytes failed for {Key}", key);
        }
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var connection = Connection;
            if (connection is not { IsConnected: true })
            {
                return;
            }

            await connection.GetDatabase().KeyDeleteAsync(key).WaitAsync(cancellationToken);
        }
        catch (Exception ex) when (IsCacheFailure(ex, cancellationToken))
        {
            logger.LogDebug(ex, "Redis remove failed for {Key}", key);
        }
    }

    private static bool IsCacheFailure(Exception exception, CancellationToken cancellationToken) =>
        exception is RedisException or TimeoutException
        || !cancellationToken.IsCancellationRequested;
}
