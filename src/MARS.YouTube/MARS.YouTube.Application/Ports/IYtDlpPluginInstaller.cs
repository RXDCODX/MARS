namespace MARS.YouTube.Application.Ports;

/// <summary>
/// Устанавливает плагины yt-dlp (сейчас yt-dlp-yandex-music) в каталог плагинов.
/// </summary>
public interface IYtDlpPluginInstaller
{
    Task EnsureInstalledAsync(CancellationToken cancellationToken);
}
