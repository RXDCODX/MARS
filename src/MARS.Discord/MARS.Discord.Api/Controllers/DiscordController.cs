using System.Globalization;
using System.Text.Json;
using MARS.Discord.Api.Models;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Observability;
using MARS.Shared.Constants.Platform;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MARS.Discord.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DiscordController(
    IDiscordGatewayStatus gatewayService,
    IDiscordTtsVoiceRelayService relayService,
    IDiscordHealthProbeService healthProbe,
    ILogger<DiscordController> logger
) : ControllerBase
{
    [HttpGet("status")]
    public ActionResult<DiscordOperationResult<DiscordStatusResponse>> GetStatus()
    {
        var status = BuildStatus(gatewayService.GetGatewayStatus(), healthProbe.GetStatus());

        return Ok(DiscordOperationResult<DiscordStatusResponse>.Ok("Status retrieved", status));
    }

    [HttpPost("send")]
    public async Task<ActionResult<DiscordOperationResult>> SendMessage(
        [FromQuery] ulong channelId,
        [FromQuery] string message,
        CancellationToken cancellationToken = default
    )
    {
        var result = await gatewayService.SendMessageAsync(channelId, message, cancellationToken);

        if (!result)
        {
            logger.LogWarning(
                "SendMessage failed for channel {ChannelId}: {Message}",
                channelId,
                result.Message
            );
        }

        return Ok(result);
    }

    [HttpPost("health-check/channel")]
    [Authorize(Policy = ServiceAuthExtensionsConstants.PolicyName)]
    public async Task<
        ActionResult<DiscordOperationResult<DiscordHealthCheckStatusDto>>
    > SaveHealthCheckChannel(
        [FromBody] DiscordHealthCheckChannelRequest? request,
        CancellationToken cancellationToken = default
    )
    {
        DiscordOperationResult<DiscordHealthCheckStatusDto> response;

        if (request is null)
        {
            response = DiscordOperationResult<DiscordHealthCheckStatusDto>.Bad(
                "Тело запроса пустое.",
                CurrentHealthStatus()
            );
        }
        else if (!TryParseChannelId(request.ChannelId, out var channelId, out var error))
        {
            response = DiscordOperationResult<DiscordHealthCheckStatusDto>.Bad(
                error!,
                CurrentHealthStatus()
            );
        }
        else
        {
            var operation = healthProbe.SetChannelAsync(channelId, cancellationToken);
            var result = operation is null ? null : await operation;
            var status = CurrentHealthStatus();
            response =
                result is null
                    ? DiscordOperationResult<DiscordHealthCheckStatusDto>.Bad(
                        "Проверка техканала недоступна",
                        status
                    )
                : result.Success
                    ? DiscordOperationResult<DiscordHealthCheckStatusDto>.Ok(
                        result.Message ?? "Настройка техканала сохранена",
                        status
                    )
                : DiscordOperationResult<DiscordHealthCheckStatusDto>.Bad(
                    result.Message ?? "Не удалось сохранить настройку техканала",
                    status
                );
        }

        return Ok(response);
    }

    [HttpPost("health-check/run")]
    [Authorize(Policy = ServiceAuthExtensionsConstants.PolicyName)]
    public async Task<
        ActionResult<DiscordOperationResult<DiscordHealthCheckRunResponse>>
    > RunHealthCheck(CancellationToken cancellationToken = default)
    {
        DiscordOperationResult<DiscordHealthCheckRunResponse> response;

        try
        {
            var operation = healthProbe.RunManualAsync(cancellationToken);
            var result = operation is null ? null : await operation;
            if (result is null)
            {
                response = DiscordOperationResult<DiscordHealthCheckRunResponse>.Bad(
                    "Проверка техканала недоступна",
                    new DiscordHealthCheckRunResponse(
                        false,
                        null,
                        "Проверка техканала недоступна",
                        CurrentHealthStatus()
                    )
                );
            }
            else
            {
                var payload = new DiscordHealthCheckRunResponse(
                    result.Success,
                    result.LatencyMs,
                    result.Error,
                    DiscordHealthCheckStatusDto.From(result.Status)
                );
                response = result.Success
                    ? DiscordOperationResult<DiscordHealthCheckRunResponse>.Ok(
                        "Проверка техканала пройдена",
                        payload
                    )
                    : DiscordOperationResult<DiscordHealthCheckRunResponse>.Bad(
                        result.Error ?? "Проверка техканала не пройдена",
                        payload
                    );
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "Ручная проверка техканала Discord не выполнена: {Error}",
                DiscordLogSanitizer.Describe(exception)
            );
            response = DiscordOperationResult<DiscordHealthCheckRunResponse>.Bad(
                "Не удалось выполнить проверку техканала",
                new DiscordHealthCheckRunResponse(
                    false,
                    null,
                    "Не удалось выполнить проверку техканала",
                    CurrentHealthStatus()
                )
            );
        }

        return Ok(response);
    }

    [HttpPost("reconnect")]
    [Authorize(Policy = ServiceAuthExtensionsConstants.PolicyName)]
    public async Task<ActionResult<DiscordOperationResult<DiscordStatusResponse>>> Reconnect(
        CancellationToken cancellationToken = default
    )
    {
        DiscordOperationResult<DiscordStatusResponse> response;

        try
        {
            var operation = gatewayService.ReconnectWithRebuildAsync(cancellationToken);
            var result = operation is null ? null : await operation;
            var gatewayStatus = result?.Status ?? gatewayService.GetGatewayStatus();
            var status = BuildStatus(gatewayStatus, healthProbe.GetStatus());

            response =
                result is null
                    ? DiscordOperationResult<DiscordStatusResponse>.Bad(
                        "Ручное переподключение недоступно",
                        status
                    )
                : result.Success
                    ? DiscordOperationResult<DiscordStatusResponse>.Ok(
                        "Discord gateway переподключён",
                        status
                    )
                : DiscordOperationResult<DiscordStatusResponse>.Bad(
                    result.Error ?? "Не удалось переподключить Discord gateway",
                    status
                );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "Ручное переподключение Discord gateway не выполнено: {Error}",
                DiscordLogSanitizer.Describe(exception)
            );
            response = DiscordOperationResult<DiscordStatusResponse>.Bad(
                "Не удалось переподключить Discord gateway",
                BuildStatus(gatewayService.GetGatewayStatus(), healthProbe.GetStatus())
            );
        }

        return Ok(response);
    }

    private DiscordHealthCheckStatusDto CurrentHealthStatus()
    {
        var snapshot = healthProbe.GetStatus();
        return snapshot is null
            ? DiscordHealthCheckStatusDto.Disabled
            : DiscordHealthCheckStatusDto.From(snapshot);
    }

    private DiscordStatusResponse BuildStatus(
        DiscordGatewayStatusSnapshot? gatewayStatus,
        DiscordHealthProbeStatusSnapshot? health
    )
    {
        gatewayStatus ??= new DiscordGatewayStatusSnapshot(
            DiscordGatewayConnectionState.Disconnected,
            gatewayService.IsConnected,
            null,
            null,
            null,
            null,
            null,
            null,
            0,
            null
        );
        var probe = health ?? DisabledProbeStatus();
        var status = new DiscordStatusResponse(
            gatewayStatus.IsConnected, // было IsConnected шлюза; сохраняем имя и смысл поля
            relayService.GetStatus()
        )
        {
            State = gatewayStatus.State,
            LastConnectedAtUtc = gatewayStatus.LastConnectedAtUtc,
            LastDisconnectedAtUtc = gatewayStatus.LastDisconnectedAtUtc,
            DisconnectReason = gatewayStatus.LastDisconnectReason,
            LastError = gatewayStatus.LastError,
            LastHeartbeatAtUtc = gatewayStatus.LastHeartbeatAtUtc,
            LastHeartbeatLatencyMs = gatewayStatus.LastHeartbeatLatencyMs,
            ReconnectAttempts = gatewayStatus.ReconnectAttempts,
            NextReconnectAtUtc = gatewayStatus.NextReconnectAtUtc,
            HealthCheckConfigured = probe.Configured,
            HealthCheckChannelId = probe.ChannelId?.ToString(CultureInfo.InvariantCulture),
            HealthCheckState = probe.State,
            HealthCheckLastRunAtUtc = probe.LastRunAtUtc,
            HealthCheckLastSuccessAtUtc = probe.LastSuccessAtUtc,
            HealthCheckLastLatencyMs = probe.LastLatencyMs,
            HealthCheckNextRunAtUtc = probe.NextRunAtUtc,
            HealthCheckConsecutiveFailures = probe.ConsecutiveFailures,
            HealthCheckLastError = probe.LastError,
        };

        return status;
    }

    private static DiscordHealthProbeStatusSnapshot DisabledProbeStatus() =>
        new(false, null, DiscordHealthProbeState.Disabled, null, null, null, null, 0, null);

    internal static bool TryParseChannelId(
        JsonElement? element,
        out ulong? channelId,
        out string? error
    )
    {
        channelId = null;
        error = null;

        if (
            element is null
            || element.Value.ValueKind == JsonValueKind.Null
            || element.Value.ValueKind == JsonValueKind.Undefined
        )
        {
            return true;
        }

        if (element.Value.ValueKind == JsonValueKind.Number)
        {
            if (element.Value.TryGetUInt64(out var number) && number != 0)
            {
                channelId = number;
                return true;
            }

            error = "Идентификатор канала должен быть положительным числом.";
            return false;
        }

        if (element.Value.ValueKind == JsonValueKind.String)
        {
            var text = element.Value.GetString()?.Trim();
            if (
                !string.IsNullOrEmpty(text)
                && ulong.TryParse(
                    text,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsed
                )
                && parsed != 0
            )
            {
                channelId = parsed;
                return true;
            }

            error = "Идентификатор канала должен быть положительным числом.";
            return false;
        }

        error = "Идентификатор канала должен быть строкой, числом или null.";
        return false;
    }
}
