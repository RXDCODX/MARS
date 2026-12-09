using System.Net.Http.Json;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using Microsoft.Extensions.Options;

namespace MARS.Twitch.Infrastructure.Services.ServerStats;

/// <summary>
/// Состояние релея TTS в голосовом канале Discord, как его отдаёт MARS.Discord.
/// </summary>
public sealed record DiscordRelayStatus(
    bool IsVoiceRoutingEnabled,
    bool GatewayConnected,
    bool LavalinkConnected,
    bool TtsHubConnected,
    bool TargetUserInChannel,
    bool BotInChannel,
    string? LastError
);

/// <summary>
/// Ответ MARS.Discord на <c>GET /api/Discord/status</c>.
/// </summary>
public sealed record DiscordStatus(bool IsConnected, DiscordRelayStatus? TtsRelay);

/// <summary>
/// Клиент статуса Discord для панели. Недоступность сервиса — штатный
/// <c>null</c>: панель показывает «неизвестно», а не падает.
/// </summary>
public interface IDiscordStatusClient
{
    Task<DiscordStatus?> GetStatusAsync(CancellationToken cancellationToken = default);
}

public sealed class DiscordStatusClient(
    IHttpClientFactory httpClientFactory,
    IOptions<ServiceEndpoints> endpoints,
    ILogger<DiscordStatusClient> logger
) : IDiscordStatusClient
{
    private sealed record Envelope(bool Success, string? Message, DiscordStatus? Data);

    public async Task<DiscordStatus?> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));

            var client = httpClientFactory.CreateClient("discord-status");
            var baseUrl = endpoints.Value.Discord.TrimEnd('/');
            var envelope = await client.GetFromJsonAsync<Envelope>(
                $"{baseUrl}/api/Discord/status",
                timeout.Token
            );

            return envelope is { Success: true } ? envelope.Data : null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogDebug(exception, "Discord status request failed");
            return null;
        }
    }
}
