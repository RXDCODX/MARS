using System.Diagnostics.CodeAnalysis;
using MARS.MediaStorage.Application.YouTubeCache;
using MARS.MediaStorage.Domain.Entities;
using MARS.MediaStorage.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.MediaStorage.Infrastructure.Postgres.YouTubeCache;

[ExcludeFromCodeCoverage]
public sealed class YouTubeMediaCacheRepository(IDbContextFactory<MediaStorageDbContext> factory)
    : IYouTubeMediaCacheRepository
{
    private const int MaxUpdateAttempts = 3;

    private static readonly YouTubeMediaCacheStatus[] ResetStatuses =
    [
        YouTubeMediaCacheStatus.Ready,
        YouTubeMediaCacheStatus.Queued,
        YouTubeMediaCacheStatus.Downloading,
    ];

    public async Task<YouTubeMediaCacheEntry?> GetAsync(
        string videoId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);

        return await db.YouTubeMediaCacheEntries.FirstOrDefaultAsync(
            entry => entry.VideoId == videoId,
            cancellationToken
        );
    }

    public async Task AddAsync(
        YouTubeMediaCacheEntry entry,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.YouTubeMediaCacheEntries.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(
        YouTubeMediaCacheEntry entry,
        CancellationToken cancellationToken = default
    )
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var db = await factory.CreateDbContextAsync(cancellationToken);

            if (attempt == 1)
            {
                db.YouTubeMediaCacheEntries.Update(entry);
            }
            else
            {
                var current = await db.YouTubeMediaCacheEntries.FirstOrDefaultAsync(
                    candidate => candidate.VideoId == entry.VideoId,
                    cancellationToken
                );

                if (current is null)
                {
                    // Запись исчезла между чтением и записью: вставляем снимок.
                    db.YouTubeMediaCacheEntries.Add(entry);
                }
                else
                {
                    MergeInto(current, entry);
                    db.YouTubeMediaCacheEntries.Update(current);
                }
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxUpdateAttempts)
            {
                // Строку обновил Ensure или другой воркер. Перечитываем и
                // сливаем состояние, а не затираем его устаревшим снимком.
            }
        }
    }

    /// <summary>
    /// Сливает устаревший снимок в актуальную строку: прогресс статусов и
    /// метаданные не теряются, а более продвинутое состояние остаётся.
    /// </summary>
    private static void MergeInto(YouTubeMediaCacheEntry target, YouTubeMediaCacheEntry source)
    {
        target.Url = PreferText(source.Url, target.Url);
        target.Title = PreferText(source.Title, target.Title);
        target.Author = source.Author ?? target.Author;
        target.ArtworkUrl = source.ArtworkUrl ?? target.ArtworkUrl;

        if (source.DurationSeconds > 0)
        {
            target.DurationSeconds = source.DurationSeconds;
        }

        target.AudioStatus = PreferStatus(target.AudioStatus, source.AudioStatus);
        target.VideoStatus = PreferStatus(target.VideoStatus, source.VideoStatus);

        target.AudioBytes = Math.Max(target.AudioBytes, source.AudioBytes);
        target.VideoBytes = Math.Max(target.VideoBytes, source.VideoBytes);
        target.AudioFormatId = source.AudioFormatId ?? target.AudioFormatId;
        target.VideoFormatId = source.VideoFormatId ?? target.VideoFormatId;
        target.AudioContainer = source.AudioContainer ?? target.AudioContainer;
        target.VideoContainer = source.VideoContainer ?? target.VideoContainer;
        target.AttemptCount = Math.Max(target.AttemptCount, source.AttemptCount);

        if (
            target.AudioStatus == YouTubeMediaCacheStatus.Failed
            || target.VideoStatus == YouTubeMediaCacheStatus.Failed
        )
        {
            target.FailureReason = source.FailureReason ?? target.FailureReason;
        }
        else
        {
            target.FailureReason = null;
        }

        if (source.LastAccessUtc > target.LastAccessUtc)
        {
            target.LastAccessUtc = source.LastAccessUtc;
        }

        if (source.UpdatedAtUtc > target.UpdatedAtUtc)
        {
            target.UpdatedAtUtc = source.UpdatedAtUtc;
        }

        // Возвращаем слияние вызывающему: следующий UpdateAsync не должен
        // снова стартовать с устаревшего снимка.
        source.Url = target.Url;
        source.Title = target.Title;
        source.Author = target.Author;
        source.ArtworkUrl = target.ArtworkUrl;
        source.DurationSeconds = target.DurationSeconds;
        source.AudioStatus = target.AudioStatus;
        source.VideoStatus = target.VideoStatus;
        source.AudioBytes = target.AudioBytes;
        source.VideoBytes = target.VideoBytes;
        source.AudioFormatId = target.AudioFormatId;
        source.VideoFormatId = target.VideoFormatId;
        source.AudioContainer = target.AudioContainer;
        source.VideoContainer = target.VideoContainer;
        source.AttemptCount = target.AttemptCount;
        source.FailureReason = target.FailureReason;
        source.LastAccessUtc = target.LastAccessUtc;
        source.UpdatedAtUtc = target.UpdatedAtUtc;
        source.Xmin = target.Xmin;
    }

    private static string PreferText(string? source, string target) =>
        string.IsNullOrWhiteSpace(source) ? target : source;

    private static YouTubeMediaCacheStatus PreferStatus(
        YouTubeMediaCacheStatus current,
        YouTubeMediaCacheStatus incoming
    ) => Rank(incoming) > Rank(current) ? incoming : current;

    /// <summary>
    /// Ready терминальнее Failed: готовый файл не должен откатываться из-за
    /// запоздавшего отказа другого вида. Failed выше незавершённых статусов,
    /// чтобы причина отказа не терялась.
    /// </summary>
    private static int Rank(YouTubeMediaCacheStatus status) =>
        status switch
        {
            YouTubeMediaCacheStatus.Ready => 4,
            YouTubeMediaCacheStatus.Failed => 3,
            YouTubeMediaCacheStatus.Downloading => 2,
            YouTubeMediaCacheStatus.Queued => 1,
            _ => 0,
        };

    public async Task<int> ResetToEvictedAsync(
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);

        var entries = await db
            .YouTubeMediaCacheEntries.Where(entry =>
                ResetStatuses.Contains(entry.AudioStatus)
                || ResetStatuses.Contains(entry.VideoStatus)
            )
            .ToListAsync(cancellationToken);

        foreach (var entry in entries)
        {
            if (ResetStatuses.Contains(entry.AudioStatus))
            {
                entry.AudioStatus = YouTubeMediaCacheStatus.Evicted;
                entry.AudioBytes = 0;
            }

            if (ResetStatuses.Contains(entry.VideoStatus))
            {
                entry.VideoStatus = YouTubeMediaCacheStatus.Evicted;
                entry.VideoBytes = 0;
            }

            entry.FailureReason = null;
            entry.UpdatedAtUtc = nowUtc;
        }

        await db.SaveChangesAsync(cancellationToken);

        return entries.Count;
    }
}
