namespace MARS.YouTube.Infrastructure.YtDlp.Binaries;

/// <summary>
/// HTTP-загрузчик бинаря. Подменяется в тестах, чтобы не ходить в сеть.
/// </summary>
public interface IYtDlpBinaryDownloader
{
    Task DownloadAsync(Uri source, string destinationPath, CancellationToken cancellationToken);
}
