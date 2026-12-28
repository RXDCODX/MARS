using static MARS.Shared.Constants.Discord.DiscordGatewayServiceConstants;

namespace MARS.Discord.Infrastructure.Services.Gateway;

/// <summary>
/// Интервалы и таймауты супервизора gateway. Значения по умолчанию подобраны
/// под стандартный heartbeat Discord gateway; тесты меняют их на короткие.
/// </summary>
internal sealed class DiscordGatewayReliabilityOptions
{
    public TimeSpan HeartbeatInterval { get; set; } =
        TimeSpan.FromMilliseconds(DefaultHeartbeatIntervalMilliseconds);

    public int MissedHeartbeatsBeforeReconnect { get; set; } =
        DefaultMissedHeartbeatsBeforeReconnect;

    public TimeSpan WatchdogPollInterval { get; set; } =
        TimeSpan.FromMilliseconds(DefaultWatchdogPollMilliseconds);

    public TimeSpan ConnectTimeout { get; set; } =
        TimeSpan.FromSeconds(DefaultConnectTimeoutSeconds);

    public TimeSpan ConnectConfirmationTimeout { get; set; } =
        TimeSpan.FromSeconds(DefaultConnectConfirmationTimeoutSeconds);

    public TimeSpan ReconnectTimeout { get; set; } =
        TimeSpan.FromSeconds(DefaultReconnectTimeoutSeconds);

    public TimeSpan EnsureConnectedTimeout { get; set; } =
        TimeSpan.FromSeconds(DefaultEnsureConnectedTimeoutSeconds);

    public TimeSpan TokenCheckInterval { get; set; } =
        TimeSpan.FromSeconds(DefaultTokenCheckIntervalSeconds);

    public TimeSpan TokenCheckTimeout { get; set; } =
        TimeSpan.FromSeconds(DefaultTokenCheckTimeoutSeconds);

    public TimeSpan InitialReconnectDelay { get; set; } =
        TimeSpan.FromMilliseconds(DefaultInitialReconnectDelayMilliseconds);

    public TimeSpan MaxReconnectDelay { get; set; } =
        TimeSpan.FromSeconds(DefaultMaxReconnectDelaySeconds);

    public TimeSpan ShutdownTimeout { get; set; } =
        TimeSpan.FromSeconds(DefaultShutdownTimeoutSeconds);

    public TimeSpan ManualReconnectTimeout { get; set; } =
        TimeSpan.FromSeconds(DefaultManualReconnectTimeoutSeconds);

    public TimeSpan HeartbeatTimeout =>
        TimeSpan.FromTicks(HeartbeatInterval.Ticks * Math.Max(1, MissedHeartbeatsBeforeReconnect));

    public TimeSpan GetReconnectDelay(int attempt)
    {
        var exponent = Math.Clamp(attempt - 1, 0, 30);
        var ticks = InitialReconnectDelay.Ticks * (1L << exponent);
        return ticks >= MaxReconnectDelay.Ticks ? MaxReconnectDelay : TimeSpan.FromTicks(ticks);
    }
}
