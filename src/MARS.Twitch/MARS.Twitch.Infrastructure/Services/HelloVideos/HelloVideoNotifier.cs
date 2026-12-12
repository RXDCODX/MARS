using Grpc.Core;
using MARS.MediaStorage.Models;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Contracts.Messaging;
using MARS.Twitch.Models;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace MARS.Twitch.Infrastructure.Services.HelloVideos;

/// <summary>
/// Публикует запрос показа приветственного видео в MARS.Alerts.
/// </summary>
/// <remarks>
/// <para>
/// Это отдельное событие, а не общий <see cref="RewardRedeemedEvent"/>:
/// hello-video — единственный медиа-сценарий, которому нужен ack, а общий
/// reward-поток обслуживает десятки обработчиков и не должен ждать оверлей.
/// </para>
/// <para>
/// Медиа читается у владельца — MARS.MediaStorage — до публикации, чтобы
/// потребитель не ходил в чужой сервис повторно.
/// </para>
/// </remarks>
public class HelloVideoNotifier(
    IMessageBus bus,
    IMarsGrpcClient grpcClient,
    ILogger<HelloVideoNotifier> logger
) : IHelloVideoNotifier
{
    public async Task<bool> SendAlertAsync(HelloVideoAlertDto alert)
    {
        if (alert is null || alert.MediaInfoId == Guid.Empty || alert.AttemptId == Guid.Empty)
        {
            logger.LogWarning(
                "Hello-video alert without media or attempt id skipped for {DisplayName}",
                alert?.DisplayName
            );

            return false;
        }

        MediaInfo? media;
        try
        {
            media = await grpcClient.MediaStorage.GetMediaInfoAsync(alert.MediaInfoId);
        }
        catch (RpcException)
        {
            media = null;
        }

        if (media is null)
        {
            logger.LogWarning(
                "Media {MediaInfoId} for hello-video alert of {DisplayName} not found in MARS.MediaStorage",
                alert.MediaInfoId,
                alert.DisplayName
            );

            return false;
        }

        var user = new TwitchUserDto
        {
            TwitchId = alert.TwitchId,
            UserLogin = alert.DisplayName,
            DisplayName = alert.DisplayName,
            ChatColor = alert.ChatColor,
        };

        var request = new HelloVideoAlertRequestedEvent
        {
            AttemptId = alert.AttemptId,
            TwitchId = alert.TwitchId,
            DisplayName = alert.DisplayName,
            ChatColor = alert.ChatColor,
            Message = alert.Message,
            MediaInfoId = alert.MediaInfoId,
            Media = media,
            User = user,
        };

        await bus.PublishAsync(request);
        return true;
    }
}
