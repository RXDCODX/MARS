using System.Globalization;
using MARS.Shared.Kernel.Observability;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.PyroAlerts;
using MARS.Telegram.Infrastructure.MTProto.BotService;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TL;

namespace MARS.Telegram.Infrastructure.MTProto.PyroAlerts;

/// <summary>
/// Реагирует на вход, выход и кик в донатном чате.
/// </summary>
/// <remarks>
/// Событие приходит только администраторам канала, поэтому синхронизация
/// состава всё равно остаётся источником истины: событие ускоряет реакцию, а не
/// заменяет сверку.
/// </remarks>
public sealed class PyroAlertsMembershipEventHandler(
    IOptions<TelegramConfiguration> options,
    PyroAlertsAccessService accessService,
    IBusinessActivityLogger activityLogger,
    ILogger<PyroAlertsMembershipEventHandler> logger
) : ITelegramChatMembershipHandler
{
    public async Task HandleAsync(
        UpdateChannelParticipant update,
        CancellationToken cancellationToken
    )
    {
        if (options.Value.PyroAlertsChatId is not { } configuredChatId)
        {
            return;
        }

        if (PyroAlertsChatId.ToNative(configuredChatId) != update.channel_id)
        {
            return;
        }

        var isMember = !IsLeft(update.new_participant);

        try
        {
            await accessService.ApplyMembershipAsync(
                update.user_id,
                name: null,
                isMember,
                cancellationToken
            );

            activityLogger.Log(
                new BusinessActivity
                {
                    Category = "pyro-alerts",
                    Action = isMember ? "member-joined" : "member-left",
                    Summary = isMember
                        ? "Участник вошёл в донатный чат"
                        : "Участник покинул донатный чат",
                    ActorType = "user",
                    ActorId = update.user_id.ToString(CultureInfo.InvariantCulture),
                    Platform = "telegram",
                    SubjectType = "pyro-alerts-chat",
                }
            );
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "PyroAlerts: не удалось обновить членство пользователя {UserId}",
                update.user_id
            );
        }
    }

    private static bool IsLeft(ChannelParticipantBase? participant) =>
        participant switch
        {
            null => true,
            ChannelParticipantLeft => true,
            ChannelParticipantBanned banned => banned.flags.HasFlag(
                ChannelParticipantBanned.Flags.left
            ),
            _ => false,
        };
}
