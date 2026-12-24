using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Infrastructure.YtDlp.Cookies;

/// <summary>
/// Держит актуальный снимок управляемых cookies и атомарно пересобирает общий
/// активный Netscape-файл в tmpfs. Обычный запуск yt-dlp читает снимок из памяти
/// и не обращается к БД.
/// </summary>
public sealed class ManagedCookieRuntime(
    IManagedCookieStore store,
    ICookiePayloadProtector protector,
    IOptions<YouTubeOptions> options,
    ILogger<ManagedCookieRuntime> logger,
    ICookieProbeTargetStore? probeTargetStore = null
) : IManagedCookieRuntime, ICookieSourceResolver
{
    private const string StorageUnavailableMessage =
        "Хранилище управляемых cookies недоступно. Cookies будут загружены автоматически после восстановления БД.";

    private readonly YouTubeOptions _options = options.Value;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly Lock _stateLock = new();

    private ManagedCookiesSnapshot _snapshot = CreateInitialSnapshot(options.Value);

    public ManagedCookiesSnapshot GetSnapshot()
    {
        lock (_stateLock)
        {
            return _snapshot;
        }
    }

    public CookieSourceResolution Resolve()
    {
        var snapshot = GetSnapshot();

        if (snapshot.HasManagedRows)
        {
            return
                snapshot.ActiveFileReady
                && snapshot.HasUsableManagedRows
                && File.Exists(_options.ActiveManagedCookiesFile)
                ? new CookieSourceResolution(
                    CookieSourceKind.Managed,
                    _options.ActiveManagedCookiesFile
                )
                : new CookieSourceResolution(CookieSourceKind.Unavailable, null);
        }

        if (snapshot.EnvironmentFallbackConfigured)
        {
            return new CookieSourceResolution(
                CookieSourceKind.Environment,
                snapshot.EnvironmentCookiesFile
            );
        }

        return new CookieSourceResolution(CookieSourceKind.None, null);
    }

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        await _refreshLock.WaitAsync(cancellationToken);

        try
        {
            var rows = await store.LoadAllAsync(cancellationToken);
            var states = new List<ManagedCookieProviderState>();
            var jars = new List<string>();
            var hasManagedRows = rows.Count > 0;

            foreach (var provider in Enum.GetValues<CookieProvider>())
            {
                var row = rows.FirstOrDefault(item => item.Provider == provider);

                if (row is null)
                {
                    states.Add(ManagedCookieProviderState.Empty(provider));
                    continue;
                }

                var plaintext = protector.Unprotect(provider, row.EncryptedPayload);
                var decryptable = plaintext is not null;

                if (plaintext is not null)
                {
                    jars.Add(plaintext);
                }

                states.Add(
                    new ManagedCookieProviderState(
                        provider,
                        true,
                        decryptable,
                        row.Revision,
                        row.CookieCount,
                        row.Domains,
                        row.UpdatedAtUtc,
                        row.VerifiedAtUtc,
                        row.VerificationStatus,
                        row.VerificationMessage
                    )
                );
            }

            var combined = NetscapeCookieJar.Combine(jars);
            var activeReady = false;

            if (combined.Length > 0)
            {
                await WriteActiveFileAtomicAsync(combined, cancellationToken);
                activeReady = true;
            }
            else
            {
                DeleteActiveFileBestEffort();
            }

            var probeTargetCounts = await LoadProbeTargetCountsAsync(cancellationToken);
            var snapshot = new ManagedCookiesSnapshot(
                true,
                null,
                states,
                hasManagedRows,
                jars.Count > 0,
                activeReady,
                _options.HasCookies,
                _options.HasCookies ? _options.CookiesFile.Trim() : null,
                probeTargetCounts
            );

            lock (_stateLock)
            {
                _snapshot = snapshot;
            }
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public void MarkDatabaseUnavailable()
    {
        lock (_stateLock)
        {
            _snapshot = _snapshot with
            {
                DatabaseAvailable = false,
                DatabaseMessage = StorageUnavailableMessage,
            };
        }
    }

    private async Task WriteActiveFileAtomicAsync(
        string content,
        CancellationToken cancellationToken
    )
    {
        EnsurePrivateDirectory();
        var targetPath = _options.ActiveManagedCookiesFile;
        var temporaryPath = targetPath + ".tmp-" + Guid.NewGuid().ToString("N");

        try
        {
            await using (
                var stream = new FileStream(
                    temporaryPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    4096,
                    FileOptions.Asynchronous | FileOptions.WriteThrough
                )
            )
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(content);
                await stream.WriteAsync(bytes, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            // yt-dlp при завершении пересохраняет --cookies файл, поэтому владельцу
            // нужна запись (0600 в приватном каталоге 0700).
            SetFileMode(temporaryPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            File.Move(temporaryPath, targetPath, overwrite: true);
        }
        catch
        {
            // Ошибка записи cookies-файла: убираем временный файл и пробрасываем.
            TryDeleteFile(temporaryPath);
            throw;
        }
    }

    private void EnsurePrivateDirectory() => EnsurePrivateDirectory(_options);

    internal static void EnsurePrivateDirectory(YouTubeOptions options)
    {
        if (!Directory.Exists(options.CookiesDirectory))
        {
            Directory.CreateDirectory(options.CookiesDirectory);
        }

        if (!Directory.Exists(options.PrivateCookiesDirectory))
        {
            Directory.CreateDirectory(options.PrivateCookiesDirectory);
        }

        SetDirectoryMode(
            options.PrivateCookiesDirectory,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
        );
    }

    private void DeleteActiveFileBestEffort()
    {
        var targetPath = _options.ActiveManagedCookiesFile;

        if (!File.Exists(targetPath))
        {
            return;
        }

        try
        {
            File.Delete(targetPath);
        }
        catch (IOException exception)
        {
            logger.LogWarning(exception, "Не удалось удалить неактуальный активный файл cookies.");
        }
        catch (UnauthorizedAccessException exception)
        {
            logger.LogWarning(exception, "Не удалось удалить неактуальный активный файл cookies.");
        }
    }

    internal static void SetDirectoryMode(string path, UnixFileMode mode)
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS())
        {
            return;
        }

        try
        {
            File.SetUnixFileMode(path, mode);
        }
        catch (IOException)
        {
            // Ошибка прав не должна ронять сервис; файл всё равно лежит только в tmpfs.
        }
        catch (UnauthorizedAccessException)
        {
            // См. выше.
        }
    }

    internal static void SetFileMode(string path, UnixFileMode mode)
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS())
        {
            return;
        }

        try
        {
            File.SetUnixFileMode(path, mode);
        }
        catch (IOException)
        {
            // См. выше.
        }
        catch (UnauthorizedAccessException)
        {
            // См. выше.
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Временный файл в tmpfs уберёт следующая попытка.
        }
        catch (UnauthorizedAccessException)
        {
            // См. выше.
        }
    }

    private async Task<IReadOnlyDictionary<CookieProvider, int>> LoadProbeTargetCountsAsync(
        CancellationToken cancellationToken
    )
    {
        if (probeTargetStore is null)
        {
            return EmptyProbeTargetCounts();
        }

        try
        {
            var loaded = await probeTargetStore.GetCountsAsync(cancellationToken);

            return Enum.GetValues<CookieProvider>()
                .ToDictionary(provider => provider, provider => loaded.GetValueOrDefault(provider));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Не удалось загрузить счётчики canary-целей cookies.");

            return EmptyProbeTargetCounts();
        }
    }

    private static IReadOnlyDictionary<CookieProvider, int> EmptyProbeTargetCounts() =>
        Enum.GetValues<CookieProvider>().ToDictionary(provider => provider, _ => 0);

    private static ManagedCookiesSnapshot CreateInitialSnapshot(YouTubeOptions options)
    {
        var providers = Enum.GetValues<CookieProvider>()
            .Select(ManagedCookieProviderState.Empty)
            .ToList();

        return new ManagedCookiesSnapshot(
            false,
            StorageUnavailableMessage,
            providers,
            false,
            false,
            false,
            options.HasCookies,
            options.HasCookies ? options.CookiesFile.Trim() : null,
            EmptyProbeTargetCounts()
        );
    }
}
