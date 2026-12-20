using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.SoundRequest.Infrastructure.Services.YouTubeCache;

/// <summary>Чтение и запись чанков кеша YouTube в PostgreSQL.</summary>
public sealed class YouTubeCacheRepository(IDbContextFactory<MediaDbContext> dbFactory)
{
    public async Task<IReadOnlyList<YouTubeCacheMediaRecord>> GetAllAsync(
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        return await db
            .YouTubeCacheMedia.AsNoTracking()
            .Select(media => new YouTubeCacheMediaRecord(
                media.VideoId,
                media.Kind,
                media.Container,
                media.FormatId,
                media.TotalBytes,
                media.LastAccessUtc
            ))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<YouTubeCacheMediaRecord>> GetByVideoAsync(
        string videoId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        return await db
            .YouTubeCacheMedia.AsNoTracking()
            .Where(media => media.VideoId == videoId)
            .Select(media => new YouTubeCacheMediaRecord(
                media.VideoId,
                media.Kind,
                media.Container,
                media.FormatId,
                media.TotalBytes,
                media.LastAccessUtc
            ))
            .ToListAsync(cancellationToken);
    }

    public async Task<ChunkedBuffer?> ReadBufferAsync(
        string videoId,
        YouTubeMediaKind kind,
        int chunkSizeBytes,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var chunks = await db
            .YouTubeCacheChunks.AsNoTracking()
            .Where(chunk => chunk.VideoId == videoId && chunk.Kind == kind)
            .OrderBy(chunk => chunk.ChunkIndex)
            .Select(chunk => chunk.Data)
            .ToListAsync(cancellationToken);

        if (chunks.Count == 0)
        {
            return null;
        }

        var buffer = new ChunkedBuffer(chunkSizeBytes);
        foreach (var data in chunks)
        {
            buffer.Append(data);
        }

        buffer.Complete();

        return buffer;
    }

    public Task<IReadOnlyList<string>> SaveAsync(
        string videoId,
        YouTubeMediaKind kind,
        string? container,
        string? formatId,
        string filePath,
        int chunkSizeBytes,
        CancellationToken cancellationToken = default
    ) =>
        SaveAsync(
            videoId,
            kind,
            container,
            formatId,
            filePath,
            chunkSizeBytes,
            long.MaxValue,
            null,
            cancellationToken
        );

    public async Task<IReadOnlyList<string>> SaveAsync(
        string videoId,
        YouTubeMediaKind kind,
        string? container,
        string? formatId,
        string filePath,
        int chunkSizeBytes,
        long dbMaxBytes,
        IReadOnlySet<string>? protectedVideoIds,
        CancellationToken cancellationToken = default
    )
    {
        var newFileSize = new FileInfo(filePath).Length;
        var now = DateTimeOffset.UtcNow;
        var evictedVideoIds = new List<string>();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        await db
            .YouTubeCacheChunks.Where(chunk => chunk.VideoId == videoId && chunk.Kind == kind)
            .ExecuteDeleteAsync(cancellationToken);
        await db
            .YouTubeCacheMedia.Where(media => media.VideoId == videoId && media.Kind == kind)
            .ExecuteDeleteAsync(cancellationToken);

        if (dbMaxBytes > 0 && dbMaxBytes < long.MaxValue)
        {
            var remaining = await db
                .YouTubeCacheMedia.AsNoTracking()
                .Select(media => new
                {
                    media.VideoId,
                    media.TotalBytes,
                    media.LastAccessUtc,
                })
                .ToListAsync(cancellationToken);

            var totalBytes = remaining.Sum(media => media.TotalBytes) + newFileSize;
            if (totalBytes > dbMaxBytes)
            {
                var candidates = remaining
                    .Where(media =>
                        !string.Equals(media.VideoId, videoId, StringComparison.Ordinal)
                        && !(protectedVideoIds?.Contains(media.VideoId) ?? false)
                    )
                    .GroupBy(media => media.VideoId, StringComparer.Ordinal)
                    .Select(group => new
                    {
                        VideoId = group.Key,
                        Bytes = group.Sum(media => media.TotalBytes),
                        LastAccessUtc = group.Max(media => media.LastAccessUtc),
                    })
                    .OrderBy(candidate => candidate.LastAccessUtc)
                    .ThenBy(candidate => candidate.VideoId, StringComparer.Ordinal)
                    .ToList();

                foreach (var candidate in candidates)
                {
                    if (totalBytes <= dbMaxBytes)
                    {
                        break;
                    }

                    await DeleteVideoCoreAsync(db, candidate.VideoId, cancellationToken);
                    totalBytes -= candidate.Bytes;
                    evictedVideoIds.Add(candidate.VideoId);
                }
            }
        }

        // Родительская строка нужна до чанков: FK не допускает вставку чанка
        // без метаданных вида.
        db.YouTubeCacheMedia.Add(
            new YouTubeCacheMedia
            {
                VideoId = videoId,
                Kind = kind,
                Container = container,
                FormatId = formatId,
                TotalBytes = 0,
                UpdatedAtUtc = now,
                LastAccessUtc = now,
            }
        );
        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();

        var totalBytesWritten = 0L;
        var chunkIndex = 0;
        var buffer = new byte[Math.Max(1, chunkSizeBytes)];

        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            useAsync: true
        );

        while (true)
        {
            var read = await stream.ReadAsync(buffer, cancellationToken);
            if (read == 0)
            {
                break;
            }

            totalBytesWritten += read;
            db.YouTubeCacheChunks.Add(
                new YouTubeCacheChunk
                {
                    VideoId = videoId,
                    Kind = kind,
                    ChunkIndex = chunkIndex,
                    Data = buffer[..read],
                }
            );
            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();
            chunkIndex++;
        }

        await db
            .YouTubeCacheMedia.Where(media => media.VideoId == videoId && media.Kind == kind)
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(media => media.TotalBytes, totalBytesWritten)
                        .SetProperty(media => media.UpdatedAtUtc, now)
                        .SetProperty(media => media.LastAccessUtc, now),
                cancellationToken
            );
        await transaction.CommitAsync(cancellationToken);

