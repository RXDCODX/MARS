using MARS.Shared.Constants.Discord;

namespace MARS.Shared.Constants.Discord;

public static class DiscordTtsVoiceRelayServiceConstants
{
    /// <summary>
    /// Потолок очереди воспроизведения. Буфер WAV хранит 64 записи, поэтому
    /// очередь вдвое меньше: по количеству фраза не вытесняется, пока ждёт.
    /// Но TTL буфера — 5 минут, и глубокая очередь длинного аудио может его
    /// пережить: тогда узел получит 404, а фраза пропустится с warning.
    /// </summary>
    public const int MaxQueuedPhrases = 32;

    /// <summary>
    /// Сколько подряд неудачных восстановлений допустимо, прежде чем релей
    /// перестанет дёргать канал каждые несколько секунд и уйдёт на паузу.
    /// </summary>
    public const int MaxConsecutiveVoiceSessionFailures = 3;
}
