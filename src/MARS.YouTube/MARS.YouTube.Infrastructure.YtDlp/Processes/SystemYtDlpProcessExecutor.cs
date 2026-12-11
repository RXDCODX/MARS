using System.ComponentModel;
using System.Diagnostics;
using MARS.YouTube.Application;
using Microsoft.Extensions.Logging;

namespace MARS.YouTube.Infrastructure.YtDlp.Processes;

/// <summary>
/// Запускает yt-dlp без shell, с раздельными потоками и убийством дерева
/// процессов по таймауту или отмене запроса.
/// </summary>
public sealed class SystemYtDlpProcessExecutor(ILogger<SystemYtDlpProcessExecutor> logger)
    : IYtDlpProcessExecutor
{
    public async Task<YtDlpProcessResult> ExecuteAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken
    )
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };

        try
        {
            if (!process.Start())
            {
                throw YtDlpException.BinaryUnavailable($"Failed to start {fileName}.");
            }
        }
        catch (Win32Exception exception)
        {
            throw YtDlpException.BinaryUnavailable(
                "yt-dlp process could not be started.",
                exception
            );
        }

        // Оба потока читаются параллельно: переполненный буфер stderr иначе
        // заблокировал бы процесс, и WaitForExit ждал бы вечно.
        var standardOutput = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var standardError = process.StandardError.ReadToEndAsync(CancellationToken.None);

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken
        );
        timeoutSource.CancelAfter(timeout);

        var timedOut = false;

        try
        {
            await process.WaitForExitAsync(timeoutSource.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            timedOut = true;
            Kill(process);
        }
        catch (OperationCanceledException)
        {
            Kill(process);
            throw;
        }

        if (timedOut)
        {
            try
            {
                await process.WaitForExitAsync(CancellationToken.None);
            }
            catch (InvalidOperationException)
            {
                // Процесс уже завершился между Kill и ожиданием.
            }

            logger.LogWarning(
                "yt-dlp exceeded the timeout of {TimeoutSeconds} seconds and was killed.",
                timeout.TotalSeconds
            );
        }

        return new YtDlpProcessResult(
            timedOut ? -1 : process.ExitCode,
            await standardOutput,
            await standardError,
            timedOut
        );
    }

    private static void Kill(Process process)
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
            // Процесс завершился сам, пока мы его убивали.
        }
        catch (Win32Exception)
        {
            // Прав на kill не хватило: процесс всё равно завершится по своей воле.
        }
    }
}
