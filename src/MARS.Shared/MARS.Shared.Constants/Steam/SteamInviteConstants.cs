namespace MARS.Shared.Constants.Steam;

/// <summary>Константы пересылки приглашений в лобби из ЛС Steam.</summary>
public static class SteamInviteConstants
{
    public const string ActivityCategory = "steam-invite";

    public const string ForwardedAction = "invite-forwarded";

    public const string ForwardFailedAction = "invite-forward-failed";

    public const string DiscordRateLimitKeyFormat = "invite:discord:{0}";

    public const string TwitchRateLimitKeyFormat = "invite:twitch:{0}";
}
