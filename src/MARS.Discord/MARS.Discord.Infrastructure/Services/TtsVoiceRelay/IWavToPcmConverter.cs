namespace MARS.Discord.Infrastructure.Services.TtsVoiceRelay;

/// <summary>
/// Приводит WAV от TTS к формату, который принимает Discord VoiceNext.
/// </summary>
public interface IWavToPcmConverter
{
    /// <summary>
    /// Преобразует WAV (PCM16) в сырой PCM 48 kHz stereo s16le.
    /// </summary>
    /// <exception cref="System.IO.InvalidDataException">
    /// Буфер не является PCM16 WAV с одним или двумя каналами.
    /// </exception>
    byte[] Convert(byte[] wav);
}
