using FFMpegCore;
using MARS.MediaStorage.Application.Media;
using MARS.Shared.Constants.MediaStorage;
using Microsoft.Extensions.Logging;

namespace MARS.MediaStorage.Infrastructure.Media;

/// <summary>
/// Кодирование через ffmpeg: h264 + MP3 для mp4 и libvpx + vorbis для webm.
/// </summary>
/// <remarks>
/// Битрейт видео задан явно и выше порога
/// <see cref="MemeMediaTranscodePolicy.NeedsTranscoding"/>: CRF-кодирование
/// сохраняло исходные 50 kbps, и файл навсегда оставался «требующим перекода».
/// </remarks>
public sealed class FfmpegMediaEncoder(ILogger<FfmpegMediaEncoder> logger) : IMediaEncoder
{
    private const int VideoBitrateKbps = MemeMediaTranscodePolicyConstants.OutputVideoBitrateKbps;

    private const int AudioBitrateKbps = MemeMediaTranscodePolicyConstants.OutputAudioBitrateKbps;

    /// <summary>
    /// Предел текста причины в отчёте: строка идёт в Telegram-дайджест одной
    /// строкой списка и не должна разъезжаться на экран.
    /// </summary>
    private const int MaxFailureDetailLength = 200;

    public async Task<string?> EncodeAsync(
        string sourceFilePath,
        string outputFilePath,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var extension = Path.GetExtension(sourceFilePath);

            await FFMpegArguments
                .FromFileInput(sourceFilePath)
                .OutputToFile(
                    outputFilePath,
                    true,
                    options =>
                    {
                        if (string.Equals(extension, ".webm", StringComparison.OrdinalIgnoreCase))
                        {
                            options
                                .WithVideoCodec("libvpx")
                                .WithAudioCodec("libvorbis")
                                .WithCustomArgument(
                                    $"-b:v {VideoBitrateKbps}k -minrate {VideoBitrateKbps}k -maxrate {VideoBitrateKbps}k -bufsize {VideoBitrateKbps * 2}k"
                                )
                                .WithCustomArgument("-threads 2");
                        }
                        else
                        {
                            options
                                .WithVideoCodec("libx264")
                                .WithAudioCodec("libmp3lame")
                                .WithAudioBitrate(AudioBitrateKbps)
                                .WithCustomArgument(
                                    $"-b:v {VideoBitrateKbps}k -maxrate {VideoBitrateKbps}k -bufsize {VideoBitrateKbps * 2}k"
                                )
                                .WithCustomArgument("-vf fps=30")
                                .WithCustomArgument("-pix_fmt yuv420p")
                                .WithCustomArgument("-preset veryfast")
                                .WithFastStart();
                        }
                    }
                )
                .CancellableThrough(cancellationToken)
                .ProcessAsynchronously();

            if (!File.Exists(outputFilePath))
            {
                return "ffmpeg не создал выходной файл";
            }

            File.SetLastWriteTimeUtc(outputFilePath, DateTime.UtcNow);

            return null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ошибка конвертации видео {FilePath}", sourceFilePath);

            // Без stderr ffmpeg причина сбоя не видна ни в дайджесте, ни в
            // журнале: «ошибка» без текста отправляла искать её в контейнер.
            return $"ffmpeg завершился с ошибкой: {DescribeFailure(ex)}";
        }
    }

    /// <summary>
    /// Последняя содержательная строка stderr ffmpeg: FFMpegCore кладёт вывод
    /// процесса в Message исключения, а первая строка — баннер с версией.
    /// </summary>
    private static string DescribeFailure(Exception exception)
    {
        var lines = (exception.Message ?? string.Empty).Split(
            '\n',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );
        var detail = lines.Length > 0 ? lines[^1] : exception.GetType().Name;

        return detail.Length <= MaxFailureDetailLength ? detail : detail[..MaxFailureDetailLength];
    }
}
