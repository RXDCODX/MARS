using System.Collections.Concurrent;
using System.IO;
using MARS.TTS.Application.Ports;
using MARS.TTS.Infrastructure.Onnx.Services.TTS;
using Microsoft.Extensions.Logging;

namespace MARS.TTS.Infrastructure.Onnx.Services;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class TtsSynthesizer(ILogger<TtsSynthesizer> logger) : ITtsSynthesizer
{
    private readonly ConcurrentDictionary<string, Lazy<TextToSpeech>> _ttsCache = new(
        StringComparer.Ordinal
    );
    private readonly ConcurrentDictionary<string, Lazy<Style>> _styleCache = new(
        StringComparer.Ordinal
    );

    public async Task<TtsSynthesisResult> SynthesizeAsync(
        string text,
        string language,
        string onnxDir,
        string voiceStylePath,
        int totalStep = 8,
        float speed = 1.05f,
        float silenceDuration = 0.3f,
        CancellationToken cancellationToken = default
    )
    {
        var normalizedOnnxDir = Path.GetFullPath(onnxDir);
        var normalizedStylePath = Path.GetFullPath(voiceStylePath);

        return await Task.Run(
            () =>
            {
                var tts = _ttsCache
                    .GetOrAdd(
                        normalizedOnnxDir,
                        dir => new Lazy<TextToSpeech>(
                            () =>
                            {
                                try
                                {
                                    return Helper.LoadTextToSpeech(dir, false, logger);
                                }
                                catch
                                {
                                    _ttsCache.TryRemove(dir, out _);
                                    throw;
                                }
                            },
                            LazyThreadSafetyMode.ExecutionAndPublication
                        )
                    )
                    .Value;

                var style = _styleCache
                    .GetOrAdd(
                        normalizedStylePath,
                        path => new Lazy<Style>(
                            () =>
                            {
                                try
                                {
                                    return Helper.LoadVoiceStyle(new List<string> { path });
                                }
                                catch
                                {
                                    _styleCache.TryRemove(path, out _);
                                    throw;
                                }
                            },
                            LazyThreadSafetyMode.ExecutionAndPublication
                        )
                    )
                    .Value;

                var (wav, duration) = tts.Call(
                    text,
                    language,
                    style,
                    totalStep,
                    speed,
                    silenceDuration
                );
                var sampleRate = tts.SampleRate;
                var bytes = EncodeWav(wav, sampleRate);
                var totalDuration = TimeSpan.FromSeconds(
                    duration.Sum() + silenceDuration * (duration.Length - 1)
                );
                return new TtsSynthesisResult(bytes, sampleRate, totalDuration);
            },
            cancellationToken
        );
    }

    private static byte[] EncodeWav(float[] samples, int sampleRate)
    {
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);
        int dataLength = samples.Length * 2;
        int riffLength = 36 + dataLength;
        bw.Write("RIFF"u8);
        bw.Write(riffLength);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data"u8);
        bw.Write(dataLength);
        foreach (var s in samples)
        {
            var v = (short)Math.Clamp(s * 32767f, short.MinValue, short.MaxValue);
            bw.Write(v);
        }
        return ms.ToArray();
    }
}
