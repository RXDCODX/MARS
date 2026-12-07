using MARS.MediaStorage.Application.Git;

namespace MARS.MediaStorage.Infrastructure.Git;

/// <summary>
/// Декоратор <see cref="IMediaGitService"/>, который кэширует состояние рабочей
/// копии и обновляет его в фоне.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="MediaGitService.GetStatusAsync"/> обходит всё рабочее дерево и на
/// медиа-копии в несколько гигабайт занимает десятки секунд. Раньше страница
/// хранилища ждала этот вызов до рендера, поэтому открывалась минутами.
/// </para>
/// <para>
/// Здесь <see cref="GetStatusAsync"/> и <see cref="GetStatus"/> всегда
/// возвращаются сразу: отдают последний снимок (или заглушку «обновляется»),
/// а дорогой вызов выполняется один раз в фоне и не чаще TTL. Явный
/// <see cref="Invalidate"/> запускает обход сразу, а успешная синхронизация лишь
/// помечает снимок устаревшим: обход начнёт следующее чтение статуса, иначе
/// серия загрузок выстраивалась бы в очередь за повторными сканированиями.
/// </para>
/// </remarks>
public sealed class CachedMediaGitStatusService(
    IMediaGitService inner,
    TimeProvider timeProvider,
    ILogger<CachedMediaGitStatusService> logger
) : IMediaGitService, IMediaGitStatusCache, IHostedService, IDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(30);

    private static readonly GitStatusResult LoadingStatus = new(
        false,
        [],
        null,
        "Состояние Git обновляется…"
    );

    private readonly object _sync = new();
    private readonly CancellationTokenSource _stopping = new();
    private GitStatusResult? _current;
    private DateTimeOffset _lastAttemptAt;
    private bool _refreshing;
    private bool _refreshRequested;
    private bool _disposed;

    // Растёт при каждой инвалидации. Обход, начатый до неё, не должен
    // публиковать свой снимок как актуальный.
    private int _invalidationGeneration;

    public bool IsRefreshing
    {
        get
        {
            lock (_sync)
            {
                return _refreshing;
            }
        }
    }

    public GitStatusResult GetStatus()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return _current ?? LoadingStatus;
            }

            var now = timeProvider.GetUtcNow();
            var interval = _current is { IsRepositoryReady: true }
                ? RefreshInterval
                : RetryInterval;

            if (_lastAttemptAt == default || now - _lastAttemptAt >= interval)
            {
                StartRefreshLocked();
            }

            return _current ?? LoadingStatus;
        }
    }

    public Task<GitStatusResult> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Никакого await: страница и REST-эндпоинт не должны зависеть от
        // длительности обхода рабочей копии.
        return Task.FromResult(GetStatus());
    }

    public void Invalidate()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _lastAttemptAt = default;
            _invalidationGeneration++;

            // Идущий обход начался раньше инвалидации, поэтому его снимок уже
            // устарел: повторяем обход сразу после завершения текущего, иначе
            // инвалидация терялась бы до истечения TTL (5 минут).
            if (_refreshing)
            {
                _refreshRequested = true;
                return;
            }

            StartRefreshLocked();
        }
    }

    /// <summary>
    /// Помечает снимок устаревшим, но не запускает обход. Используется после
    /// успешного <see cref="SyncAsync"/>: загрузки идут серией, и немедленный
    /// полный обход рабочей копии конкурировал бы за тот же шлюз, что и коммиты.
    /// Обход начнёт следующее чтение статуса.
    /// </summary>
    private void MarkStaleLocked()
    {
        _lastAttemptAt = default;
        _invalidationGeneration++;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        // Прогрев в фоне: старт хоста не ждёт обхода медиа-копии.
        lock (_sync)
        {
            StartRefreshLocked();
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Dispose();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _stopping.Cancel();
        _stopping.Dispose();
    }

    public Task<GitSyncResult> ValidateRepositoryAsync(
        CancellationToken cancellationToken = default
    ) => inner.ValidateRepositoryAsync(cancellationToken);

    public Task<GitSyncResult> EnsureInitializedAsync(
        CancellationToken cancellationToken = default
    ) => inner.EnsureInitializedAsync(cancellationToken);

    public async Task<GitSyncResult> SyncAsync(
        string message,
        bool allowEmptyCommit = false,
        CancellationToken cancellationToken = default,
        IReadOnlyCollection<string>? paths = null
    )
    {
        var result = await inner
            .SyncAsync(message, allowEmptyCommit, cancellationToken, paths)
            .ConfigureAwait(false);

        if (result.Success)
        {
            // После коммита/пуша количество ожидающих путей изменилось, но
            // обход не запускаем: следующее чтение статуса сделает это само.
            lock (_sync)
            {
                if (!_disposed)
                {
                    MarkStaleLocked();
                }
            }
        }

        return result;
    }

    // Отправка не меняет набор ожидающих путей, поэтому кэш здесь не
    // инвалидируется: успешный push лишь уменьшает признак «не отправлено».
    public Task<GitSyncResult> PushAsync(CancellationToken cancellationToken = default) =>
        inner.PushAsync(cancellationToken);

    public bool HasPendingPush => inner.HasPendingPush;

    private void StartRefreshLocked()
    {
        if (_disposed || _refreshing)
        {
            return;
        }

        _refreshing = true;
        _ = RefreshCoreAsync(_stopping.Token);
    }

    private async Task RefreshCoreAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            int generation;
            lock (_sync)
            {
                generation = _invalidationGeneration;
            }

            try
            {
                var status = await inner.GetStatusAsync(cancellationToken).ConfigureAwait(false);

                lock (_sync)
                {
                    _current = status;

                    // Инвалидация во время обхода означает, что полученный
                    // снимок уже устарел. Оставляем _lastAttemptAt сброшенным,
                    // чтобы следующий GetStatus запустил новый обход.
                    if (generation == _invalidationGeneration)
                    {
                        _lastAttemptAt = timeProvider.GetUtcNow();
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Нормальная остановка хоста: незавершённый обход не публикуем.
                lock (_sync)
                {
                    _refreshing = false;
                    _refreshRequested = false;
                }

                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "MediaStorage Git status refresh failed.");

                lock (_sync)
                {
                    if (generation == _invalidationGeneration)
                    {
                        _lastAttemptAt = timeProvider.GetUtcNow();
                    }
                }
            }

            lock (_sync)
            {
                if (!_refreshRequested || _disposed)
                {
                    _refreshing = false;
                    _refreshRequested = false;
                    return;
                }

                // За время обхода снимок инвалидировали явно (кнопка
                // «Обновить»): повторяем обход, не дожидаясь TTL.
                _refreshRequested = false;
            }
        }
    }
}
