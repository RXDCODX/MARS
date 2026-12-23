using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;

namespace MARS.Alerts.Application.TwitchMessages;

/// <summary>
/// Wolverine listener обычных сообщений чата Twitch.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class TwitchMessagesListener(ILogger<TwitchMessagesListener> logger)
    : MarsEventListener<ChatEventMessageEvent>
{
    protected override Task HandleCore(
        ChatEventMessageEvent message,
        CancellationToken cancellationToken
    ) => OnMessageReceivedAsync(message, cancellationToken);

    /// <summary>Точка расширения для последующей обработки обычного сообщения чата.</summary>
    protected virtual Task OnMessageReceivedAsync(
        ChatEventMessageEvent message,
        CancellationToken ct
    )
    {
        logger.LogDebug("Twitch chat message received from {UserName}", message.UserName);

        return Task.CompletedTask;
    }
}
