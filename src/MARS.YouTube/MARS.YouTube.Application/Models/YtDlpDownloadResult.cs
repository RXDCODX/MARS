namespace MARS.YouTube.Application.Models;

/// <summary>
/// Результат скачивания: файл во временном каталоге и фактические метаданные.
/// </summary>
public sealed record YtDlpDownloadResult(
    string FilePath,
    string DirectoryPath,
    string Title,
    string FormatId
);
