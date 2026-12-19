using MARS.YouTube.Infrastructure.YtDlp.Processes;

namespace MARS.YouTube.Tests.Fakes;

internal sealed class FakeYtDlpProcessExecutor : IYtDlpProcessExecutor
{
    public YtDlpProcessResult Result { get; set; } = new(0, "{}", string.Empty, false);

    public List<string> LastArguments { get; } = [];

    public string? LastFileName { get; private set; }

    public int Calls { get; private set; }

    /// <summary>Позволяет тесту создать файлы, которые обычно пишет yt-dlp.</summary>
    public Action<IReadOnlyList<string>>? OnExecute { get; set; }

    public Func<int, IReadOnlyList<string>, YtDlpProcessResult>? ResultByCall { get; set; }

    public Task<YtDlpProcessResult> ExecuteAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken
    )
    {
        LastFileName = fileName;
        LastArguments.AddRange(arguments);
        Calls += 1;
        OnExecute?.Invoke(arguments);

        return Task.FromResult(ResultByCall?.Invoke(Calls, arguments) ?? Result);
    }
}
