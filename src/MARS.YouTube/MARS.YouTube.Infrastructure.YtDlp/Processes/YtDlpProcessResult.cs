namespace MARS.YouTube.Infrastructure.YtDlp.Processes;

/// <summary>
/// Результат запуска внешнего процесса.
/// </summary>
public sealed record YtDlpProcessResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    bool TimedOut
);