        return evictedVideoIds;
    }

    public async Task<IReadOnlyList<string>> TrimToLimitAsync(
        long dbMaxBytes,
        IReadOnlySet<string> protectedVideoIds,
        CancellationToken cancellationToken = default
    )
    {
        var evictedVideoIds = new List<string>();
        if (dbMaxBytes <= 0 || dbMaxBytes == long.MaxValue)
        {
            return evictedVideoIds;
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var existingTotal = await db.YouTubeCacheMedia.SumAsync(
            media => (long?)media.TotalBytes,
            cancellationToken
        );
        if (existingTotal is null || existingTotal <= dbMaxBytes)
        {
            return evictedVideoIds;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var rows = await db
            .YouTubeCacheMedia.AsNoTracking()
            .Select(media => new
            {
                media.VideoId,
                media.TotalBytes,
                media.LastAccessUtc,
            })
            .ToListAsync(cancellationToken);

        var totalBytes = rows.Sum(media => media.TotalBytes);
        if (totalBytes > dbMaxBytes)
        {
            var candidates = rows.Where(media => !protectedVideoIds.Contains(media.VideoId))
                .GroupBy(media => media.VideoId, StringComparer.Ordinal)
                .Select(group => new
                {
                    VideoId = group.Key,
                    Bytes = group.Sum(media => media.TotalBytes),
                    LastAccessUtc = group.Max(media => media.LastAccessUtc),
                })
                .OrderBy(candidate => candidate.LastAccessUtc)
                .ThenBy(candidate => candidate.VideoId, StringComparer.Ordinal)
                .ToList();

            foreach (var candidate in candidates)
            {
                if (totalBytes <= dbMaxBytes)
                {
                    break;
                }

                await DeleteVideoCoreAsync(db, candidate.VideoId, cancellationToken);
                totalBytes -= candidate.Bytes;
                evictedVideoIds.Add(candidate.VideoId);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return evictedVideoIds;
    }

    public Task TouchLastAccessAsync(
        string videoId,
        YouTubeMediaKind kind,
        CancellationToken cancellationToken = default
    ) => TouchLastAccessAsync(videoId, cancellationToken);

    public async Task TouchLastAccessAsync(
        string videoId,
        CancellationToken cancellationToken = default
    )
    {
        var now = DateTimeOffset.UtcNow;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db
            .YouTubeCacheMedia.Where(media => media.VideoId == videoId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(media => media.LastAccessUtc, now),
                cancellationToken
            );
    }

    public async Task DeleteVideoAsync(
        string videoId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        await DeleteVideoCoreAsync(db, videoId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task DeleteVideoCoreAsync(
        MediaDbContext db,
        string videoId,
        CancellationToken cancellationToken
    )
    {
        await db
            .YouTubeCacheChunks.Where(chunk => chunk.VideoId == videoId)
            .ExecuteDeleteAsync(cancellationToken);
        await db
            .YouTubeCacheMedia.Where(media => media.VideoId == videoId)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
