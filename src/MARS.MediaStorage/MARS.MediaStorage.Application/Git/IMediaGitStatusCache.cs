namespace MARS.MediaStorage.Application.Git;

/// <summary>
/// Неблокирующий доступ к последнему известному состоянию Git-рабочей копии.
/// </summary>
/// <remarks>
/// Полный <c>RetrieveStatus</c> по медиа-копии в несколько гигабайт занимает
/// десятки секунд. Страница и REST-эндпоинт не должны ждать его: они читают
/// последний снимок, а обновление выполняется в фоне и ограничено TTL.
/// </remarks>
public interface IMediaGitStatusCache
{
    /// <summary>
    /// Признак того, что фоновое обновление выполняется прямо сейчас.
    /// </summary>
    bool IsRefreshing { get; }

    /// <summary>
    /// Возвращает последний снимок немедленно, не дожидаясь Git.
    /// </summary>
    GitStatusResult GetStatus();

    /// <summary>
    /// Помечает снимок устаревшим и запускает фоновое обновление.
    /// </summary>
    void Invalidate();
}
