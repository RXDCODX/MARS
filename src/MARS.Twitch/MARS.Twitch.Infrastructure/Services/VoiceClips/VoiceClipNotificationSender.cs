using Grpc.Core;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Telegram;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Contracts.TelegramAdmin;
using MARS.Twitch.Infrastructure.Extensions;
using Microsoft.Extensions.Logging;
using TwitchLib.Client.Interfaces;

namespace MARS.Twitch.Infrastructure.Services.VoiceClips;

public sealed class VoiceClipNotificationSender(
    ITwitchClient twitchClient,
    IMarsGrpcClient grpcClient,
    ILogger<VoiceClipNotificationSender> logger
) : IVoiceClipNotificationSender
{
    public async Task<VoiceClipNotificationSendResult> SendToTwitchChatAsync(
        string message,
        CancellationToken cancellationToken
    )
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!twitchClient.IsConnected)
            {
                logger.LogWarning(
                    "Уведомление о голосовом клипе не отправлено в чат Twitch: чат не подключён"
                );
                return new(false, "Twitch чат не подключён.");
            }

            await twitchClient.SendMessageToChannelAsync(TwitchConstants.Channel, message, logger);
            return new(true, "Сообщение отправлено в чат канала.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Не удалось отправить уведомление о голосовом клипе в чат Twitch"
            );
            return new(false, "Не удалось отправить сообщение в чат канала.");
        }
    }

    public async Task<VoiceClipNotificationSendResult> SendToTelegramAsync(
        string message,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var reply = await grpcClient.Telegram.Admin.SendToAdminsAsync(
                new AdminMessageRequest { Service = "MARS.TwitchCore", Message = message },
                cancellationToken
            );
            if (reply.Recipients <= 0)
            {
                logger.LogWarning(
                    "Уведомление о голосовом клипе не доставлено администраторам Telegram"
                );
                return new(false, "Сообщение не доставлено администраторам.");
            }

            return new(true, $"Отправлено администраторам: {reply.Recipients}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (RpcException exception)
        {
            logger.LogWarning(
                "MARS.Telegram не доставил уведомление о голосовом клипе: статус {StatusCode}",
                exception.StatusCode
            );
            return new(false, "Не удалось отправить сообщение администраторам.");
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Не удалось отправить уведомление о голосовом клипе администраторам Telegram"
            );
            return new(false, "Не удалось отправить сообщение администраторам.");
        }
    }
}
