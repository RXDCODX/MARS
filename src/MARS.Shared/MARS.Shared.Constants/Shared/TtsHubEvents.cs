using MARS.Shared.Constants.Shared;

namespace MARS.Shared.Constants.Shared;

public static class TtsHubEvents
{
    /// <summary>Готовая фраза: id, messageId, WAV, частота, длительность, автор, текст.</summary>
    public const string AudioReady = "TtsAudioReady";

    /// <summary>Общее состояние плеера: остановлен и громкость.</summary>
    public const string StateChanged = "TtsStateChanged";

    /// <summary>Немедленная остановка воспроизведения.</summary>
    public const string Stopped = "TtsStopped";

    /// <summary>
    /// Запрос текущего состояния у хаба. Нужен слушателю, который подключился
    /// позже и не видел предыдущих широковещательных событий.
    /// </summary>
    public const string GetState = "GetState";
}
