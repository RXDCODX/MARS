using MARS.SoundRequest.Infrastructure.Services.YouTubeCache;
using MARS.SoundRequest.Tests.Grpc;
using Microsoft.EntityFrameworkCore;
using AudioKind = MARS.SoundRequest.Domain.Entities.YouTubeMediaKind;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>Чанки кеша YouTube пишутся и читаются через PostgreSQL построчно.</summary>
public sealed class YouTubeCacheRepositoryTests : IDisposable
{
    private readonly TestDbContextFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task SaveReadAndDeleteMediaChunks()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var repository = new YouTubeCacheRepository(_factory);
        var tempFile = Path.GetTempFileName();
        var bytes = "0123456789"u8.ToArray();
        await File.WriteAllBytesAsync(tempFile, bytes, cancellationToken);

        try
        {
            await repository.SaveAsync(
                "video-1",
                AudioKind.Audio,
                "m4a",
                "140",
                tempFile,
                chunkSizeBytes: 4,
                cancellationToken
            );

            var records = await repository.GetByVideoAsync("video-1", cancellationToken);
            var record = Assert.Single(records);
            Assert.Equal(AudioKind.Audio, record.Kind);
            Assert.Equal("m4a", record.Container);
            Assert.Equal("140", record.FormatId);
            Assert.Equal(bytes.Length, record.TotalBytes);

            await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
            {
                var chunkCount = await db
                    .YouTubeCacheChunks.Where(chunk => chunk.VideoId == "video-1")
                    .CountAsync(cancellationToken);
                Assert.Equal(3, chunkCount);
            }

            var buffer = await repository.ReadBufferAsync(
                "video-1",
                AudioKind.Audio,
                chunkSizeBytes: 4,
                cancellationToken
            );
            Assert.NotNull(buffer);
            await using var stream = new Application.YouTubeCache.ChunkedBufferStream(buffer);
            using var reader = new MemoryStream();
            await stream.CopyToAsync(reader, cancellationToken);
            Assert.Equal(bytes, reader.ToArray());

            await repository.DeleteVideoAsync("video-1", cancellationToken);
            Assert.Empty(await repository.GetByVideoAsync("video-1", cancellationToken));
            Assert.Null(
                await repository.ReadBufferAsync(
                    "video-1",
                    AudioKind.Audio,
                    chunkSizeBytes: 4,
                    cancellationToken
                )
            );
        }
        finally
        {
            File.Delete(tempFile);
        }
    }
}
