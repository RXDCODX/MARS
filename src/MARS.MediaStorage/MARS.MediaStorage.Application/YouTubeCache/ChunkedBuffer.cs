namespace MARS.MediaStorage.Application.YouTubeCache;

/// <summary>
/// Накопитель байтов ролика: список массивов фиксированного размера.
/// </summary>
/// <remarks>
/// Один массив не превышает <c>ChunkSizeBytes</c>, поэтому файл больше 2 ГБ
/// собирается без нарушения лимита длины массива. После <see cref="Complete"/>
/// буфер считается неизменяемым и его можно читать параллельно через
/// <see cref="ChunkedBufferStream"/>.
/// </remarks>
public sealed class ChunkedBuffer
{
    private readonly List<byte[]> _chunks = [];
    private byte[]? _current;
    private int _currentUsed;
    private bool _completed;

    public ChunkedBuffer(int chunkSizeBytes = 8 * 1024 * 1024)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(chunkSizeBytes, 1);
        ChunkSizeBytes = chunkSizeBytes;
    }

    public int ChunkSizeBytes { get; }

    public long Length { get; private set; }

    public void Append(ReadOnlySpan<byte> data)
    {
        if (_completed)
        {
            throw new InvalidOperationException("Буфер уже завершён и не принимает данные.");
        }

        while (data.Length > 0)
        {
            if (_current is null || _currentUsed == ChunkSizeBytes)
            {
                _current = new byte[ChunkSizeBytes];
                _chunks.Add(_current);
                _currentUsed = 0;
            }

            var take = Math.Min(ChunkSizeBytes - _currentUsed, data.Length);
            data[..take].CopyTo(_current.AsSpan(_currentUsed));
            _currentUsed += take;
            Length += take;
            data = data[take..];
        }
    }

    public void Complete() => _completed = true;

    internal int ChunkCount => _chunks.Count;

    internal byte[] ChunkAt(int index) => _chunks[index];
}
