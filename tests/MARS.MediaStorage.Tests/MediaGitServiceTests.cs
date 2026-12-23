using MARS.TestKit;

namespace MARS.MediaStorage.Tests;

/// <summary>
/// Аудит Stage 1: синхронизация wwwroot с внешним git-репозиторием.
/// Требования, зафиксированные этими тестами:
/// <list type="bullet">
/// <item>при выключенной синхронизации не выполняются commit/push;</item>
/// <item>пустой или чужой каталог не принимается как рабочая копия;</item>
/// <item>токен не должен попасть в <c>.git/config</c> и в вывод команд;</item>
/// <item>пустое дерево изменений не должно создавать пустой коммит.</item>
/// </list>
/// Тесты работают против настоящего локального bare-репозитория, сети не нужно.
/// </summary>
public class MediaGitServiceTests : IDisposable
{
    private const string Token = "ghp_SUPERSECRETTOKEN123456";

    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "mars-git-svc-" + Guid.NewGuid().ToString("N")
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

    private void Arrange()
    {
        Directory.CreateDirectory(_root);
        _remote = Path.Combine(_root, "remote.git");
        _workDir = Path.Combine(_root, "wwwroot");
        Directory.CreateDirectory(_workDir);

        var executor = new GitTestCommandExecutor();
        var init = executor
            .RunAsync(
                _root,
                ["init", "--bare", "--initial-branch=master", _remote],
                cancellationToken: TestContext.Current.CancellationToken
            )
            .GetAwaiter()
            .GetResult();

        Assert.True(init.Success, init.StandardError);
    }

