using System.Net.Http.Json;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using Microsoft.Extensions.Options;

namespace MARS.Twitch.Infrastructure.Services.ServerStats;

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
