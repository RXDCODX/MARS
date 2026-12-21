using System.Security.Cryptography;
using System.Text;
using MARS.MediaStorage.Application.Extensions;
using MARS.MediaStorage.Application.Media;
using MARS.MediaStorage.Models;
using MARS.Shared.Constants.MediaStorage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace MARS.MediaStorage.Infrastructure.Media;

public class MediaTranscoder(
    IWebHostEnvironment env,
    ILogger<MediaTranscoder> logger,
    IMediaInspector inspector,
    IMediaEncoder encoder
) : IMediaTranscoder
{
    public async Task<TranscodeOutcome> EnsurePlayableAsync(
        string sourceFullPath,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            if (string.IsNullOrWhiteSpace(sourceFullPath) || !File.Exists(sourceFullPath))
            {
                return TranscodeOutcome.Unchanged(sourceFullPath);
            }

            var extension = Path.GetExtension(sourceFullPath);
            var mediaType = await extension.GetFileMediaTypeAsync();

            if (mediaType != MediaType.Video)
            {
                return TranscodeOutcome.Unchanged(sourceFullPath, mediaType);
            }

            var probe = await TryProbeAsync(sourceFullPath, cancellationToken);

            if (probe is null)
            {
                // Сломанный ffprobe — не повод портить файл и не повод помечать
                // его как неконвертируемый: показываем исходник как есть.
                return TranscodeOutcome.Unchanged(sourceFullPath, mediaType);
            }

            var targetPath = MemeMediaTranscodePolicy.GetTargetFilePath(sourceFullPath, mediaType);

            if (
                !MemeMediaTranscodePolicy.NeedsTranscoding(
                    mediaType,
                    probe,
                    Path.GetExtension(targetPath)
                )
            )
            {
                return TranscodeOutcome.Unchanged(sourceFullPath, mediaType, probe);
            }

            var replaceOriginal = MemeMediaTranscodePolicy.CanReplaceOriginal(
                sourceFullPath,
                targetPath
            );
            var cacheFilePath = GetTranscodedCachePath(sourceFullPath);

            if (!replaceOriginal && IsTranscodedVersionReady(sourceFullPath, cacheFilePath))
            {
                await SyncDevelopmentCopyAsync(sourceFullPath, cacheFilePath);

                return TranscodeOutcome.Reused(sourceFullPath, cacheFilePath, probe);
            }

            logger.LogInformation(
                GetConversionMessage(sourceFullPath, mediaType, probe.BitrateKbps)
            );

            var tempFile = GetCacheTempFilePath(sourceFullPath, mediaType);
            var conversionError = await encoder.EncodeAsync(
                sourceFullPath,
                tempFile,
                cancellationToken
            );

            if (conversionError is not null)
            {
                return TranscodeOutcome.Failed(sourceFullPath, probe, conversionError);
            }

            if (replaceOriginal)
            {
                // Аудит №13 отменён осознанно: путь файла должен остаться тем же,
                // иначе пришлось бы править FilePath в БД у мемов и алертов.
                // Замена выполняется перемещением готового temp-файла, поэтому
                // недописанный результат оригинал не перезапишет.
                await MoveWithRetryAsync(tempFile, sourceFullPath, cancellationToken);
                TryDelete(cacheFilePath);

                var replacedProbe = await TryProbeAsync(sourceFullPath, cancellationToken);

                return TranscodeOutcome.Converted(
                    sourceFullPath,
                    sourceFullPath,
                    probe,
                    replacedOriginal: true,
                    replacedProbe?.BitrateKbps,
                    new FileInfo(sourceFullPath).Length
                );
            }

            EnsureDirectoryExists(Path.GetDirectoryName(cacheFilePath));

            await MoveWithRetryAsync(tempFile, cacheFilePath, cancellationToken);
            File.SetLastWriteTimeUtc(cacheFilePath, File.GetLastWriteTimeUtc(sourceFullPath));

            await SyncDevelopmentCopyAsync(sourceFullPath, cacheFilePath);

            var cachedProbe = await TryProbeAsync(cacheFilePath, cancellationToken);

            return TranscodeOutcome.Converted(
                sourceFullPath,
                cacheFilePath,
                probe,
                replacedOriginal: false,
                cachedProbe?.BitrateKbps,
                new FileInfo(cacheFilePath).Length
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Transcode failed for {File}", sourceFullPath);

            return TranscodeOutcome.Failed(
                sourceFullPath,
                new MediaProbeResult(),
                "конвертация завершилась ошибкой"
            );
        }
    }

    private static bool IsTranscodedVersionReady(string sourceFilePath, string cacheFilePath)
    {
        return MediaTranscodePathPolicy.ShouldReuseCache(
            File.Exists(cacheFilePath),
            File.Exists(cacheFilePath)
                ? File.GetLastWriteTimeUtc(cacheFilePath)
                : DateTime.MinValue,
            File.GetLastWriteTimeUtc(sourceFilePath)
        );
    }

    private string GetTranscodedCachePath(string sourceFilePath)
    {
        var root = Path.GetDirectoryName(Path.GetFullPath(sourceFilePath));

        if (string.IsNullOrWhiteSpace(root))
        {
            root = env.WebRootPath;
        }

        return MediaTranscodePathPolicy.GetTranscodedCachePath(
            sourceFilePath,
            Path.Combine(root, MediaTranscodePathPolicyConstants.ConvertedFolderName)
        );
    }

    private string GetCacheTempFilePath(string sourceFilePath, MediaType mediaType)
    {
        // Временный файл пишется в скрытый .tmp: пока ffmpeg не закончил,
        // файл не должен попасть в индекс хранилища, в UI и в автокоммит git.
        var cacheDirectory = Path.GetDirectoryName(GetTranscodedCachePath(sourceFilePath));
        Directory.CreateDirectory(cacheDirectory ?? env.WebRootPath);

        var key = string.Join(
            '|',
            sourceFilePath,
            File.GetLastWriteTimeUtc(sourceFilePath).Ticks,
            mediaType,
            MemeMediaTranscodePolicyConstants.OutputAudioBitrateKbps,
            MemeMediaTranscodePolicyConstants.OutputVideoBitrateKbps
        );
        var hash = Convert
            .ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))
            .ToLowerInvariant();

        var tempDirectory = MediaTranscodePathPolicy.GetTranscodeTempDirectory(
            cacheDirectory ?? env.WebRootPath
        );

        // Каталог .tmp создаётся здесь же: ffmpeg не создаёт родительские
        // каталоги и на отсутствующий путь выходит с "No such file or
        // directory" (exit 254), а File.Move из него уже не найдёт файл.
        // Создание одного _converted выше этого не покрывает.
        Directory.CreateDirectory(tempDirectory);

        var extension = Path.GetExtension(sourceFilePath);

        return Path.Combine(tempDirectory, hash + extension);
    }

    private static string GetConversionMessage(
        string sourceFilePath,
        MediaType mediaType,
        long? bitrateKbps
    )
    {
        var fileName = Path.GetFileName(sourceFilePath);
        var bitrateText = bitrateKbps is > 0 ? $"{bitrateKbps} kbps" : "unknown bitrate";
        var mediaKindText = "видео";
        var result = $"Перекодирую {mediaKindText} {fileName} ({bitrateText}) для Chrome";

        return result;
    }

    private async Task<MediaProbeResult?> TryProbeAsync(
        string filePath,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await inspector.ProbeAsync(filePath, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось прочитать медиаданные {File}", filePath);

            return null;
        }
    }

    private async Task SyncDevelopmentCopyAsync(string sourceFilePath, string targetFilePath)
    {
        try
        {
            // Аудит: TryGetMirroredRandomMemePath всегда возвращал null, поэтому
            // синхронизация dev-копии была no-op. Теперь путь вычисляется, но
            // только в Development — в Production wwwroot и рабочий каталог совпадают.
            var isDevelopment = env.IsDevelopment();
            var mirroredSourcePath = MediaTranscodePathPolicy.GetMirroredWebRootPath(
                sourceFilePath,
                env.WebRootPath,
                isDevelopment
            );
            var mirroredTargetPath = MediaTranscodePathPolicy.GetMirroredWebRootPath(
                targetFilePath,
                env.WebRootPath,
                isDevelopment
            );

            if (!string.IsNullOrWhiteSpace(mirroredTargetPath) && File.Exists(targetFilePath))
            {
                EnsureDirectoryExists(Path.GetDirectoryName(mirroredTargetPath));
                File.Copy(targetFilePath, mirroredTargetPath, true);
                File.SetLastWriteTimeUtc(
                    mirroredTargetPath,
                    File.GetLastWriteTimeUtc(targetFilePath)
                );

                if (
                    !string.IsNullOrWhiteSpace(mirroredSourcePath)
                    && !string.Equals(
                        mirroredSourcePath,
                        mirroredTargetPath,
                        StringComparison.OrdinalIgnoreCase
                    )
                    && File.Exists(mirroredSourcePath)
                )
                {
                    // Устаревшая dev-копия исходника больше не нужна: оригинал
                    // теперь всегда остаётся на диске.
                    File.Delete(mirroredSourcePath);
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogDebug(
                ex,
                "Не удалось синхронизировать dev-копию медиафайла {FilePath}",
                targetFilePath
            );
        }

        await Task.CompletedTask;
    }

    /// <summary>
    /// Перемещение с повтором: файл может быть открыт проигрывателем или OBS.
    /// Без повтора кратковременная блокировка помечала бы файл как неконвертируемый.
    /// </summary>
    private static async Task MoveWithRetryAsync(
        string sourcePath,
        string targetPath,
        CancellationToken cancellationToken
    )
    {
        const int attempts = 3;

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(sourcePath, targetPath, true);

                return;
            }
            catch (IOException) when (attempt < attempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(150 * attempt), cancellationToken);
            }
        }
    }

    private static void TryDelete(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch
        {
            // Устаревший кэш не мешает воспроизведению: его удалит следующий проход.
        }
    }

    private static void EnsureDirectoryExists(string? directoryPath)
    {
        if (!string.IsNullOrWhiteSpace(directoryPath))
        {
            Directory.CreateDirectory(directoryPath);
        }
    }
}
