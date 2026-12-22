using System.Diagnostics;
using System.Text;
using FFMpegCore;
using Microsoft.Extensions.Logging;

namespace MARS.Discord.Infrastructure.Services.Media;

/// <summary>
/// Реальный запуск ffmpeg и ffprobe.
/// </summary>
/// <remarks>
/// ffmpeg запускается как процесс напрямую, а не через <c>FFMpegArguments</c>:
/// для нарезки на сегменты нужен <c>-f segment</c> с шаблоном имени, а такой
/// вызов у FFMpegCore 5.4.0 недоступен. ffprobe для длительности по-прежнему
/// читается библиотекой — так же, как в <c>MARS.MediaStorage</c>.
/// </remarks>
public sealed class FfmpegRunner : IFfmpegRunner
{
    private const int MaxCapturedStderr = 4096;

    private readonly ILogger<FfmpegRunner> _logger;

    public FfmpegRunner(ILogger<FfmpegRunner>? logger = null)
    {
        _logger =
            logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<FfmpegRunner>.Instance;
    }

    public async Task<bool> RunAsync(
        string arguments,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var startInfo = new ProcessStartInfo("ffmpeg")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            foreach (var argument in SplitArguments(arguments))
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = Process.Start(startInfo);

            if (process is null)
            {
                _logger.LogWarning("Не удалось запустить ffmpeg");
                return false;
            }

            var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

            await process.WaitForExitAsync(cancellationToken);

            var stderr = await stderrTask;
            await stdoutTask;

            if (stderr.Length > MaxCapturedStderr)
            {
                stderr = stderr[..MaxCapturedStderr];
            }

            if (process.ExitCode != 0)
            {
                _logger.LogWarning(
                    "ffmpeg завершился с кодом {ExitCode}: {Stderr}",
                    process.ExitCode,
                    stderr
                );
                return false;
            }

            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка запуска ffmpeg");
            return false;
        }
    }

    public async Task<TimeSpan> GetDurationAsync(
        string path,
        CancellationToken cancellationToken = default
    )
    {
        var duration = TimeSpan.Zero;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var analysis = await FFProbe.AnalyseAsync(path, cancellationToken: cancellationToken);
            duration = analysis.Duration;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Best-effort probe: длительность неизвестна, если ffprobe недоступен.
            _logger.LogDebug(ex, "Не удалось получить длительность файла {Path}", path);
            duration = TimeSpan.Zero;
        }

        return duration;
    }

    /// <summary>
    /// Аргументы разбираются по пробелам с сохранением кучек в кавычках:
    /// <c>-vf scale='min(1280,iw)':...</c> содержит пробел, и наивное
    /// разбиение порвало бы фильтр на три аргумента.
    /// </summary>
    private static IEnumerable<string> SplitArguments(string arguments)
    {
        var current = new System.Text.StringBuilder();
        var quote = '\0';

        foreach (var symbol in arguments)
        {
            if (quote != '\0')
            {
                if (symbol == quote)
                {
                    quote = '\0';
                }
                else
                {
                    current.Append(symbol);
                }
            }
            else if (symbol == '"' || symbol == '\'')
            {
                quote = symbol;
            }
            else if (char.IsWhiteSpace(symbol))
            {
                if (current.Length > 0)
                {
                    yield return current.ToString();
                    current.Clear();
                }
            }
            else
            {
                current.Append(symbol);
            }
        }

        if (current.Length > 0)
        {
            yield return current.ToString();
        }
    }
}
