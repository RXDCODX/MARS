namespace MARS.MediaStorage.Application.YouTubeCache;

/// <summary>
/// Поток только для чтения поверх <see cref="ChunkedBuffer"/>.
/// </summary>
/// <remarks>
/// Поток не копирует буфер: чтение идёт прямо из чанков, а <see cref="Seek"/>
/// позволяет MVC отдать Range без промежуточного массива на весь файл. Каждый
/// запрос создаёт собственный поток, поэтому позиции независимы.
/// </remarks>
public sealed class ChunkedBufferStream : Stream
{
    private readonly ChunkedBuffer _buffer;
    private long _position;
    private bool _disposed;

    public ChunkedBufferStream(ChunkedBuffer buffer)
    {
        _buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));
    }

    public override bool CanRead => !_disposed;

    public override bool CanSeek => !_disposed;

    public override bool CanWrite => false;

    public override long Length => _buffer.Length;

    public override long Position
    {
        get => _position;
        set => Seek(value, SeekOrigin.Begin);
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        ThrowIfDisposed();

        if (buffer.Length == 0)
        {
            return 0;
        }

        var remaining = _buffer.Length - _position;
        if (remaining <= 0)
        {
            return 0;
        }

        var toRead = (int)Math.Min(buffer.Length, remaining);
        var read = 0;

        while (read < toRead)
        {
            var absolute = _position + read;
            var chunkIndex = (int)(absolute / _buffer.ChunkSizeBytes);
            var chunkOffset = (int)(absolute % _buffer.ChunkSizeBytes);
            var chunk = _buffer.ChunkAt(chunkIndex);
            var available = Math.Min(chunk.Length - chunkOffset, toRead - read);

            chunk.AsSpan(chunkOffset, available).CopyTo(buffer[read..]);
            read += available;
        }

        _position += read;

        return read;
    }

    public override ValueTask<int> ReadAsync(
        Memory<byte> buffer,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(Read(buffer.Span));
    }

    public override Task<int> ReadAsync(
        byte[] buffer,
        int offset,
        int count,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(Read(buffer, offset, count));
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        ThrowIfDisposed();

        var target = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            SeekOrigin.End => _buffer.Length + offset,
            _ => throw new ArgumentOutOfRangeException(nameof(origin), origin, null),
        };

        if (target < 0)
        {
            throw new IOException("Нельзя переместить позицию до начала потока.");
        }

        _position = target;

        return _position;
    }

    public override void Flush() { }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        _disposed = true;
        base.Dispose(disposing);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
