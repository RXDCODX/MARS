using MARS.Discord.Application.Ports;

namespace MARS.Discord.Integration.Tests.Fakes;

internal sealed class FakeInteractionSession : IDiscordInteractionSession
{
    public Exception? EditFailure { get; set; }

    public int DeferCalls { get; private set; }

    public List<string> EditedTexts { get; } = [];

    public List<(string FileName, string? Caption, byte[] Content)> Followups { get; } = [];

    public Task DeferAsync(CancellationToken cancellationToken)
    {
        DeferCalls++;
        return Task.CompletedTask;
    }

    public Task EditOriginalResponseAsync(string text, CancellationToken cancellationToken)
    {
        if (EditFailure is not null)
        {
            return Task.FromException(EditFailure);
        }

        EditedTexts.Add(text);
        return Task.CompletedTask;
    }

    public async Task CreateFollowupFileAsync(
        Stream content,
        string fileName,
        string? caption,
        CancellationToken cancellationToken
    )
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        Followups.Add((fileName, caption, buffer.ToArray()));
    }
}
