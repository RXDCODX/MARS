using System.Collections.Concurrent;
using MARS.Discord.Application.Ports;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Заглушка буфера WAV: хранит фразы в памяти, чтобы тест мог проверить,
/// что релей положил аудио перед передачей ссылки узлу.
/// </summary>
internal sealed class FakeTtsAudioBuffer : ITtsAudioBuffer
{
    public ConcurrentDictionary<string, byte[]> Entries { get; } = new(StringComparer.Ordinal);

    public void Put(string id, byte[] wav) => Entries[id] = wav;

    public byte[]? Get(string id) => Entries.TryGetValue(id, out var wav) ? wav : null;
}
