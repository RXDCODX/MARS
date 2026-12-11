using System.Diagnostics;
using MARS.MediaStorage.Application.Git;
using MARS.MediaStorage.Infrastructure.Git;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.MediaStorage.Tests;

/// <summary>
/// Регрессия: страница хранилища раньше ждала <c>GetStatusAsync</c> до рендера.
/// Кэш обязан отдавать последний снимок мгновенно, а Git обходить в фоне.
/// </summary>
public sealed class CachedMediaGitStatusServiceTests
{
    [Fact]
    public void GetStatus_ReturnsImmediatelyWhileSlowGitIsRunning()
    {
        var inner = new ControllableGitService();
        using var cache = CreateCache(inner);

        var stopwatch = Stopwatch.StartNew();
        var status = cache.GetStatus();
        stopwatch.Stop();

        Assert.True(
            stopwatch.Elapsed < TimeSpan.FromSeconds(1),
            $"GetStatus ждал Git {stopwatch.Elapsed}."
        );
        Assert.False(status.IsRepositoryReady);
        Assert.Equal("Состояние Git обновляется…", status.Error);
        Assert.True(cache.IsRefreshing);
    }

    [Fact]
    public async Task GetStatus_ServesSettledSnapshotAndRefreshesInBackground()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        var inner = new ControllableGitService();
        using var cache = CreateCache(inner, clock);

        _ = cache.GetStatus();
        inner.Complete(new GitStatusResult(true, ["a.txt"], "master", null));
        await WaitForAsync(() => cache.GetStatus().IsRepositoryReady);

        var settled = cache.GetStatus();
        Assert.Equal("master", settled.CurrentBranch);
        Assert.Contains("a.txt", settled.PendingPaths, StringComparer.Ordinal);
        Assert.False(cache.IsRefreshing);

        // TTL истёк: отдаём старый снимок и параллельно запускаем обновление.
        clock.Advance(TimeSpan.FromMinutes(5));
        var stale = cache.GetStatus();

        Assert.Equal("master", stale.CurrentBranch);
        Assert.Contains("a.txt", stale.PendingPaths, StringComparer.Ordinal);
        Assert.Equal(2, inner.StatusCalls);
        Assert.True(cache.IsRefreshing);

        inner.Complete(new GitStatusResult(true, ["b.txt"], "master", null));
        await WaitForAsync(() => !cache.GetStatus().PendingPaths.Contains("a.txt"));

