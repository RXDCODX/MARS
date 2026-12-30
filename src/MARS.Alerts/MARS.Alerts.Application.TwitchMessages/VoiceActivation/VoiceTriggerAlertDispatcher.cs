using MARS.Alerts.Application.Alerts;
using MARS.Alerts.Application.Extensions;
using MARS.Alerts.Application.VoiceActivation;
using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.MediaStorage.Models;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using MARS.Twitch.Models;
using Microsoft.AspNetCore.SignalR;

namespace MARS.Alerts.Application.TwitchMessages.VoiceActivation;

/// <summary>
/// Показ алерта, когда его ключевое слово прозвучало в распознанной речи.
/// </summary>
public sealed class VoiceTriggerAlertDispatcher(
    IEnabledAlertSource alertSource,
    IVoiceActivationSettingsService settingsService,
    VoiceTriggerActivationService activationService,
    IStreamerProfileSource streamerProfileSource,
    IHubContext<AlertsHub, IAlertsHub> alertsHub,
    ILogger<VoiceTriggerAlertDispatcher> logger
)
{
    private const string FallbackUserName = TwitchConstants.Channel;
    private const string FallbackUserColor = "#FFFFFF";

    public async Task DispatchAsync(
        SpeechTranscriptCommittedEvent message,
        CancellationToken cancellationToken
    )
    {
        if (
            message is null
            || string.IsNullOrWhiteSpace(message.SessionId)
            || string.IsNullOrWhiteSpace(message.Text)
        )
        {
            return;
        }

        var settingsResult = await settingsService.GetAsync(cancellationToken);
        if (!settingsResult.Success || settingsResult.Result is null)
        {
            logger.LogWarning(
                "Настройки голосовой активации недоступны: {Error}",
                settingsResult.ErrorMessage ?? "неизвестная ошибка"
            );
            return;
        }

        var settings = settingsResult.Result;
        if (settings.IsPaused)
        {
            return;
        }

        var alerts = await alertSource.GetEnabledAlertsAsync(cancellationToken);
        if (alerts is null || alerts.Count == 0)
        {
            return;
        }

        var selected = activationService.SelectAlert(
            message.SessionId,
            message.Text,
            alerts,
            settings
        );
        if (selected is null)
        {
            return;
        }

        var streamer = await streamerProfileSource.GetStreamerAsync(cancellationToken);
        var user = NormalizeStreamer(streamer);

        var alert = selected.CloneTo();
        alert.FixAlertText(user, message.Text);
        alert.FixAlertColor(user);

        await alertsHub.Clients.All.Alert(new AlertEvent { Media = new MediaDto(alert) });

        logger.LogInformation(
            "Алерт {AlertId} показан по распознанной речи в сессии {SessionId}",
            alert.Id,
            message.SessionId
        );
    }

    private TwitchUserDto NormalizeStreamer(TwitchUserDto? streamer)
    {
        if (
            streamer is not null
            && !string.IsNullOrWhiteSpace(streamer.DisplayName)
            && !string.IsNullOrWhiteSpace(streamer.ChatColor)
        )
        {
            return streamer;
        }

        logger.LogWarning(
            "Профиль стримера недоступен или неполный; используется резервное имя {Name} и цвет {Color}",
            FallbackUserName,
            FallbackUserColor
        );

        return new TwitchUserDto
        {
            TwitchId = string.IsNullOrWhiteSpace(streamer?.TwitchId)
                ? TwitchConstants.ChannelId
                : streamer.TwitchId,
            UserLogin = string.IsNullOrWhiteSpace(streamer?.UserLogin)
                ? FallbackUserName
                : streamer.UserLogin,
            DisplayName = string.IsNullOrWhiteSpace(streamer?.DisplayName)
                ? FallbackUserName
                : streamer.DisplayName,
            ChatColor = string.IsNullOrWhiteSpace(streamer?.ChatColor)
                ? FallbackUserColor
                : streamer.ChatColor,
        };
    }
}
