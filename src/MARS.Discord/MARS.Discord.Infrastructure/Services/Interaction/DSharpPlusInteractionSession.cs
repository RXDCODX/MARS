using System.Diagnostics.CodeAnalysis;
using DSharpPlus.Entities;
using MARS.Discord.Application.Ports;

namespace MARS.Discord.Infrastructure.Services.Interaction;

/// <summary>
/// Обёртка над interaction DSharpPlus: токен и application id остаются внутри
/// объекта interaction и не покидают процесс MARS.Discord.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class DSharpPlusInteractionSession(DiscordInteraction interaction)
    : IDiscordInteractionSession
{
    public Task DeferAsync(CancellationToken cancellationToken) =>
        interaction.DeferAsync(false).WaitAsync(cancellationToken);

    public async Task EditOriginalResponseAsync(string text, CancellationToken cancellationToken)
    {
        var builder = new DiscordWebhookBuilder().WithContent(text);

        await interaction.EditOriginalResponseAsync(builder).WaitAsync(cancellationToken);
    }

    public async Task CreateFollowupFileAsync(
        Stream content,
        string fileName,
        string? caption,
        CancellationToken cancellationToken
    )
    {
        var builder = new DiscordFollowupMessageBuilder();

        if (!string.IsNullOrWhiteSpace(caption))
        {
            builder.WithContent(caption);
        }

        builder.AddFile(string.IsNullOrWhiteSpace(fileName) ? "file" : fileName, content, true);

        await interaction.CreateFollowupMessageAsync(builder).WaitAsync(cancellationToken);
    }
}
