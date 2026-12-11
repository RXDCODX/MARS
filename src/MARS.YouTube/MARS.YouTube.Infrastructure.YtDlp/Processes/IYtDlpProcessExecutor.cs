namespace MARS.YouTube.Infrastructure.YtDlp.Processes;

/// <summary>
/// Подменяемая граница запуска yt-dlp: тесты не стартуют реальный процесс.
/// </summary>
public interface IYtDlpProcessExecutor
{
    Task<YtDlpProcessResult> ExecuteAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken
    );
}
