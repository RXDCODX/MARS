using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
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
public sealed partial class FfmpegRunner : IFfmpegRunner
{
    private const int MaxCapturedStderr = 4096;
    private const int StreamBufferSize = 4096;

    private readonly ILogger<FfmpegRunner> _logger;
    private readonly string _executable;

    public FfmpegRunner(ILogger<FfmpegRunner>? logger = null)
        : this(logger, "ffmpeg") { }

    internal FfmpegRunner(ILogger<FfmpegRunner>? logger, string executable)
    {
        _logger =
            logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<FfmpegRunner>.Instance;
        _executable = executable;
    }

    public async Task<bool> RunAsync(
        string arguments,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var startInfo = new ProcessStartInfo(_executable)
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

            // stdout ffmpeg не нужен, но его поток обязан вычитываться: иначе
            // заполненный pipe остановит процесс. stderr храним только хвостом,
            // чтобы длинный вывод не съел память.
            var stdoutTask = DrainAsync(process.StandardOutput);
            var stderrTask = ReadTailAsync(process.StandardError, MaxCapturedStderr);

            try
            {
                await process.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                KillProcessTree(process);
                await ObserveReadTasksAsync(stdoutTask, stderrTask);
                throw;
            }

            await Task.WhenAll(stdoutTask, stderrTask);
            var stderr = await stderrTask;

            // ffmpeg печатает входной URL (включая query/credentials) в stderr,
            // поэтому перед логом вырезаем учётные данные, query-строку и
            // заголовки Authorization.
            stderr = SanitizeStderr(stderr);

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
    /// Убирает из stderr ffmpeg учётные данные в URL, query-строки и заголовки
    /// Authorization, чтобы временные/подписанные ссылки и токены не попадали в
    /// логи.
    /// </summary>
    internal static string SanitizeStderr(string stderr)
    {
        if (string.IsNullOrEmpty(stderr))
        {
            return stderr;
        }

        stderr = AuthorizationHeaderRegex().Replace(stderr, "${prefix}<redacted>");
        stderr = AuthorizationSchemeRegex().Replace(stderr, "${scheme} <redacted>");
        stderr = CredentialsInUrlRegex().Replace(stderr, "${scheme}://<credentials>@");
        stderr = QueryStringRegex().Replace(stderr, string.Empty);

        return stderr;
    }

    [GeneratedRegex(@"(?im)(?<prefix>\bauthorization\s*:\s*)[^\r\n]+")]
    private static partial Regex AuthorizationHeaderRegex();

    [GeneratedRegex(@"(?i)\b(?<scheme>bearer|basic)\s+[A-Za-z0-9._~+/=-]+")]
    private static partial Regex AuthorizationSchemeRegex();

    [GeneratedRegex(@"(?i)(?<scheme>[a-z][a-z0-9+.-]*)://[^/\s@]+@")]
    private static partial Regex CredentialsInUrlRegex();

    [GeneratedRegex(@"\?[^\s""'<>]+")]
    private static partial Regex QueryStringRegex();

    private static async Task DrainAsync(StreamReader reader)
    {
        var buffer = new char[StreamBufferSize];

        while (await reader.ReadAsync(buffer.AsMemory(), CancellationToken.None) > 0) { }
    }

    private static async Task<string> ReadTailAsync(StreamReader reader, int maxLength)
    {
        var buffer = new char[StreamBufferSize];
        var tail = new StringBuilder();

        while (true)
        {
            var read = await reader.ReadAsync(buffer.AsMemory(), CancellationToken.None);
            if (read == 0)
            {
                break;
            }

            tail.Append(buffer, 0, read);

            if (tail.Length > maxLength)
            {
                tail.Remove(0, tail.Length - maxLength);
            }
        }

        return tail.ToString();
    }

    private static void KillProcessTree(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
            // Процесс уже завершился — убивать нечего.
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Нет прав или процесс недоступен — очистка best-effort.
        }
        catch (NotSupportedException)
        {
            // Платформа не поддерживает kill tree — очистка best-effort.
        }
    }

    private static async Task ObserveReadTasksAsync(params Task[] tasks)
    {
        try
        {
            await Task.WhenAll(tasks);
        }
        catch (Exception)
        {
            // Процесс уже убит, pipe закрываются; ошибки чтения при отмене не важны.
        }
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
