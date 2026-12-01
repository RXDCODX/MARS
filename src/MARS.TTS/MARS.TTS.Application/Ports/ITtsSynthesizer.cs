namespace MARS.TTS.Application.Ports;

public interface ITtsSynthesizer
{
    Task<TtsSynthesisResult> SynthesizeAsync(
        string text,
        string language,
        string onnxDir,
        string voiceStylePath,
        int totalStep = 8,
        float speed = 1.05f,
        float silenceDuration = 0.3f,
        CancellationToken cancellationToken = default);
}

public sealed record TtsSynthesisResult(byte[] Wav, int SampleRate, TimeSpan Duration);
