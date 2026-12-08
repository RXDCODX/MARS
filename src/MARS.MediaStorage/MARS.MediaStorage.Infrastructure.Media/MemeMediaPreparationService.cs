using MARS.MediaStorage.Application.Extensions;
using MARS.MediaStorage.Application.Media;
using MARS.MediaStorage.Models;
using Microsoft.AspNetCore.Hosting;

namespace MARS.MediaStorage.Infrastructure.Media;

/// <summary>
/// Подготовка файла мема к показу: решить, нужен ли перекод, и перекодировать.
/// </summary>
/// <remarks>
/// Решение о перекоде принимает <see cref="MediaTranscoder"/> по той же
/// политике: раньше здесь был свой <c>NeedsTranscoding</c> (битрейт или VFR или
/// кодек), а в транскодере — только битрейт, и файл с «неправильным» кодеком
/// молча оставался непреобразованным.
/// <para>
/// Отчёт о перекоде больше не собирается здесь: вызывающий получает
/// <see cref="MemeMediaPreparationResult.Transcode"/> и решает, что с ним делать.
/// </para>
/// </remarks>
public sealed class MemeMediaPreparationService(
    IWebHostEnvironment environment,
    IMediaTranscoder transcoder,
    ILogger<MemeMediaPreparationService> logger
)
{
    public async Task<MemeMediaPreparationResult> PrepareAsync(
        string? relativeFilePath,
        string? displayName = null,
        CancellationToken cancellationToken = default
    )
    {
        var result = MemeMediaPreparationResult.Missing();

        if (string.IsNullOrWhiteSpace(relativeFilePath))
        {
            return result;
        }

        var sourcePath = ResolveFullPath(relativeFilePath);

        // File.Exists ложно для каталога: записи вида Alerts/random_meme/.git
        // больше не попадают в журнал как «файлы не найдены».
        if (!File.Exists(sourcePath))
        {
            return result;
        }

        var extension = Path.GetExtension(sourcePath);
        var mediaType = await extension.GetFileMediaTypeAsync();

        // Звук и картинки не перекодируются, поэтому ffprobe для них не нужен:
        // это сотни процессов на каждом проходе.
        if (mediaType != MediaType.Video)
        {
            return MemeMediaPreparationResult.Ready(BuildMediaInfo(sourcePath, displayName), null);
        }

        var outcome = await transcoder.EnsurePlayableAsync(sourcePath, cancellationToken);

        result = MemeMediaPreparationResult.Ready(
            BuildMediaInfo(outcome.PlayablePath, displayName),
            outcome
        );

        logger.LogDebug(
            "Мем {FilePath} подготовлен: transcode={Transcoded}, replaced={Replaced}, итог {PlayablePath}",
            relativeFilePath,
            outcome.WasTranscoded,
            outcome.ReplacedOriginal,
            outcome.PlayablePath
        );

        return result;
    }

    private string ResolveFullPath(string relativeFilePath)
    {
        return Path.IsPathRooted(relativeFilePath)
            ? relativeFilePath
            : Path.Combine(environment.WebRootPath, MediaPath.Normalize(relativeFilePath));
    }

    private MediaInfo BuildMediaInfo(string fullPath, string? displayName)
    {
        return new MediaInfo
        {
            FileInfo = new MediaFileInfo
            {
                Extension = Path.GetExtension(fullPath),
                Type = Path.GetExtension(fullPath).GetFileMediaType(),
                FileName = Path.GetFileName(fullPath),
                FilePath = BuildWebPath(fullPath),
                IsLocalFile = true,
            },
            MetaInfo = new MediaMetaInfo
            {
                DisplayName = displayName ?? string.Empty,
                IsLooped = false,
            },
            PositionInfo = new MediaPositionInfo
            {
                Height = 400,
                Width = 400,
                IsProportion = true,
                IsResizeRequires = true,
            },
            StylesInfo = new MediaStylesInfo { IsBorder = false },
            TextInfo = new MediaTextInfo(),
        };
    }

    private string BuildWebPath(string fullPath)
    {
        return "/"
            + Path.GetRelativePath(environment.WebRootPath, Path.GetFullPath(fullPath))
                .Replace('\\', '/');
    }
}
