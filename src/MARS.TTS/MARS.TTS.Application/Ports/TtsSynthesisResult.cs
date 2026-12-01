namespace MARS.TTS.Application.Ports;

public sealed record TtsSynthesisResult(byte[] Wav, int SampleRate, TimeSpan Duration);
