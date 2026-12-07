using MARS.Alerts.Application.TwitchRewards.Services;
using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using MARS.Twitch.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace MARS.Alerts.Application.TwitchRewards.Listeners;

/// <summary>
/// Показывает подсвеченное сообщение чата в оверлее Highlite.
/// </summary>
/// <remarks>
/// <para>
/// В монолите у подсветки был обработчик <c>HighlitedMessage</c>, но вызова у
/// него не было ни одного: событие не доходило до оверлея при любом состоянии
/// остальных сервисов. Здесь триггером служит уже существующий на проводе
/// признак <see cref="ChatEventMessageEvent.IsHighlighted"/>: его заполняет
/// <c>TwitchMessagesPublisher</c> из TwitchLib, отдельных подписок не нужно.
/// </para>
/// <para>
/// Фильтр намеренно только <see cref="ChatEventMessageEvent.IsHighlighted"/>,
/// без проверки VIP/модератора из монолита: признак уже означает, что сообщение
/// подсвечено (Twitch выставляет его на «Highlight My Message» и ручную
/// подсветку), а ролевой фильтр отбрасывал бы подсветку обычного зрителя.
/// </para>
/// <para>
/// RickRoll сохранён как в монолите: с вероятностью из конфигурации вместо
/// подсвеченного сообщения уходит обычный алерт. Проверка «а не RickRoll ли
/// это» — на стороне <see cref="RickRollerService"/>, а отправка Highlite
/// становится колбэком.
/// </para>
/// </remarks>
public sealed class HighlightedChatMessageListener(
    ILogger<HighlightedChatMessageListener> logger,
    IHubContext<AlertsHub, IAlertsHub> hubContext,
    RickRollerService rickRoller
) : MarsEventListener<ChatEventMessageEvent>
{
    public override async Task Handle(
        ChatEventMessageEvent message,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!message.IsHighlighted)
        {
            return;
        }

        logger.LogDebug(
            "Highlighted chat message {MessageId} from {UserName}",
            message.Id,
            message.UserName
        );

        var user = ToUser(message);
        var color = string.IsNullOrWhiteSpace(message.ChatColor)
            ? "#ffffff"
            : message.ChatColor;

        await rickRoller.TryRickRollAsync(
            user,
            () =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                return hubContext.Clients.All.Highlite(
                    new HighliteEvent
                    {
                        Id = message.Id,
                        Message = message,
                        Color = color,
                    }
                );
            }
        );
    }

    /// <summary>
    /// Пользователь в форме, которую ждёт <see cref="RickRollerService"/>.
    /// </summary>
    private static TwitchUserDto ToUser(ChatEventMessageEvent message) =>
        new()
        {
            TwitchId = message.UserId,
            UserLogin = message.UserName,
            DisplayName = string.IsNullOrWhiteSpace(message.DisplayName)
                ? message.UserName
                : message.DisplayName,
            ChatColor = message.ChatColor,
            IsModerator = message.IsModerator,
            IsVip = message.IsVip,
        };
}
