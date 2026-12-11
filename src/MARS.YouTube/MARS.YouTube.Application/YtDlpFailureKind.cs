namespace MARS.YouTube.Application;

/// <summary>
/// Причина отказа yt-dlp, определяющая HTTP-статус REST-эндпоинта.
/// </summary>
public enum YtDlpFailureKind
{
    /// <summary>Процесс завершился с ненулевым кодом или обязанность не выполнена.</summary>
    ProcessFailed,

    /// <summary>Ролик недоступен: удалён, приватный, ограничен по региону.</summary>
    NotFound,

    /// <summary>Процесс не уложился в отведённый таймаут.</summary>
    Timeout,

    /// <summary>Ответ yt-dlp не удалось разобрать либо файл не появился.</summary>
    InvalidResponse,

    /// <summary>Бинарь yt-dlp ещё не установлен или недоступен.</summary>
    BinaryUnavailable,
}
