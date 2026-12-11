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
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.YouTubeMediaCacheEntries.Update(entry);
        await db.SaveChangesAsync(cancellationToken);
    }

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
