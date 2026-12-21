using MARS.YouTube.Application.Cookies;

namespace MARS.YouTube.Application.Ports;

/// <summary>
/// Управляемое состояние cookies в памяти и пересборка общего активного файла в tmpfs.
/// </summary>
public interface IManagedCookieRuntime
{
    ManagedCookiesSnapshot GetSnapshot();

    CookieSourceResolution Resolve();

    /// <summary>
    /// Загружает строки из БД, расшифровывает их и атомарно пересобирает активный файл.
    /// </summary>
    Task RefreshAsync(CancellationToken cancellationToken);

    void MarkDatabaseUnavailable();
}