        var refreshed = cache.GetStatus();
        Assert.Contains("b.txt", refreshed.PendingPaths, StringComparer.Ordinal);
    }

    [Fact]
    public async Task SyncAsync_SuccessMarksSnapshotStaleWithoutStartingWalk()
    {
        var inner = new ControllableGitService();
        using var cache = CreateCache(inner);

        _ = cache.GetStatus();
        inner.Complete(new GitStatusResult(true, ["a.txt"], "master", null));
        await WaitForAsync(() => cache.GetStatus().IsRepositoryReady);

        var result = await cache.SyncAsync(
            "sync",
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.True(result.Success);
        // Немедленного обхода нет: серия загрузок не должна выстраиваться за
        // повторными сканированиями рабочей копии.
        Assert.False(cache.IsRefreshing);
        Assert.Equal(1, inner.StatusCalls);

        // Следующее чтение статуса запускает обход и возвращает прежний снимок
        // до его завершения.
        var stale = cache.GetStatus();
        Assert.True(cache.IsRefreshing);
        Assert.Equal(2, inner.StatusCalls);
        Assert.Contains("a.txt", stale.PendingPaths, StringComparer.Ordinal);

        inner.Complete(new GitStatusResult(true, [], "master", null));
        await WaitForAsync(() => cache.GetStatus().PendingPaths.Count == 0);

        Assert.False(cache.IsRefreshing);
        Assert.Empty(cache.GetStatus().PendingPaths);
    }

    /// <summary>
    /// Декоратор обязан пересылать не только статус, но и отправку/признак
    /// отложенного push: иначе автофиксация не увидит коммит, оставшийся в HEAD
    /// после неудачного push.
    /// </summary>
    [Fact]
    public async Task PushAndPendingPushAreForwardedToInnerService()
    {
        var inner = new ControllableGitService { HasPendingPush = true };
        using var cache = CreateCache(inner);

        Assert.True(cache.HasPendingPush);

        var result = await cache.PushAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Attempted);
        Assert.Equal(1, inner.PushCalls);
    }

    [Fact]
    public async Task GetStatusAsync_DoesNotAwaitSlowGit()
    {
        var inner = new ControllableGitService();
        using var cache = CreateCache(inner);

        var stopwatch = Stopwatch.StartNew();
        var status = await cache.GetStatusAsync(TestContext.Current.CancellationToken);
        stopwatch.Stop();

        Assert.True(
            stopwatch.Elapsed < TimeSpan.FromSeconds(1),
            $"GetStatusAsync ждал Git {stopwatch.Elapsed}."
        );
        Assert.False(status.IsRepositoryReady);
    }

    /// <summary>
    /// Инвалидация во время идущего обхода не должна теряться: снимок,
    /// полученный до «Обновить»/SyncAsync, уже устарел, поэтому обход обязан
    /// повториться сразу, а не через TTL в 5 минут.
    /// </summary>
    [Fact]
    public async Task Invalidate_DuringRefresh_RepeatsWalkInsteadOfWaitingForTtl()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        var inner = new ControllableGitService();
        using var cache = CreateCache(inner, clock);

        // Первый обход уже идёт и ещё не завершился.
        _ = cache.GetStatus();
        Assert.Equal(1, inner.StatusCalls);
        Assert.True(cache.IsRefreshing);

        // Пользователь нажал «Обновить», пока Git обходил рабочую копию.
        cache.Invalidate();

        // Устаревший снимок публикуется, но обход повторяется сразу.
        inner.Complete(new GitStatusResult(true, ["stale.txt"], "master", null));
        await WaitForAsync(() => inner.StatusCalls >= 2);

        inner.Complete(new GitStatusResult(true, ["fresh.txt"], "master", null));
        await WaitForAsync(() => cache.GetStatus().PendingPaths.Contains("fresh.txt"));

        var status = cache.GetStatus();
        Assert.Contains("fresh.txt", status.PendingPaths, StringComparer.Ordinal);
        Assert.DoesNotContain("stale.txt", status.PendingPaths, StringComparer.Ordinal);
        Assert.False(cache.IsRefreshing);
        Assert.Equal(2, inner.StatusCalls);
    }

    /// <summary>
    /// Старт хоста прогревает снимок в фоне и не ждёт обхода: страница,
    /// открытая сразу после запуска, уже получает актуальные данные.
    /// </summary>
    [Fact]
    public async Task StartAsyncWarmsSnapshotInBackground()
    {
        var inner = new ControllableGitService();
        using var cache = CreateCache(inner);

        await cache.StartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, inner.StatusCalls);
        Assert.True(cache.IsRefreshing);

        inner.Complete(new GitStatusResult(true, ["warm.txt"], "master", null));
        await WaitForAsync(() => cache.GetStatus().PendingPaths.Contains("warm.txt"));

        Assert.False(cache.IsRefreshing);
        Assert.Contains("warm.txt", cache.GetStatus().PendingPaths, StringComparer.Ordinal);
    }

    /// <summary>
    /// Проверка и инициализация репозитория декоратором не кэшируются: это
    /// редкие операции, и их результат должен быть свежим.
    /// </summary>
    [Fact]
    public async Task RepositoryLifecycleCallsAreForwardedToInnerService()
    {
        using var cache = CreateCache(new ControllableGitService());
        var cancellationToken = TestContext.Current.CancellationToken;

        Assert.True((await cache.ValidateRepositoryAsync(cancellationToken)).Success);
        Assert.True((await cache.EnsureInitializedAsync(cancellationToken)).Success);
    }

    private static CachedMediaGitStatusService CreateCache(
        IMediaGitService inner,
        TimeProvider? timeProvider = null
    ) =>
        new(
            inner,
            timeProvider ?? TimeProvider.System,
            NullLogger<CachedMediaGitStatusService>.Instance
        );

    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (!condition())
        {
            Assert.True(
                DateTime.UtcNow < deadline,
                "Фоновое обновление Git-статуса не завершилось."
            );
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    private sealed class ControllableGitService : IMediaGitService
    {
        private readonly object _sync = new();
        private TaskCompletionSource<GitStatusResult> _pending = NewSource();
        private int _calls;
        private int _pushCalls;

        public int StatusCalls
        {
            get
            {
                lock (_sync)
                {
                    return _calls;
                }
            }
        }

        public Task<GitStatusResult> GetStatusAsync(CancellationToken cancellationToken = default)
        {
            Task<GitStatusResult> status;
            lock (_sync)
            {
                _calls++;
                status = _pending.Task;
            }

            return status.WaitAsync(cancellationToken);
        }

        public void Complete(GitStatusResult result)
        {
            TaskCompletionSource<GitStatusResult> pending;
            lock (_sync)
            {
                pending = _pending;
                _pending = NewSource();
            }

            pending.TrySetResult(result);
        }

        public Task<GitSyncResult> ValidateRepositoryAsync(
            CancellationToken cancellationToken = default
        ) => Task.FromResult(new GitSyncResult(true, true, false, true, null));

        public Task<GitSyncResult> EnsureInitializedAsync(
            CancellationToken cancellationToken = default
        ) => Task.FromResult(new GitSyncResult(true, true, false, true, null));

        public Task<GitSyncResult> SyncAsync(
            string message,
            bool allowEmptyCommit = false,
            CancellationToken cancellationToken = default,
            IReadOnlyCollection<string>? paths = null
        ) => Task.FromResult(new GitSyncResult(true, true, true, true, null));

        public Task<GitSyncResult> PushAsync(CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                _pushCalls++;
            }

            return Task.FromResult(new GitSyncResult(true, true, true, true, null));
        }

        public bool HasPendingPush { get; set; }

        public int PushCalls
        {
            get
            {
                lock (_sync)
                {
                    return _pushCalls;
                }
            }
        }

        private static TaskCompletionSource<GitStatusResult> NewSource() =>
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
