using MARS.Twitch.Infrastructure.Services.VoiceClips;

namespace MARS.Twitch.Tests.Services;

internal sealed class FakeVoiceClipNotificationSender : IVoiceClipNotificationSender
{
    public List<string> TwitchMessages { get; } = [];
    public List<string> TelegramMessages { get; } = [];

    public Func<
        string,
        CancellationToken,
        Task<VoiceClipNotificationSendResult>
    >? TwitchHandler { get; set; }
    public Func<
        string,
        CancellationToken,
        Task<VoiceClipNotificationSendResult>
    >? TelegramHandler { get; set; }

    public Task<VoiceClipNotificationSendResult> SendToTwitchChatAsync(
        string message,
        CancellationToken cancellationToken
    )
    {
        TwitchMessages.Add(message);
        return TwitchHandler?.Invoke(message, cancellationToken)
            ?? Task.FromResult(
                new VoiceClipNotificationSendResult(true, "Сообщение отправлено в чат канала.")
            );
    }

    public Task<VoiceClipNotificationSendResult> SendToTelegramAsync(
        string message,
        CancellationToken cancellationToken
    )
    {
        TelegramMessages.Add(message);
        return TelegramHandler?.Invoke(message, cancellationToken)
            ?? Task.FromResult(
                new VoiceClipNotificationSendResult(true, "Отправлено администраторам: 1")
            );
    }
}
