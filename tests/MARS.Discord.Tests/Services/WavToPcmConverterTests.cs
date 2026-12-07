using System.IO;
using MARS.Discord.Infrastructure.Services.TtsVoiceRelay;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Приведение WAV от TTS к формату VoiceNext.
///
/// TTS синтезирует моно PCM16 на частоте модели, а голосовой канал Discord
/// принимает только 48 kHz stereo s16le. Ошибка здесь слышна как тишина или
/// треск, поэтому проверяются длина, частота и отказ от неподходящих форматов.
/// </summary>
public class WavToPcmConverterTests
{
    private readonly WavToPcmConverter _converter = new();

    [Fact]
    public void MonoIsUpmixedAndResampled()
    {
        var wav = TestAudio.SineWave(22050, 1, 500);

        var pcm = _converter.Convert(wav);

        // 0.5 c при 48 kHz stereo s16le — примерно 96 000 байт; ресемплер
        // добавляет или убирает доли кадра, поэтому допускается запас.
        Assert.InRange(pcm.Length, 90_000, 102_000);
    }

    [Fact]
    public void StereoAtTargetRateIsUnchanged()
    {
        var wav = TestAudio.SineWave(
            WavToPcmConverter.TargetSampleRate,
            WavToPcmConverter.TargetChannels,
            200
        );

        var pcm = _converter.Convert(wav);

        Assert.Equal(wav.Length - 44, pcm.Length);
    }

    [Fact]
    public void NonPcmFormatIsRejected()
    {
        var wav = TestAudio.SineWave(48000, 2, 100);
        // Блок формата: bitsPerSample лежит по смещению 34.
        wav[34] = 8;

        Assert.Throws<InvalidDataException>(() => _converter.Convert(wav));
    }

    [Fact]
    public void GarbageIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => _converter.Convert([1, 2, 3, 4, 5]));
    }

    [Fact]
    public void EmptyBufferIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => _converter.Convert([]));
    }
}
