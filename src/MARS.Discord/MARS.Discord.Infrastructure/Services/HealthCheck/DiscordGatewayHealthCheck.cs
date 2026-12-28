using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MARS.Discord.Infrastructure.Services.HealthCheck;

/// <summary>
/// Готовность Discord: неподключённый gateway или провал настроенной пробы —
/// Unhealthy, переходные состояния и ненастроенная проба — Degraded (HTTP 200).
/// </summary>
internal sealed class DiscordGatewayHealthCheck(
    IDiscordGatewayStatus gateway,
    IDiscordHealthProbeService probe
) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(Evaluate(gateway.GetGatewayStatus(), probe.GetStatus()));

    internal static HealthCheckResult Evaluate(
        DiscordGatewayStatusSnapshot? gateway,
        DiscordHealthProbeStatusSnapshot probe
    )
    {
        var data = new Dictionary<string, object>
        {
            ["gatewayState"] = gateway?.State.ToString() ?? "Unknown",
            ["gatewayIsConnected"] = gateway?.IsConnected ?? false,
            ["probeState"] = probe.State.ToString(),
            ["probeConfigured"] = probe.Configured,
        };

        if (gateway is null || gateway.State == DiscordGatewayConnectionState.Disconnected)
        {
            return HealthCheckResult.Unhealthy(
                $"Discord gateway отключён{(gateway?.LastDisconnectReason is { } reason ? $": {reason}" : string.Empty)}",
                data: data
            );
        }

        if (gateway.State == DiscordGatewayConnectionState.Faulted)
        {
            return HealthCheckResult.Unhealthy(
                $"Discord gateway в состоянии Faulted: {gateway.LastError ?? gateway.LastDisconnectReason ?? "причина неизвестна"}",
                data: data
            );
        }

        if (
            gateway.State
            is DiscordGatewayConnectionState.Connecting
                or DiscordGatewayConnectionState.Reconnecting
        )
        {
            return HealthCheckResult.Degraded($"Discord gateway: {gateway.State}", data: data);
        }

        if (!gateway.IsConnected)
        {
            return HealthCheckResult.Unhealthy(
                "Discord gateway сообщает Connected, но сессия не активна",
                data: data
            );
        }

        if (
            probe.Configured
            && probe.State is DiscordHealthProbeState.Failed or DiscordHealthProbeState.ConfigError
        )
        {
            return HealthCheckResult.Unhealthy(
                $"Проверка техканала Discord не пройдена: {probe.LastError ?? probe.State.ToString()}",
                data: data
            );
        }

        if (probe.Configured && probe.State == DiscordHealthProbeState.Succeeded)
        {
            return HealthCheckResult.Healthy(
                "Discord gateway подключён, проверка техканала пройдена",
                data
            );
        }

        return HealthCheckResult.Degraded(
            probe.ChannelId is null
                ? "Discord gateway подключён, техканал проверки не настроен"
                : $"Discord gateway подключён, проверка техканала ещё не завершена ({probe.State})",
            data: data
        );
    }
}
