using MARS.MediaStorage.Application.Media;
using MARS.MediaStorage.Application.RandomMemes;
using MARS.MediaStorage.Domain.Entities;
using MARS.MediaStorage.Models;

namespace MARS.MediaStorage.Infrastructure.Media;

/// <summary>
/// Выдаёт следующий звук очереди и подготавливает его для overlay. Перекод при
/// показе фиксируется в журнале дайджеста, а не уходит отдельным сообщением:
/// иначе стрим с несовместимым файлом снова заваливал бы Telegram.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class RandomMemePlaybackService(
    IRandomMemeService memeService,
    MemeMediaPreparationService preparationService,
    IMemeTranscodeDigestRepository digestRepository,
    ILogger<RandomMemePlaybackService> logger
) : IRandomMemePlaybackService
{
    public async Task<MediaInfo?> GetNextPreparedMediaAsync(
        string folderPath,
        string? displayName,
        CancellationToken cancellationToken = default
    )
    {
        var memeOrder = await memeService.GetNextMemeOrderAsync(folderPath, cancellationToken);
        if (memeOrder?.Type is null)
        {
            return null;
        }

        var normalizedFolder = MediaPath.Normalize(memeOrder.Type.FolderPath);
        var normalizedFile = MediaPath.Normalize(memeOrder.FilePath);
        var sourcePath = normalizedFile.StartsWith(
            normalizedFolder + "/",
            StringComparison.OrdinalIgnoreCase
        )
            ? normalizedFile
            : MediaPath.Combine(normalizedFolder, normalizedFile);

        var prepared = await preparationService.PrepareAsync(
            sourcePath,
            displayName,
            cancellationToken
        );

        if (!prepared.FileExists || prepared.Media is null)
        {
            logger.LogWarning(
                "Файл из очереди {FolderPath} не найден или не подготовлен: {FilePath}",
                folderPath,
                sourcePath
            );
            return null;
        }

        if (prepared.Transcode is { WasTranscoded: true } outcome)
        {
            await RecordConversionAsync(memeOrder, outcome, cancellationToken);
        }

        return prepared.Media;
    }

    private async Task RecordConversionAsync(
        MemeOrder memeOrder,
        TranscodeOutcome outcome,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await digestRepository.AddAsync(
                new MemeTranscodeConversion
                {
                    FilePath = memeOrder.FilePath,
                    Origin = MemeTranscodeOrigin.Playback,
                    Succeeded = outcome.Error is null,
                    ReplacedOriginal = outcome.ReplacedOriginal,
                    Error = outcome.Error,
                    SourceBitrateKbps = outcome.SourceProbe.BitrateKbps,
                    OutputBitrateKbps = outcome.OutputBitrateKbps,
                    OutputSizeBytes = outcome.OutputSizeBytes,
                    OccurredAtUtc = DateTimeOffset.UtcNow,
                },
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Не удалось записать событие перекодирования при показе {FilePath}",
                memeOrder.FilePath
            );
        }
    }
}
