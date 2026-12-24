using MARS.Shared.Constants.Discord;

namespace MARS.Shared.Constants.Discord;

public static class TtsAudioBufferConstants
{
    /// <summary>Сколько живёт запись, если её так и не забрали.</summary>
    public static readonly TimeSpan EntryLifetime = TimeSpan.FromMinutes(5);

    /// <summary>Сколько фраз хранится одновременно, прежде чем вытесняются старые.</summary>
    public const int MaxEntryCount = 64;

    /// <summary>
    /// Суммарный потолок памяти. Фраза TTS — это секунды речи, а не минуты,
    /// поэтому 128 МБ с запасом покрывают параллельные озвучки нескольких
    /// гильдий.
    /// </summary>
    public const long MaxTotalBytes = 128L * 1024 * 1024;
}