    private async Task PrepareWorkingRepositoryAsync()
    {
        var executor = new GitTestCommandExecutor();
        var init = await executor.RunAsync(
            _root,
            ["init", "--initial-branch=master", _workDir],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(init.Success, init.StandardError);

        var remote = await executor.RunAsync(
            _workDir,
            ["remote", "add", "origin", _remote],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(remote.Success, remote.StandardError);
    }

    private MediaGitService CreateService(MediaGitOptions options) =>
        new(new MutableOptionsMonitor<MediaGitOptions>(options), _workDir);

    private MediaGitOptions EnabledOptions(string? token = Token) =>
        new()
        {
            Enabled = true,
            RepositoryUrl = _remote,
            Branch = "master",
            Token = token,
        };

    private static string ReadGitConfigValue(string repoPath, string key)
    {
        var result = new GitTestCommandExecutor()
            .RunAsync(
                repoPath,
                ["config", "--get", key],
                cancellationToken: TestContext.Current.CancellationToken
            )
            .GetAwaiter()
            .GetResult();

        return result.StandardOutput.Trim();
    }

    private async Task WriteFileAsync(string relativePath, string content)
    {
        var full = Path.Combine(_workDir, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllTextAsync(full, content, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task OptionsMonitorChangeIsObservedWithoutRebuildingService()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var monitor = new MutableOptionsMonitor<MediaGitOptions>(
            new MediaGitOptions { Enabled = false, RepositoryUrl = _remote }
        );
        var service = new MediaGitService(monitor, _workDir);

        var disabled = await service.EnsureInitializedAsync(TestContext.Current.CancellationToken);
        Assert.False(disabled.Attempted);

        monitor.Set(EnabledOptions());

        var enabled = await service.EnsureInitializedAsync(TestContext.Current.CancellationToken);
        Assert.True(enabled.Attempted);
        Assert.True(enabled.Success, enabled.Error);
    }

    [Fact]
    public async Task SyncAsync_WhenDisabled_DoesNothing()
    {
        Arrange();
        await File.WriteAllTextAsync(
            Path.Combine(_workDir, "keep.txt"),
            "x",
            TestContext.Current.CancellationToken
        );

        var service = CreateService(
            new MediaGitOptions { Enabled = false, RepositoryUrl = _remote }
        );

        var result = await service.SyncAsync(
            "should not happen",
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.False(result.Attempted);
        Assert.False(result.IsRepositoryReady);
        // Никаких git-артефактов создано быть не должно.
        Assert.False(Directory.Exists(Path.Combine(_workDir, ".git")));
        Assert.False(Directory.Exists(Path.Combine(_root, "gitdata")));
        Assert.True(File.Exists(Path.Combine(_workDir, "keep.txt")));
    }

    [Fact]
    public async Task EnsureInitializedAsync_WhenDisabled_DoesNothing()
    {
        Arrange();
        var service = CreateService(
            new MediaGitOptions { Enabled = false, RepositoryUrl = _remote }
        );

        var result = await service.EnsureInitializedAsync(CancellationToken.None);

        Assert.False(result.Attempted);
        Assert.False(Directory.Exists(Path.Combine(_workDir, ".git")));
    }

    [Fact]
    public async Task EnsureInitializedAsync_WhenRepositoryMissing_FailsWithoutCreatingIt()
    {
        Arrange();
        var service = CreateService(EnabledOptions());

        var result = await service.EnsureInitializedAsync(CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains(
            "не является Git-репозиторием",
            result.Error,
            StringComparison.OrdinalIgnoreCase
        );
        Assert.False(Directory.Exists(Path.Combine(_workDir, ".git")));
    }

    [Fact]
    public async Task ValidateRepositoryAsync_RejectsDifferentRemote()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();

        var options = EnabledOptions();
        options.RepositoryUrl = Path.Combine(_root, "another.git");
        var service = CreateService(options);

        var result = await service.ValidateRepositoryAsync(CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("Неверный Git remote", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ValidateRepositoryAsync_IgnoresCredentialsInRemoteUrl()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();

        var remote = await new GitTestCommandExecutor().RunAsync(
            _workDir,
            [
                "remote",
                "set-url",
                "origin",
                "https://x-access-token:secret@github.com/RXDCODX/random-memes.git",
            ],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(remote.Success, remote.StandardError);

        var options = EnabledOptions();
        options.RepositoryUrl = "https://github.com/RXDCODX/random-memes.git";
        var service = CreateService(options);

        var result = await service.ValidateRepositoryAsync(CancellationToken.None);

        Assert.True(result.Success, result.Error);
        Assert.DoesNotContain("secret", result.Error ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ValidateRepositoryAsync_RejectsDifferentPushRemote()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();

        var pushRemote = await new GitTestCommandExecutor().RunAsync(
            _workDir,
            [
                "remote",
                "set-url",
                "--push",
                "origin",
                "https://github.com/another-owner/another-repo.git",
            ],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(pushRemote.Success, pushRemote.StandardError);

        var service = CreateService(EnabledOptions());
        var result = await service.ValidateRepositoryAsync(CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("Неверный push URL", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EnsureInitializedAsync_DoesNotOverwriteExistingFiles()
    {
        // Валидация рабочей копии не должна менять содержимое общего каталога.
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var existing = Path.Combine(_workDir, "Alerts", "keep.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(existing)!);
        await File.WriteAllTextAsync(existing, "precious", TestContext.Current.CancellationToken);

        var service = CreateService(EnabledOptions());
        var result = await service.EnsureInitializedAsync(CancellationToken.None);

        Assert.True(result.Success, result.Error);
        Assert.True(File.Exists(existing));
        Assert.Equal(
            "precious",
            await File.ReadAllTextAsync(existing, TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task EnsureInitializedAsync_IsIdempotent()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var service = CreateService(EnabledOptions());

        var first = await service.EnsureInitializedAsync(CancellationToken.None);
        var second = await service.EnsureInitializedAsync(CancellationToken.None);

        Assert.True(first.Success, first.Error);
        Assert.True(second.Success, second.Error);
    }

    [Fact]
    public async Task EnsureInitializedAsync_NeverPersistsTokenToGitConfig()
    {
        // Аудит Stage 1: токен в .git/config означал бы его утечку в бэкап тома,
        // в образ и в любой дамп. В config должен лежать URL без учётных данных.
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var service = CreateService(EnabledOptions());

        await service.EnsureInitializedAsync(CancellationToken.None);

        var remoteUrl = ReadGitConfigValue(_workDir, "remote.origin.url");
        Assert.NotEmpty(remoteUrl);
        Assert.DoesNotContain(Token, remoteUrl, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SyncAsync_CommitsAndPushesNewFile()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var service = CreateService(EnabledOptions());
        await service.EnsureInitializedAsync(CancellationToken.None);

        await WriteFileAsync("Alerts/videos/a.mp4", "video");

        var result = await service.SyncAsync(
            "add a.mp4",
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.True(result.Success, result.Error);
        Assert.True(result.Committed);

        // Коммит обязан реально долететь в удалённый bare-репозиторий.
        var log = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["--git-dir", _remote, "log", "--oneline"],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(log.Success, log.StandardError);
        Assert.Contains("add a.mp4", log.StandardOutput, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SyncAsync_WithPathFilter_CommitsOnlySelectedFiles()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var service = CreateService(EnabledOptions());
        await service.EnsureInitializedAsync(CancellationToken.None);

        await WriteFileAsync("Alerts/videos/selected.mp4", "selected");
        await WriteFileAsync("faces/not-selected.png", "not-selected");

        var result = await service.SyncAsync(
            "sync selected media",
            cancellationToken: TestContext.Current.CancellationToken,
            paths: ["Alerts/videos/selected.mp4"]
        );

        Assert.True(result.Success, result.Error);
        Assert.True(result.Committed);

        var remoteFiles = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["--git-dir", _remote, "ls-tree", "-r", "--name-only", "master"],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(remoteFiles.Success, remoteFiles.StandardError);
        Assert.Equal("Alerts/videos/selected.mp4", remoteFiles.StandardOutput.Trim());

        var status = await service.GetStatusAsync(TestContext.Current.CancellationToken);
        Assert.Contains("faces/not-selected.png", status.PendingPaths);
    }

    [Fact]
    public async Task SyncAsync_WithPathFilter_RejectsPathsOutsideWorkDirectory()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var service = CreateService(EnabledOptions());
        await service.EnsureInitializedAsync(CancellationToken.None);

        var result = await service.SyncAsync(
            "reject traversal",
            cancellationToken: TestContext.Current.CancellationToken,
            paths: ["../outside.txt"]
        );

        Assert.False(result.Success);
        Assert.Contains("Недопустимый относительный путь", result.Error, StringComparison.Ordinal);

        var count = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["--git-dir", _remote, "rev-list", "--all", "--count"],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(count.Success, count.StandardError);
        Assert.Equal("0", count.StandardOutput.Trim());
    }

    [Fact]
    public async Task SyncAsync_WithPathFilter_DoesNotCommitOtherStagedFiles()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var service = CreateService(EnabledOptions());
        await service.EnsureInitializedAsync(CancellationToken.None);

        await WriteFileAsync("Alerts/videos/selected.mp4", "selected");
        await WriteFileAsync("faces/pre-staged.png", "keep staged");

        var stageUnrelated = await new GitTestCommandExecutor().RunAsync(
            _workDir,
            ["add", "--", "faces/pre-staged.png"],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(stageUnrelated.Success, stageUnrelated.StandardError);

        var result = await service.SyncAsync(
            "sync only selected media",
            cancellationToken: TestContext.Current.CancellationToken,
            paths: ["Alerts/videos/selected.mp4"]
        );

        Assert.True(result.Success, result.Error);
        Assert.True(result.Committed);

        var remoteFiles = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["--git-dir", _remote, "ls-tree", "-r", "--name-only", "master"],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(remoteFiles.Success, remoteFiles.StandardError);
        Assert.Equal("Alerts/videos/selected.mp4", remoteFiles.StandardOutput.Trim());

        var localStatus = await new GitTestCommandExecutor().RunAsync(
            _workDir,
            ["status", "--short"],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(localStatus.Success, localStatus.StandardError);
        Assert.Contains(
            "faces/pre-staged.png",
            localStatus.StandardOutput,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task SyncAsync_WithEmptyPathFilter_DoesNotCommitAnything()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var service = CreateService(EnabledOptions());
        await service.EnsureInitializedAsync(CancellationToken.None);
        await WriteFileAsync("Alerts/videos/keep-local.mp4", "local");

        var result = await service.SyncAsync(
            "empty selection",
            cancellationToken: TestContext.Current.CancellationToken,
            paths: []
        );

        Assert.True(result.Success, result.Error);
        Assert.False(result.Committed);

        var count = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["--git-dir", _remote, "rev-list", "--all", "--count"],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(count.Success, count.StandardError);
        Assert.Equal("0", count.StandardOutput.Trim());
    }

    [Fact]
    public async Task SyncAsync_WhenNothingChanged_DoesNotCreateEmptyCommit()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var service = CreateService(EnabledOptions());
        await service.EnsureInitializedAsync(CancellationToken.None);

        // Первый коммит возможен только если есть что коммитить: на пустом
        // дереве git не создаёт коммит, и это штатное поведение.
        await WriteFileAsync("a.txt", "a");

        var first = await service.SyncAsync(
            "initial",
            cancellationToken: TestContext.Current.CancellationToken
        );
        var second = await service.SyncAsync(
            "nothing to do",
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.True(first.Success, first.Error);
        Assert.True(first.Committed);
        Assert.True(second.Success, second.Error);
        Assert.False(second.Committed);

        var log = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["--git-dir", _remote, "rev-list", "--count", "master"],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.Equal("1", log.StandardOutput.Trim());
    }

    [Fact]
    public async Task SyncAsync_UsesConfiguredAuthorIdentity()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var options = EnabledOptions();
        options.AuthorName = "MARS Bot";
        options.AuthorEmail = "mars-bot@example.test";

        var service = CreateService(options);
        await service.EnsureInitializedAsync(CancellationToken.None);
        await WriteFileAsync("a.txt", "a");

        var result = await service.SyncAsync(
            "identity",
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.True(result.Success, result.Error);

        var log = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["--git-dir", _remote, "log", "-1", "--format=%an <%ae>"],
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.Equal("MARS Bot <mars-bot@example.test>", log.StandardOutput.Trim());
    }

    [Fact]
    public async Task SyncAsync_SetsCommitterIdentityFromOptions()
    {
        // `--author` задаёт только автора. Коммиттера git берёт из
        // user.name/user.email конфигурации, а в контейнере media-storage и на
        // раннере GitHub Actions глобальной идентичности нет — `git commit`
        // падал с «Committer identity unknown» и синк wwwroot не работал нигде,
        // кроме машин разработчиков. Коммиттер обязан приезжать из опций
        // сервиса, как и автор.
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var options = EnabledOptions();
        options.AuthorName = "MARS Bot";
        options.AuthorEmail = "mars-bot@example.test";

        var service = CreateService(options);
        await service.EnsureInitializedAsync(CancellationToken.None);
        await WriteFileAsync("a.txt", "a");

        var result = await service.SyncAsync(
            "committer",
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.True(result.Success, result.Error);

        var log = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["--git-dir", _remote, "log", "-1", "--format=%cn <%ce>"],
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.Equal("MARS Bot <mars-bot@example.test>", log.StandardOutput.Trim());
    }

    [Fact]
    public async Task SyncAsync_RecordsDeletedFiles()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var service = CreateService(EnabledOptions());
        await service.EnsureInitializedAsync(CancellationToken.None);

        var victim = Path.Combine(_workDir, "a.txt");
        await WriteFileAsync("a.txt", "a");
        await service.SyncAsync("add a", cancellationToken: TestContext.Current.CancellationToken);

        File.Delete(victim);
        var result = await service.SyncAsync(
            "remove a",
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.True(result.Success, result.Error);
        Assert.True(result.Committed);

        var log = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["--git-dir", _remote, "log", "-1", "--name-status"],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.Contains("remove a", log.StandardOutput, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetStatusAsync_WhenDisabled_ReportsNotReady()
    {
        Arrange();
        var service = CreateService(new MediaGitOptions { Enabled = false });

        var status = await service.GetStatusAsync(CancellationToken.None);

        Assert.False(status.IsRepositoryReady);
    }

    [Fact]
    public async Task GetStatusAsync_ReportsPendingChanges()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var service = CreateService(EnabledOptions());
        await service.EnsureInitializedAsync(CancellationToken.None);
        await WriteFileAsync("a.txt", "a");

        var status = await service.GetStatusAsync(CancellationToken.None);

        Assert.True(status.IsRepositoryReady);
        Assert.Contains("a.txt", status.PendingPaths, StringComparer.Ordinal);
    }

    [Fact]
    public async Task SyncAsync_ReportsFailureWhenPushRejected()
    {
        // Репозиторий только для чтения: push обязан вернуть ошибку, а не
        // тихо проглотить её — иначе сервис будет считать синхронизацию успешной.
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var service = CreateService(EnabledOptions());
        await service.EnsureInitializedAsync(CancellationToken.None);
        await WriteFileAsync("a.txt", "a");

        // Ломаем remote: переименовываем bare-репозиторий.
        Directory.Move(_remote, _remote + ".moved");

        var result = await service.SyncAsync(
            "will fail",
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.NotNull(result.Error);
    }

    /// <summary>
    /// Частичная синхронизация должна фиксировать и удаления: FileWatcher
    /// передаёт пути из git status, а не из операций хранилища.
    /// </summary>
    [Fact]
    public async Task SyncAsync_WithPathFilter_RecordsDeletedFiles()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var service = CreateService(EnabledOptions());
        await service.EnsureInitializedAsync(CancellationToken.None);

        await WriteFileAsync("Alerts/videos/victim.mp4", "meme");
        var added = await service.SyncAsync(
            "add victim",
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(added.Success, added.Error);

        File.Delete(Path.Combine(_workDir, "Alerts", "videos", "victim.mp4"));

        var result = await service.SyncAsync(
            "remove victim",
            cancellationToken: TestContext.Current.CancellationToken,
            paths: ["Alerts/videos/victim.mp4"]
        );

        Assert.True(result.Success, result.Error);
        Assert.True(result.Committed);

        var remoteFiles = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["--git-dir", _remote, "ls-tree", "-r", "--name-only", "master"],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(remoteFiles.Success, remoteFiles.StandardError);
        Assert.Equal(string.Empty, remoteFiles.StandardOutput.Trim());
    }

    /// <summary>
    /// Переименование приходит из status одним путём. Без старого пути частичный
    /// коммит добавил бы новый файл, но оставил старый в репозитории.
    /// </summary>
    [Fact]
    public async Task GetStatusAsync_ReportsOldAndNewPathsForRename()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var service = CreateService(EnabledOptions());
        await service.EnsureInitializedAsync(CancellationToken.None);

        await WriteFileAsync("Alerts/videos/old.mp4", "meme");
        var added = await service.SyncAsync(
            "add old",
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(added.Success, added.Error);

        File.Move(
            Path.Combine(_workDir, "Alerts", "videos", "old.mp4"),
            Path.Combine(_workDir, "Alerts", "videos", "new.mp4")
        );

        var status = await service.GetStatusAsync(TestContext.Current.CancellationToken);

        Assert.True(status.IsRepositoryReady);
        Assert.Contains("Alerts/videos/old.mp4", status.PendingPaths);
        Assert.Contains("Alerts/videos/new.mp4", status.PendingPaths);
    }

    [Fact]
    public async Task SyncAsync_WithPathFilter_CommitsRenameAsMove()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();
        var service = CreateService(EnabledOptions());
        await service.EnsureInitializedAsync(CancellationToken.None);

        await WriteFileAsync("Alerts/videos/old.mp4", "meme");
        var added = await service.SyncAsync(
            "add old",
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(added.Success, added.Error);

        File.Move(
            Path.Combine(_workDir, "Alerts", "videos", "old.mp4"),
            Path.Combine(_workDir, "Alerts", "videos", "new.mp4")
        );

        var status = await service.GetStatusAsync(TestContext.Current.CancellationToken);
        var result = await service.SyncAsync(
            "rename old to new",
            cancellationToken: TestContext.Current.CancellationToken,
            paths: status.PendingPaths
        );

        Assert.True(result.Success, result.Error);
        Assert.True(result.Committed);

        var remoteFiles = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["--git-dir", _remote, "ls-tree", "-r", "--name-only", "master"],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(remoteFiles.Success, remoteFiles.StandardError);
        Assert.Equal("Alerts/videos/new.mp4", remoteFiles.StandardOutput.Trim());
    }

    /// <summary>
    /// Ignored-каталог (<c>_converted/</c> из .gitignore медиарепозитория) не
    /// должен попадать в pending и не должен валить выборочную синхронизацию:
    /// LibGit2 отдаёт его одной записью с хвостовым слэшем, а проверка
    /// относительных путей считала пустой последний сегмент испорченным путём
    /// и отклоняла весь батч.
    /// </summary>
    [Fact]
    public async Task IgnoredCacheDirectoryDoesNotBreakSelectiveSync()
    {
        Arrange();
        await PrepareWorkingRepositoryAsync();
        await WriteFileAsync(".gitignore", "_converted/\n");
        await WriteFileAsync("Alerts/videos/_converted/cache.mp4", "cache");
        await WriteFileAsync("Alerts/videos/meme.mp4", "meme");

        var service = CreateService(EnabledOptions());
        await service.EnsureInitializedAsync(CancellationToken.None);

        var status = await service.GetStatusAsync(TestContext.Current.CancellationToken);

        Assert.True(status.IsRepositoryReady, status.Error);
        Assert.DoesNotContain(
            status.PendingPaths,
            path => path.Contains("_converted", StringComparison.Ordinal)
        );
        Assert.Contains("Alerts/videos/meme.mp4", status.PendingPaths);

        var result = await service.SyncAsync(
            "sync visible media",
            cancellationToken: TestContext.Current.CancellationToken,
            paths: status.PendingPaths
        );

        Assert.True(result.Success, result.Error);
        Assert.True(result.Committed);

        var remoteFiles = await new GitTestCommandExecutor().RunAsync(
            _root,
            ["--git-dir", _remote, "ls-tree", "-r", "--name-only", "master"],
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.True(remoteFiles.Success, remoteFiles.StandardError);
        Assert.Contains(
            "Alerts/videos/meme.mp4",
            remoteFiles.StandardOutput,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain("cache.mp4", remoteFiles.StandardOutput, StringComparison.Ordinal);
    }
}
