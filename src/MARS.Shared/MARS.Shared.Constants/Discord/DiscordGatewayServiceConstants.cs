using MARS.Shared.Constants.Discord;

namespace MARS.Shared.Constants.Discord;

public static class DiscordGatewayServiceConstants
{
    /// <summary>Сколько последних сообщений канала просматривает проверка ответа.</summary>
    public const int OwnReplyLookupLimit = 50;

    /// <summary>Стандартный интервал heartbeat Discord gateway (HELLO), мс.</summary>
    public const int DefaultHeartbeatIntervalMilliseconds = 41_250;

    /// <summary>
    /// Сколько подряд пропущенных heartbeat считается обрывом. DSharpPlus сам
    /// переподключается после пяти, супервизор реагирует быстрее.
    /// </summary>
    public const int DefaultMissedHeartbeatsBeforeReconnect = 2;

    public const int DefaultWatchdogPollMilliseconds = 5_000;
    public const int DefaultConnectTimeoutSeconds = 30;
    public const int DefaultConnectConfirmationTimeoutSeconds = 15;
    public const int DefaultReconnectTimeoutSeconds = 15;
    public const int DefaultEnsureConnectedTimeoutSeconds = 20;
    public const int DefaultTokenCheckIntervalSeconds = 300;
    public const int DefaultTokenCheckTimeoutSeconds = 10;
    public const int DefaultInitialReconnectDelayMilliseconds = 1_000;
    public const int DefaultMaxReconnectDelaySeconds = 60;
    public const int DefaultShutdownTimeoutSeconds = 5;
}
