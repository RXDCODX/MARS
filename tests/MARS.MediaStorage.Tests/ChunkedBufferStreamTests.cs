using MARS.MediaStorage.Application.YouTubeCache;

namespace MARS.MediaStorage.Tests;

public sealed class ChunkedBufferStreamTests
{
    [Fact]
    public void AppendAcrossChunksKeepsOrder()
    {
        var buffer = new ChunkedBuffer(chunkSizeBytes: 4);

        buffer.Append("abcdef"u8);
        buffer.Append("ghij"u8);
        buffer.Complete();

        Assert.Equal(10, buffer.Length);
        using var stream = new ChunkedBufferStream(buffer);
        var data = ReadAll(stream);

        Assert.Equal("abcdefghij"u8.ToArray(), data);
    }

    [Fact]
    public void ReadReturnsPartialDataAndAdvancesPosition()
    {
        var buffer = CreateBuffer(5, "0123456789");
        using var stream = new ChunkedBufferStream(buffer);
        var target = new byte[3];

        var read = stream.Read(target, 0, target.Length);

        Assert.Equal(3, read);
        Assert.Equal("012"u8.ToArray(), target);
        Assert.Equal(3, stream.Position);
    }

    [Fact]
    public void SeekSupportsBeginCurrentAndEnd()
    {
        var buffer = CreateBuffer(4, "0123456789");
        using var stream = new ChunkedBufferStream(buffer);

        Assert.Equal(2, stream.Seek(2, SeekOrigin.Begin));
        Assert.Equal(5, stream.Seek(3, SeekOrigin.Current));
        Assert.Equal(8, stream.Seek(-2, SeekOrigin.End));
        Assert.Equal(8, stream.Position);
    }

    [Fact]
    public void ReadFromLargeOffsetWorksAcrossChunkBoundary()
    {
        var buffer = CreateBuffer(4, "0123456789");
        using var stream = new ChunkedBufferStream(buffer);
        stream.Seek(8, SeekOrigin.Begin);
        var target = new byte[10];

        var read = stream.Read(target, 0, target.Length);

        Assert.Equal(2, read);
        Assert.Equal("89"u8.ToArray(), target[..2]);
    }

    [Fact]
    public async Task ReadAsyncReadsFromCurrentPosition()
    {
        var buffer = CreateBuffer(3, "abcdef");
        using var stream = new ChunkedBufferStream(buffer);
        stream.Seek(1, SeekOrigin.Begin);

        var target = new byte[4];
        var read = await stream.ReadAsync(target.AsMemory(), TestContext.Current.CancellationToken);

        Assert.Equal(4, read);
        Assert.Equal("bcde"u8.ToArray(), target);
    }

    [Fact]
    public void PositionSetterSeeksFromStart()
    {
        var buffer = CreateBuffer(4, "0123456789");
        using var stream = new ChunkedBufferStream(buffer);

        stream.Position = 3;

        Assert.Equal(3, stream.Position);
        var target = new byte[2];
        Assert.Equal(2, stream.Read(target, 0, target.Length));
        Assert.Equal("34"u8.ToArray(), target);
    }

    [Fact]
    public async Task ReadAsyncByteArrayOverloadReadsFromPosition()
    {
        var buffer = CreateBuffer(3, "abcdef");
        using var stream = new ChunkedBufferStream(buffer);
        stream.Position = 1;

        var target = new byte[4];
        var read = await stream.ReadAsync(
            target,
            0,
            target.Length,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(4, read);
        Assert.Equal("bcde"u8.ToArray(), target);
    }

    [Fact]
    public void FlushDoesNothing()
    {
        var buffer = CreateBuffer(4, "0123");
        using var stream = new ChunkedBufferStream(buffer);

        stream.Flush();

        Assert.Equal(0, stream.Position);
        Assert.True(stream.CanRead);
    }

    [Fact]
    public void ChunkCountReflectsAppendedChunks()
    {
        var buffer = new ChunkedBuffer(chunkSizeBytes: 4);
        buffer.Append("abcdef"u8);

        Assert.Equal(2, buffer.ChunkCount);

        buffer.Complete();
    }

    [Fact]
    public void CompleteRejectsFurtherAppends()
    {
        var buffer = new ChunkedBuffer(chunkSizeBytes: 4);
        buffer.Append("ab"u8);
        buffer.Complete();

        Assert.Throws<InvalidOperationException>(() => buffer.Append("cd"u8));
    }

    [Fact]
    public void SeekBeforeStartThrows()
    {
        var buffer = CreateBuffer(4, "0123");
        using var stream = new ChunkedBufferStream(buffer);

        Assert.Throws<IOException>(() => stream.Seek(-1, SeekOrigin.Begin));
    }

    [Fact]
    public void WriteAndSetLengthAreNotSupported()
    {
        var buffer = CreateBuffer(4, "0123");
        using var stream = new ChunkedBufferStream(buffer);

        Assert.False(stream.CanWrite);
        Assert.Throws<NotSupportedException>(() => stream.Write([1], 0, 1));
        Assert.Throws<NotSupportedException>(() => stream.SetLength(0));
    }

    private static ChunkedBuffer CreateBuffer(int chunkSize, string content)
    {
        var buffer = new ChunkedBuffer(chunkSize);
        buffer.Append(System.Text.Encoding.ASCII.GetBytes(content));
        buffer.Complete();
        return buffer;
    }

    private static byte[] ReadAll(Stream stream)
    {
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
