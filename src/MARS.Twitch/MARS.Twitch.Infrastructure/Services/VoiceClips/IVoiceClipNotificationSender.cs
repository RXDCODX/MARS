namespace MARS.Twitch.Infrastructure.Services.VoiceClips;

public interface IVoiceClipNotificationSender
{
    Task<VoiceClipNotificationSendResult> SendToTwitchChatAsync(
        string message,
        CancellationToken cancellationToken
    );

    Task<VoiceClipNotificationSendResult> SendToTelegramAsync(
        string message,
        CancellationToken cancellationToken
    );
}
