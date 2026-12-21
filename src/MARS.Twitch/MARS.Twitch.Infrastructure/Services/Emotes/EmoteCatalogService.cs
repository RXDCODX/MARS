using System.Collections.Concurrent;
using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Services.Synthesizer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MARS.Twitch.Infrastructure.Services.Emotes;

internal sealed class EmoteCatalogService(
    IDbContextFactory<TwitchDbContext> dbContextFactory,
    IEnumerable<IEmoteProviderClient> providers,
    IEmoteCatalogCache cache,
    IEmoteImageDownloader imageDownloader,
    ILogger<EmoteCatalogService> logger,
    TimeProvider timeProvider,
    ITokenAvailabilityNotifier? tokenNotifier = null
) : BackgroundService, ISevenTvEmoteService
{
    private readonly IReadOnlyList<IEmoteProviderClient> _providers = providers.ToList();
    private readonly ITokenAvailabilityNotifier? _tokenNotifier = tokenNotifier;
    private readonly Lock _namesLock = new();
    private HashSet<string> _sevenTvNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _syncGate = new(1, 1);

    public bool IsEmote(string word)
    {
        lock (_namesLock)
        {
            return _sevenTvNames.Contains(word);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        void HandleTokenAvailable()
        {
            if (stoppingToken.IsCancellationRequested)
            {
                return;
            }

            logger.LogInformation("Twitch token became available; retrying emote catalog sync");
            _ = SyncDueProvidersSafeAsync(stoppingToken);
        }

        if (_tokenNotifier is not null)
        {
            _tokenNotifier.TokenAvailable += HandleTokenAvailable;
        }

        try
        {
            try
            {
                await HydrateFromDatabaseAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to hydrate emote catalog from database");
            }

            _ = SyncDueProvidersSafeAsync(stoppingToken);

            using var timer = new PeriodicTimer(
                EmoteProviderConstants.RefreshInterval,
                timeProvider
            );
            try
            {
                while (await timer.WaitForNextTickAsync(stoppingToken))
                {
                    await SyncDueProvidersSafeAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                // Shutdown
            }
        }
        finally
        {
            if (_tokenNotifier is not null)
            {
                _tokenNotifier.TokenAvailable -= HandleTokenAvailable;
            }
        }
    }

    internal async Task HydrateFromDatabaseAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db.Emotes.AsNoTracking().ToListAsync(cancellationToken);
        var legacyNames = await db
            .SevenTvEmotes.AsNoTracking()
            .Select(e => e.Name)
            .ToListAsync(cancellationToken);

        var entries = rows.Select(ToCatalogEntry).ToList();
        if (entries.Count > 0)
        {
            await cache.SetCatalogAsync(entries, cancellationToken);
            foreach (var row in rows)
            {
                if (row.ImageBytes.Length > 0)
                {
                    await cache.SetImageAsync(
                        row.Provider,
                        row.Scope,
                        row.EmoteId,
                        row.ImageBytes,
                        row.ContentType,
                        cancellationToken
                    );
                }
            }
        }

        var sevenTvNames = rows.Where(row => row.Provider == EmoteProviderConstants.SevenTv)
            .Select(row => row.Name)
            .ToList();
        if (sevenTvNames.Count == 0)
        {
            sevenTvNames = legacyNames;
        }

        SetSevenTvNames(sevenTvNames);
        if (sevenTvNames.Count > 0)
        {
            await cache.SetSevenTvNamesAsync(sevenTvNames, cancellationToken);
        }

        logger.LogInformation(
            "Hydrated emote catalog from database: {Emotes} emotes, {SevenTv} 7TV names",
            rows.Count,
            sevenTvNames.Count
        );
    }

    internal async Task SyncDueProvidersAsync(CancellationToken cancellationToken)
    {
        await _syncGate.WaitAsync(cancellationToken);
        try
        {
            foreach (var provider in _providers)
            {
                if (await IsProviderFreshAsync(provider.Provider, cancellationToken))
                {
                    continue;
                }

                await SyncProviderAsync(provider, cancellationToken);
            }
        }
        finally
        {
            _syncGate.Release();
        }
    }

    internal async Task<bool> SyncProviderAsync(
        IEmoteProviderClient provider,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var remoteEmotes = await provider.FetchAsync(cancellationToken);
            var now = timeProvider.GetUtcNow().UtcDateTime;

            if (remoteEmotes.Count == 0)
            {
                logger.LogWarning(
                    "Emote provider {Provider} returned no emotes; keeping stored catalog",
                    provider.Provider
                );
                await UpdateProviderStateAsync(
                    provider.Provider,
                    now,
                    "Provider returned no emotes",
                    cancellationToken
                );
                return false;
            }

            await using var readDb = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            var existingRows = await readDb
                .Emotes.AsNoTracking()
                .Where(e => e.Provider == provider.Provider)
                .ToListAsync(cancellationToken);
            var existingByKey = existingRows.ToDictionary(Key, StringComparer.Ordinal);

            var toDownload = remoteEmotes
                .Where(emote =>
                    !existingByKey.TryGetValue(Key(emote), out var existing)
                    || existing.ImageBytes.Length == 0
                    || !IsSameMetadata(existing, emote)
                )
                .ToList();

            var downloads = new ConcurrentDictionary<string, DownloadedEmoteImage?>(
                StringComparer.Ordinal
            );
            await Parallel.ForEachAsync(
                toDownload,
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = 4,
                    CancellationToken = cancellationToken,
                },
                async (emote, token) =>
                {
                    var image = await imageDownloader.DownloadAsync(emote.ImageUrls, token);
                    downloads[Key(emote)] = image;
                    if (image is null)
                    {
                        logger.LogWarning(
                            "Failed to download image for emote {Provider}:{Scope}:{EmoteId}",
                            emote.Provider,
                            emote.Scope,
                            emote.EmoteId
                        );
                    }
                }
            );

            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            var rows = await db
                .Emotes.Where(e => e.Provider == provider.Provider)
                .ToListAsync(cancellationToken);
            var rowsByKey = rows.ToDictionary(Key, StringComparer.Ordinal);
            var remoteKeys = remoteEmotes.Select(Key).ToHashSet(StringComparer.Ordinal);
            var changed = false;
            var cachedImages = new List<(ProviderEmote Emote, DownloadedEmoteImage Image)>();

            foreach (var emote in remoteEmotes)
            {
                var key = Key(emote);
                if (rowsByKey.TryGetValue(key, out var existing))
                {
                    if (existing.ImageBytes.Length > 0 && IsSameMetadata(existing, emote))
                    {
                        continue;
                    }

                    if (downloads.TryGetValue(key, out var image) && image is not null)
                    {
                        ApplyMetadata(existing, emote, image, now);
                        changed = true;
                        cachedImages.Add((emote, image));
                    }

                    continue;
                }

                if (downloads.TryGetValue(key, out var downloaded) && downloaded is not null)
                {
                    var entity = new ChatEmote
                    {
                        Provider = emote.Provider,
                        Scope = emote.Scope,
                        EmoteId = emote.EmoteId,
                        Name = emote.Name,
                        Flags = emote.Flags,
                        Animated = emote.Animated,
                        ZeroWidth = emote.ZeroWidth,
                        Width = emote.Width,
                        Height = emote.Height,
                        ContentType = downloaded.ContentType,
                        ImageBytes = downloaded.Bytes,
                        UpdatedAt = now,
                    };
                    db.Emotes.Add(entity);
                    changed = true;
                    cachedImages.Add((emote, downloaded));
                }
            }

            var removed = rows.Where(row => !remoteKeys.Contains(Key(row))).ToList();
            if (removed.Count > 0)
            {
                db.Emotes.RemoveRange(removed);
                changed = true;
            }

            var state = await db.EmoteProviderStates.FirstOrDefaultAsync(
                e => e.Provider == provider.Provider,
                cancellationToken
            );
            if (state is null)
            {
                state = new EmoteProviderState { Provider = provider.Provider };
                db.EmoteProviderStates.Add(state);
            }

            state.LastAttemptAt = now;
            state.LastSyncedAt = now;
            state.LastError = null;

            var sevenTvNames = new List<string>();
            if (provider.Provider == EmoteProviderConstants.SevenTv)
            {
                sevenTvNames = await ReplaceLegacySevenTvNamesAsync(
                    db,
                    remoteEmotes,
                    now,
                    cancellationToken
                );
            }

            await db.SaveChangesAsync(cancellationToken);

            foreach (var (emote, image) in cachedImages)
            {
                await cache.SetImageAsync(
                    emote.Provider,
                    emote.Scope,
                    emote.EmoteId,
                    image.Bytes,
                    image.ContentType,
                    cancellationToken
                );
            }

            if (provider.Provider == EmoteProviderConstants.SevenTv)
            {
                SetSevenTvNames(sevenTvNames);
                await cache.SetSevenTvNamesAsync(sevenTvNames, cancellationToken);
            }

            await RefreshRedisCatalogAsync(cancellationToken);

            logger.LogInformation(
                "Synced emote provider {Provider}: {Remote} remote, {Changed} changes",
                provider.Provider,
                remoteEmotes.Count,
                changed
            );
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to sync emotes for provider {Provider}", provider.Provider);
            try
            {
                await UpdateProviderStateAsync(
                    provider.Provider,
                    timeProvider.GetUtcNow().UtcDateTime,
                    ex.Message,
                    cancellationToken
                );
            }
            catch (Exception stateException)
            {
                logger.LogError(
                    stateException,
                    "Failed to persist sync error for emote provider {Provider}",
                    provider.Provider
                );
            }

            return false;
        }
    }

    private async Task<bool> IsProviderFreshAsync(
        string provider,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var lastSyncedAt = await db
            .EmoteProviderStates.AsNoTracking()
            .Where(e => e.Provider == provider)
            .Select(e => e.LastSyncedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return lastSyncedAt is not null
            && timeProvider.GetUtcNow().UtcDateTime - lastSyncedAt.Value
                < EmoteProviderConstants.RefreshInterval;
    }

    private async Task UpdateProviderStateAsync(
        string provider,
        DateTime now,
        string? error,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var state = await db.EmoteProviderStates.FirstOrDefaultAsync(
            e => e.Provider == provider,
            cancellationToken
        );
        if (state is null)
        {
            state = new EmoteProviderState { Provider = provider };
            db.EmoteProviderStates.Add(state);
        }

        state.LastAttemptAt = now;
        state.LastError = error is { Length: > 1000 } ? error[..1000] : error;
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task RefreshRedisCatalogAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entries = await db
            .Emotes.AsNoTracking()
            .Select(e => new EmoteCatalogEntry
            {
                Provider = e.Provider,
                Scope = e.Scope,
                EmoteId = e.EmoteId,
                Name = e.Name,
                Flags = e.Flags,
                Animated = e.Animated,
                ZeroWidth = e.ZeroWidth,
                Width = e.Width,
                Height = e.Height,
                ContentType = e.ContentType,
            })
            .ToListAsync(cancellationToken);
        await cache.SetCatalogAsync(entries, cancellationToken);
    }

    private static async Task<List<string>> ReplaceLegacySevenTvNamesAsync(
        TwitchDbContext db,
        IReadOnlyList<ProviderEmote> remoteEmotes,
        DateTime now,
        CancellationToken cancellationToken
    )
    {
        var names = remoteEmotes
            .Select(e => e.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name) && name.Length <= 100)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var existing = await db.SevenTvEmotes.ToListAsync(cancellationToken);
        db.SevenTvEmotes.RemoveRange(existing);
        if (names.Count > 0)
        {
            db.SevenTvEmotes.AddRange(
                names.Select(name => new SevenTvEmote { Name = name, LoadedAt = now })
            );
        }

        return names;
    }

    private void SetSevenTvNames(IEnumerable<string> names)
    {
        lock (_namesLock)
        {
            _sevenTvNames = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
        }
    }

    private async Task SyncDueProvidersSafeAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SyncDueProvidersAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutdown
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Emote catalog sync failed");
        }
    }

    private static EmoteCatalogEntry ToCatalogEntry(ChatEmote emote) =>
        new()
        {
            Provider = emote.Provider,
            Scope = emote.Scope,
            EmoteId = emote.EmoteId,
            Name = emote.Name,
            Flags = emote.Flags,
            Animated = emote.Animated,
            ZeroWidth = emote.ZeroWidth,
            Width = emote.Width,
            Height = emote.Height,
            ContentType = emote.ContentType,
        };

    private static bool IsSameMetadata(ChatEmote existing, ProviderEmote emote) =>
        existing.Name == emote.Name
        && existing.Flags == emote.Flags
        && existing.Animated == emote.Animated
        && existing.ZeroWidth == emote.ZeroWidth
        && existing.Width == emote.Width
        && existing.Height == emote.Height;

    private static void ApplyMetadata(
        ChatEmote target,
        ProviderEmote emote,
        DownloadedEmoteImage image,
        DateTime now
    )
    {
        target.Name = emote.Name;
        target.Flags = emote.Flags;
        target.Animated = emote.Animated;
        target.ZeroWidth = emote.ZeroWidth;
        target.Width = emote.Width;
        target.Height = emote.Height;
        target.ContentType = image.ContentType;
        target.ImageBytes = image.Bytes;
        target.UpdatedAt = now;
    }

    private static string Key(ChatEmote emote) => Key(emote.Scope, emote.EmoteId);

    private static string Key(ProviderEmote emote) => Key(emote.Scope, emote.EmoteId);

    private static string Key(string scope, string emoteId) => $"{scope}:{emoteId}";
}
