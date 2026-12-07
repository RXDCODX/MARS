using System.IO;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Генераторы тестового звука: WAV и сырой PCM без внешних файлов.
/// </summary>
internal static class TestAudio
{
    /// <summary>Сырой PCM16 с синусоидой 440 Гц.</summary>
    public static byte[] SinePcm(
        int sampleRate,
        int channels,
        int milliseconds,
        int amplitude = 12000
    )
    {
        var samples = sampleRate * milliseconds / 1000;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);

        for (var sample = 0; sample < samples; sample++)
        {
            var value = (short)(Math.Sin(2 * Math.PI * 440 * sample / sampleRate) * amplitude);
            for (var channel = 0; channel < channels; channel++)
            {
                writer.Write(value);
            }
        }

        return stream.ToArray();
    }

    /// <summary>WAV PCM16 с заголовком из 44 байт.</summary>
    public static byte[] SineWave(int sampleRate, int channels, int milliseconds)
    {
        var payload = SinePcm(sampleRate, channels, milliseconds);
        var blockAlign = (short)(channels * 2);

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + payload.Length);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)channels);
        writer.Write(sampleRate);
        writer.Write(sampleRate * blockAlign);
        writer.Write(blockAlign);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(payload.Length);
        writer.Write(payload);

        return stream.ToArray();
    }
}
