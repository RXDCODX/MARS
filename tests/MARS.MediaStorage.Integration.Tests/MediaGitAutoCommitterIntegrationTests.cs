using MARS.TestKit;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.MediaStorage.Integration.Tests;

/// <summary>
/// Интеграционные сценарии авто-коммита FileWatcher: настоящий git-сервис,
/// настоящий bare-репозиторий вместо GitHub и рабочая копия во временном
/// каталоге — та же схема, что у контейнера (<c>/app/wwwroot</c> + <c>origin</c>).
/// Сеть и compose-стенд не нужны.
/// </summary>
public class MediaGitAutoCommitterIntegrationTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "mars-git-ac-" + Guid.NewGuid().ToString("N")
    );

    private string _remote = null!;
    private string _workDir = null!;

    public void Dispose()
    {
        // git создаёт объекты в .git с атрибутом ReadOnly, а Windows не удаляет
        // такие файлы рекурсивно — каталог пришлось бы оставлять в %TEMP%.
        ResetReadOnlyAttributes(_root);
        TryDeleteDirectory(_root);

        GC.SuppressFinalize(this);
    }

    private static void ResetReadOnlyAttributes(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
        {
            try
            {
                var attributes = File.GetAttributes(file);

                if (attributes.HasFlag(FileAttributes.ReadOnly))
                {
                    File.SetAttributes(file, attributes & ~FileAttributes.ReadOnly);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private async Task ArrangeAsync()
    {
        Directory.CreateDirectory(_root);
        _remote = Path.Combine(_root, "remote.git");
        _workDir = Path.Combine(_root, "wwwroot");
        Directory.CreateDirectory(_workDir);

        var initRemote = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["init", "--bare", "--initial-branch=master", _remote],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(initRemote.Success, initRemote.StandardError);

        var initWork = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["init", "--initial-branch=master", _workDir],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(initWork.Success, initWork.StandardError);

        var remote = await new GitTestCommandExecutor().RunAsync(
            _workDir,
            ["remote", "add", "origin", _remote],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(remote.Success, remote.StandardError);
    }

    private MediaGitService CreateGitService(bool enabled = true)
    {
        var options = new MediaGitOptions
        {
            Enabled = enabled,
            RepositoryUrl = _remote,
            Branch = "master",
        };

        return new MediaGitService(new MutableOptionsMonitor<MediaGitOptions>(options), _workDir);
    }

    private static MediaGitAutoCommitter CreateCommitter(IMediaGitService gitService) =>
        new(
            gitService,
            Mock.Of<IMediaGitStatusCache>(),
            NullLogger<MediaGitAutoCommitter>.Instance
        );

    private async Task<MediaGitService> CreateInitializedGitServiceAsync()
    {
        var service = CreateGitService();
        var result = await service.EnsureInitializedAsync(TestContext.Current.CancellationToken);
        Assert.True(result.Success, result.Error);

        return service;
    }

    private async Task WriteFileAsync(string relativePath, string content)
    {
        var full = Path.Combine(_workDir, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllTextAsync(full, content, TestContext.Current.CancellationToken);
    }

    private async Task<string[]> RemoteTreeAsync()
    {
        var count = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["--git-dir", _remote, "rev-list", "--all", "--count"],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(count.Success, count.StandardError);

        if (count.StandardOutput.Trim() == "0")
        {
            return [];
        }

        var result = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["--git-dir", _remote, "ls-tree", "-r", "--name-only", "master"],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(result.Success, result.StandardError);

        return result.StandardOutput.Split(
            '\n',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );
    }

    [Fact]
    public async Task CommitPendingChangesAsync_PublishesFilesWrittenOutsideApi()
    {
        await ArrangeAsync();
        var gitService = await CreateInitializedGitServiceAsync();

        // Так на диск попадает кэш перекодирования: в обход MediaStorageService.
        await WriteFileAsync("Alerts/random_meme/videos/_converted/abc.mp4", "converted");
        await WriteFileAsync("faces/new.gif", "gif");

        var committed = await CreateCommitter(gitService)
            .CommitPendingChangesAsync(TestContext.Current.CancellationToken);

        Assert.True(committed);
        Assert.Equal(
            new[] { "Alerts/random_meme/videos/_converted/abc.mp4", "faces/new.gif" },
            await RemoteTreeAsync()
        );
    }

    [Fact]
    public async Task CommitPendingChangesAsync_DoesNotPublishServicePaths()
    {
        await ArrangeAsync();
        var gitService = await CreateInitializedGitServiceAsync();

        await WriteFileAsync("_trash/deleted.mp4", "trash");
        await WriteFileAsync(".staging/partial.mp4", "partial");
        await WriteFileAsync("faces/new.gif", "gif");

        var committed = await CreateCommitter(gitService)
            .CommitPendingChangesAsync(TestContext.Current.CancellationToken);

        Assert.True(committed);
        Assert.Equal(new[] { "faces/new.gif" }, await RemoteTreeAsync());
    }

    [Fact]
    public async Task CommitPendingChangesAsync_DoesNothing_WhenWorktreeIsClean()
    {
        await ArrangeAsync();
        var gitService = await CreateInitializedGitServiceAsync();

        var committed = await CreateCommitter(gitService)
            .CommitPendingChangesAsync(TestContext.Current.CancellationToken);

        Assert.False(committed);
        Assert.Empty(await RemoteTreeAsync());
    }

    [Fact]
    public async Task CommitPendingChangesAsync_PublishesDeletion()
    {
        await ArrangeAsync();
        var gitService = await CreateInitializedGitServiceAsync();
        var committer = CreateCommitter(gitService);

        await WriteFileAsync("Alerts/videos/victim.mp4", "meme");
        Assert.True(
            await committer.CommitPendingChangesAsync(TestContext.Current.CancellationToken)
        );

        File.Delete(Path.Combine(_workDir, "Alerts", "videos", "victim.mp4"));

        Assert.True(
            await committer.CommitPendingChangesAsync(TestContext.Current.CancellationToken)
        );
        Assert.Empty(await RemoteTreeAsync());
    }

    /// <summary>
    /// Переименование фиксируется как перенос: git status отдаёт только новый
    /// путь, старый добавляет GetStatusAsync, иначе в репозитории остались бы
    /// оба файла.
    /// </summary>
    [Fact]
    public async Task CommitPendingChangesAsync_PublishesRenameAsMove()
    {
        await ArrangeAsync();
        var gitService = await CreateInitializedGitServiceAsync();
        var committer = CreateCommitter(gitService);

        await WriteFileAsync("Alerts/videos/old.mp4", "meme");
        Assert.True(
            await committer.CommitPendingChangesAsync(TestContext.Current.CancellationToken)
        );

        File.Move(
            Path.Combine(_workDir, "Alerts", "videos", "old.mp4"),
            Path.Combine(_workDir, "Alerts", "videos", "new.mp4")
        );

        Assert.True(
            await committer.CommitPendingChangesAsync(TestContext.Current.CancellationToken)
        );
        Assert.Equal(new[] { "Alerts/videos/new.mp4" }, await RemoteTreeAsync());
    }

    [Fact]
    public async Task CommitPendingChangesAsync_WhenDisabled_DoesNotCommit()
    {
        await ArrangeAsync();
        var gitService = CreateGitService(enabled: false);

        await WriteFileAsync("faces/new.gif", "gif");

        var committed = await CreateCommitter(gitService)
            .CommitPendingChangesAsync(TestContext.Current.CancellationToken);

        Assert.False(committed);

        var count = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["--git-dir", _remote, "rev-list", "--all", "--count"],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(count.Success, count.StandardError);
        Assert.Equal("0", count.StandardOutput.Trim());
    }

    /// <summary>
    /// Сверка FileWatcher идёт раз в минуту, поэтому недоехавший push должен
    /// повторяться сам, без ручной синхронизации.
    /// </summary>
    [Fact]
    public async Task CommitPendingChangesAsync_RetriesAfterPushFailure()
    {
        await ArrangeAsync();
        var gitService = await CreateInitializedGitServiceAsync();
        var committer = CreateCommitter(gitService);

        await WriteFileAsync("faces/new.gif", "gif");

        // Remote временно недоступен: push обязан упасть, но сервис устоять.
        Directory.Move(_remote, _remote + ".offline");
        var failed = await committer.CommitPendingChangesAsync(
            TestContext.Current.CancellationToken
        );
        Assert.False(failed);

        // Remote вернулся: следующая сверка публикует отложенный коммит.
        Directory.Move(_remote + ".offline", _remote);
        var retried = await committer.CommitPendingChangesAsync(
            TestContext.Current.CancellationToken
        );

        // Нового коммита нет — только отправка уже созданного.
        Assert.False(retried);
        Assert.Equal(new[] { "faces/new.gif" }, await RemoteTreeAsync());
    }

    /// <summary>
    /// Коммит операции хранилища мог не доехать: HEAD уже содержит его, status
    /// пуст. Сверка FileWatcher обязана отправить его сама.
    /// </summary>
    [Fact]
    public async Task CommitPendingChangesAsync_PushesCommitLeftByFailedStorageOperation()
    {
        await ArrangeAsync();
        var gitService = await CreateInitializedGitServiceAsync();

        await WriteFileAsync("faces/new.gif", "gif");
        Directory.Move(_remote, _remote + ".offline");
        var failedSync = await gitService.SyncAsync(
            "Загружено в faces: 1",
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.False(failedSync.Success);
        Assert.True(gitService.HasPendingPush);

        Directory.Move(_remote + ".offline", _remote);

        var committed = await CreateCommitter(gitService)
            .CommitPendingChangesAsync(TestContext.Current.CancellationToken);

        Assert.False(committed);
        Assert.Equal(new[] { "faces/new.gif" }, await RemoteTreeAsync());
    }
}
