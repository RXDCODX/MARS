namespace MARS.MediaStorage.Application.Git;

public interface IMediaGitService
{
    Task<GitSyncResult> ValidateRepositoryAsync(CancellationToken cancellationToken = default);

    Task<GitSyncResult> EnsureInitializedAsync(CancellationToken cancellationToken = default);

    Task<GitSyncResult> SyncAsync(
        string message,
        bool allowEmptyCommit = false,
        CancellationToken cancellationToken = default,
        IReadOnlyCollection<string>? paths = null
    );

    /// <summary>
    /// Отправляет текущий HEAD, не создавая коммит. Нужен, когда предыдущий
    /// push завершился ошибкой и новых изменений в рабочей копии уже нет.
    /// </summary>
    Task<GitSyncResult> PushAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Есть ли локальный коммит, который не удалось отправить в удалённый
    /// репозиторий. Живёт в пределах процесса: после рестарта отправка
    /// повторится при следующем изменении хранилища.
    /// </summary>
    bool HasPendingPush { get; }

    Task<GitStatusResult> GetStatusAsync(CancellationToken cancellationToken = default);
}
