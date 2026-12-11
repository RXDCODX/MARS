namespace MARS.YouTube.Infrastructure.YtDlp.Binaries;

/// <summary>
/// Проверка скачанного бинаря через <c>--version</c>.
/// </summary>
public interface IYtDlpBinaryValidator
{
    /// <summary>Версия бинаря или <c>null</c>, если файл не запускается.</summary>
    Task<string?> GetVersionAsync(string binaryPath, CancellationToken cancellationToken);
}
