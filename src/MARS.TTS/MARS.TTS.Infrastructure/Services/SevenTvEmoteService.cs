using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MARS.Platform.Infrastructure.Grpc;
using MARS.TTS.Application.Ports;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SevenTV;
using StackExchange.Redis;

namespace MARS.TTS.Infrastructure.Services;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class SevenTvEmoteService(
    ILogger<SevenTvEmoteService> logger,
    IConfiguration? configuration = null,
    IMarsGrpcClient? grpcClient = null,
    SevenTVClient? sevenTvClient = null
) : BackgroundService, ISevenTvEmoteService
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(2);

    private const string SevenTvUserId = "01G9FVE50G00022RD2T09E7QXC";

    internal readonly SevenTVClient _sevenTvClient = sevenTvClient ?? new();
    private readonly Lock _emotesLock = new();

    private HashSet<string> _emoteNames = new(StringComparer.OrdinalIgnoreCase);

    private ConnectionMultiplexer? _redis;
    private readonly object _redisGate = new();

    public bool IsEmote(string word)
    {
        lock (_emotesLock)
        {
            return _emoteNames.Contains(word);
        }
    }

    private ConnectionMultiplexer? RedisConnection
    {
        get
        {
            var connectionString = configuration?["Redis:ConnectionString"];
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
                    cfg.ConnectTimeout = 5000;
                    cfg.SyncTimeout = 5000;
                    _redis = ConnectionMultiplexer.Connect(cfg);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to connect to Redis for 7TV emote cache");
                    _redis = null;
                }

                return _redis;
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await LoadEmotesAsync(stoppingToken);

        var redis = RedisConnection;
        if (redis is not null)
        {
            try
            {
                var subscriber = redis.GetSubscriber();
                await subscriber.SubscribeAsync(
                    RedisChannel.Literal("sevenTv:emotes:updated"),
                    (_, _) => _ = LoadFromRedisAsync(stoppingToken)
                );
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to subscribe to 7TV emote updates");
            }
        }

        using var timer = new PeriodicTimer(RefreshInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await LoadEmotesAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Shutdown
        }
    }

    private async Task LoadEmotesAsync(CancellationToken ct)
    {
        // 1. Redis
        if (await LoadFromRedisAsync(ct))
        {
            return;
        }

        // 2. gRPC Twitch fallback
        if (grpcClient is not null)
        {
            try
            {
                var names = await grpcClient.Twitch.GetSevenTvEmotesAsync(ct);
                if (names.Count > 0)
                {
                    SetEmotes(new HashSet<string>(names, StringComparer.OrdinalIgnoreCase));
                    logger.LogInformation(
                        "Loaded {Count} 7TV emotes from Twitch gRPC",
                        names.Count
                    );
                    return;
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to load 7TV emotes from Twitch gRPC");
            }
        }

        // 3. Direct fetch (last resort)
        await DirectFetchAsync(ct);
    }

    private async Task<bool> LoadFromRedisAsync(CancellationToken ct)
    {
        var redis = RedisConnection;
        if (redis is null)
        {
            return false;
        }

        try
        {
            var db = redis.GetDatabase();
            var values = await db.SetMembersAsync("sevenTv:emotes").WaitAsync(ct);
            if (values.Length == 0)
            {
                return false;
            }

            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var v in values)
            {
                if (!v.IsNullOrEmpty)
                {
                    set.Add(v.ToString());
                }
            }

            if (set.Count == 0)
            {
                return false;
            }

            SetEmotes(set);
            logger.LogInformation("Loaded {Count} 7TV emotes from Redis", set.Count);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to load 7TV emotes from Redis");
            return false;
        }
    }

    private void SetEmotes(HashSet<string> emotes)
    {
        lock (_emotesLock)
        {
            _emoteNames = emotes;
        }
    }

    private async Task DirectFetchAsync(CancellationToken ct)
    {
        try
        {
            var fetchedEmotes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var sevenTvUser = await _sevenTvClient.rest.GetUser(SevenTvUserId);

            if (sevenTvUser is { emote_sets: { Length: > 0 } })
            {
                foreach (var emoteSet in sevenTvUser.emote_sets)
                {
                    if (emoteSet is { id: not null })
                    {
                        var emoteSetEmojis = await _sevenTvClient.rest.GetEmoteSet(emoteSet.id);

                        if (emoteSetEmojis is { emotes: { Length: > 0 } })
                        {
                            foreach (var emote in emoteSetEmojis.emotes)
                            {
                                if (emote is { name: not null })
                                {
                                    fetchedEmotes.Add(emote.name);
                                }
                            }
                        }
                    }
                }
            }

            if (fetchedEmotes.Count > 0)
            {
                SetEmotes(fetchedEmotes);
                logger.LogInformation(
                    "Refreshed 7TV emotes: {Count} emotes loaded from API (direct)",
                    fetchedEmotes.Count
                );
            }
            else
            {
                logger.LogWarning(
                    "7TV emote list is empty for user {SevenTvUserId}. TTS emote filtering is disabled.",
                    SevenTvUserId
                );
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to refresh 7TV emotes. Will retry on next timer tick.");
        }
    }
}
