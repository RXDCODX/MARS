namespace MARS.YouTube.Application.Ports;

/// <summary>
/// Устанавливает zip-плагин PO token в каталог плагинов yt-dlp.
/// </summary>
public interface IYtDlpPluginInstaller
{
    Task EnsureInstalledAsync(CancellationToken cancellationToken);
}
