using System.IO;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace MARS.Discord.Infrastructure.Services.TtsVoiceRelay;

/// <summary>
/// Ресемплирует WAV от TTS в формат голосового канала Discord.
/// </summary>
/// <remarks>
/// TTS синтезирует PCM16 моно на частоте модели, а VoiceNext передаёт только
/// 48 kHz stereo s16le. Ресемплер NAudio управляемый и кроссплатформенный, поэтому
/// в Linux-контейнере не нужен ни ffmpeg, ни системные аудиобиблиотеки.
/// </remarks>
public sealed class WavToPcmConverter : IWavToPcmConverter
{
    /// <summary>Частота, которую ожидает VoiceNext.</summary>
    public const int TargetSampleRate = 48000;

    /// <summary>Число каналов, которое ожидает VoiceNext.</summary>
    public const int TargetChannels = 2;

    public byte[] Convert(byte[] wav)
    {
        ArgumentNullException.ThrowIfNull(wav);

        try
        {
            using var stream = new MemoryStream(wav, writable: false);
            using var reader = new WaveFileReader(stream);

            ValidateFormat(reader.WaveFormat);

            ISampleProvider samples = reader.ToSampleProvider();
            if (reader.WaveFormat.Channels == 1)
            {
                samples = new MonoToStereoSampleProvider(samples);
            }

            if (reader.WaveFormat.SampleRate != TargetSampleRate)
            {
                samples = new WdlResamplingSampleProvider(samples, TargetSampleRate);
            }

            var provider = new SampleToWaveProvider16(samples);

            return ReadAll(provider);
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidDataException("WAV не удалось разобрать", ex);
        }
    }

    private static void ValidateFormat(WaveFormat format)
    {
        if (format.Encoding != WaveFormatEncoding.Pcm || format.BitsPerSample != 16)
        {
            throw new InvalidDataException(
                $"Ожидается PCM16 WAV, получено {format.Encoding} {format.BitsPerSample} bit."
            );
        }

        if (format.Channels is < 1 or > 2)
        {
            throw new InvalidDataException(
                $"Ожидается моно или стерео WAV, получено {format.Channels} каналов."
            );
        }
    }

    private static byte[] ReadAll(IWaveProvider provider)
    {
        using var output = new MemoryStream();
        var buffer = new byte[Math.Max(provider.WaveFormat.AverageBytesPerSecond / 10, 1024)];
        var span = buffer.AsSpan();

        int read;
        while ((read = provider.Read(span)) > 0)
        {
            output.Write(buffer, 0, read);
        }

        return output.ToArray();
    }
}
