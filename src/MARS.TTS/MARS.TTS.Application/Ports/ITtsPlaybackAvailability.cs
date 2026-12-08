namespace MARS.TTS.Application.Ports;

/// <summary>
/// Есть ли хоть один получатель озвучки: браузерный плеер или голосовой канал Discord.
/// </summary>
/// <remarks>
/// Синтез — самая дорогая часть конвейера, и рендерить WAV без слушателей
/// бессмысленно. Слушатели живут в двух независимых местах, поэтому решение
/// принимается по обоим, а не по счётчику подключений хаба.
/// </remarks>
public interface ITtsPlaybackAvailability
{
    /// <summary>
    /// Есть ли подключённый браузерный плеер. Проверка локальная и без запроса
    /// к Discord: используется для решений про буферы WAV.
    /// </summary>
    bool HasBrowserPlayers { get; }

    /// <summary>
    /// true — озвучку есть кому услышать: подключён плеер или активен Discord-релей.
    /// </summary>
    Task<bool> HasListenersAsync(CancellationToken cancellationToken = default);
}
