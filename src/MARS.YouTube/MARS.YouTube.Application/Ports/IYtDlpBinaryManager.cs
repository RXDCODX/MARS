using MARS.YouTube.Application.Models;

namespace MARS.YouTube.Application.Ports;

/// <summary>
/// Бутстрап, версии и атомарная подмена бинаря yt-dlp.
/// </summary>
public interface IYtDlpBinaryManager
{
    YtDlpBinaryStatus GetStatus();

    /// <summary>
    /// Возвращает путь к актуальному <c>current</c>, устанавливая бинарь при первом обращении.
    /// </summary>
    Task<string> GetExecutablePathAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Скачивает последнюю версию выбранного канала и подменяет <c>current</c>.
    /// При ошибке текущая версия остаётся нетронутой.
    /// </summary>
    Task<YtDlpUpdateOutcome> UpdateAsync(CancellationToken cancellationToken);
}
