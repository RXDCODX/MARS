using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SevenTV;
using StackExchange.Redis;

namespace MARS.Twitch.Infrastructure.Services.Synthesizer;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class SevenTvEmoteService(
    IDbContextFactory<TwitchDbContext> dbContextFactory,
    ILogger<SevenTvEmoteService> logger,
    IConfiguration? configuration = null,
    SevenTVClient? sevenTvClient = null
) : BackgroundService, ISevenTvEmoteService
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(10);

    internal readonly SevenTVClient SevenTvClient = sevenTvClient ?? new SevenTVClient();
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
        try
        {
            await LoadFromDatabaseAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("7TV emote service cancelled during initial load");
            return;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load 7TV emotes from database on startup");
        }

        using var timer = new PeriodicTimer(RefreshInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RefreshEmotesAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Shutdown
        }
    }

    private async Task LoadFromDatabaseAsync(CancellationToken ct)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(ct);
        var names = await db.SevenTvEmotes.AsNoTracking().Select(e => e.Name).ToListAsync(ct);

        if (names.Count > 0)
        {
            lock (_emotesLock)
            {
                _emoteNames = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
            }

            logger.LogInformation("Loaded {Count} 7TV emotes from database", names.Count);
        }
        else
        {
            await RefreshEmotesAsync(ct);
        }
    }

    private async Task RefreshEmotesAsync(CancellationToken ct)
    {
        try
        {
            var fetchedEmotes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var sevenTvUser = await SevenTvClient.rest.GetUser(TwitchConstants.SevenTvUserId);

            if (sevenTvUser is { emote_sets: { Length: > 0 } })
            {
                foreach (var emoteSet in sevenTvUser.emote_sets)
                {
                    if (emoteSet is { id: not null })
                    {
                        var emoteSetEmojis = await SevenTvClient.rest.GetEmoteSet(emoteSet.id);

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
                var now = DateTime.Now;
                var emoteEntities = fetchedEmotes
                    .Select(name => new SevenTvEmote { Name = name, LoadedAt = now })
                    .ToList();

                await using var db = await dbContextFactory.CreateDbContextAsync(ct);

                await db.SevenTvEmotes.ExecuteDeleteAsync(ct);
                db.SevenTvEmotes.AddRange(emoteEntities);
                await db.SaveChangesAsync(ct);

                lock (_emotesLock)
                {
                    _emoteNames = fetchedEmotes;
                }

                await PublishToRedisAsync(fetchedEmotes, ct);

                logger.LogInformation(
                    "Refreshed 7TV emotes: {Count} emotes loaded from API",
                    fetchedEmotes.Count
                );
            }
            else
            {
                logger.LogWarning(
                    "7TV emote list is empty for user {SevenTvUserId}. TTS emote filtering is disabled.",
                    TwitchConstants.SevenTvUserId
                );
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to refresh 7TV emotes. Will retry on next timer tick.");
        }
    }

    private async Task PublishToRedisAsync(HashSet<string> emotes, CancellationToken ct)
    {
        var redis = RedisConnection;
        if (redis is null)
        {
            return;
        }

        try
        {
            var db = redis.GetDatabase();
            const string key = "sevenTv:emotes";
            await db.KeyDeleteAsync(key).WaitAsync(ct);
            if (emotes.Count > 0)
            {
                var values = emotes.Select(e => (RedisValue)e).ToArray();
                await db.SetAddAsync(key, values).WaitAsync(ct);
            }

            await redis
                .GetSubscriber()
                .PublishAsync(RedisChannel.Literal("sevenTv:emotes:updated"), "refreshed")
                .WaitAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to publish 7TV emotes to Redis");
        }
    }
}
