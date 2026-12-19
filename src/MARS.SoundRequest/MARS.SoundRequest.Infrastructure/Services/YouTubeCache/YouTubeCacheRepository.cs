using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.SoundRequest.Infrastructure.Services.YouTubeCache;

/// <summary>Метаданные одного вида медиа в таблице кеша.</summary>
public sealed record YouTubeCacheMediaRecord(
    string VideoId,
    YouTubeMediaKind Kind,
    string? Container,
    string? FormatId,
    long TotalBytes
);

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
                media.TotalBytes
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
                media.TotalBytes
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

    public async Task SaveAsync(
        string videoId,
        YouTubeMediaKind kind,
        string? container,
        string? formatId,
        string filePath,
        int chunkSizeBytes,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        await db
            .YouTubeCacheChunks.Where(chunk => chunk.VideoId == videoId && chunk.Kind == kind)
            .ExecuteDeleteAsync(cancellationToken);
        await db
            .YouTubeCacheMedia.Where(media => media.VideoId == videoId && media.Kind == kind)
            .ExecuteDeleteAsync(cancellationToken);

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
                UpdatedAtUtc = DateTimeOffset.UtcNow,
            }
        );
        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();

        var totalBytes = 0L;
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

            totalBytes += read;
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
                        .SetProperty(media => media.TotalBytes, totalBytes)
                        .SetProperty(media => media.UpdatedAtUtc, DateTimeOffset.UtcNow),
                cancellationToken
            );
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task DeleteVideoAsync(
        string videoId,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        await db
            .YouTubeCacheChunks.Where(chunk => chunk.VideoId == videoId)
            .ExecuteDeleteAsync(cancellationToken);
        await db
            .YouTubeCacheMedia.Where(media => media.VideoId == videoId)
            .ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
