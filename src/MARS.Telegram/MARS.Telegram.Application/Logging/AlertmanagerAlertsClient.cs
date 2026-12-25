using System.Net.Http.Json;
using System.Text.Json.Serialization;
using MARS.Telegram.Models;

namespace MARS.Telegram.Application.Logging;

/// <summary>
/// Чтение активных алертов из API Alertmanager.
/// </summary>
public sealed class AlertmanagerAlertsClient(HttpClient httpClient)
{
    private const string ActiveAlertsPath =
        "api/v2/alerts?active=true&silenced=false&inhibited=false&unprocessed=false";

    public async Task<IReadOnlyList<TelegramAlertWebhookItem>> GetActiveAlertsAsync(
        CancellationToken cancellationToken
    )
    {
        var response = await httpClient.GetFromJsonAsync<List<AlertmanagerAlertDto>>(
            ActiveAlertsPath,
            cancellationToken
        );

        return response is null ? [] : response.Select(Map).ToList();
    }

    private static TelegramAlertWebhookItem Map(AlertmanagerAlertDto alert) =>
        new()
        {
            Status = string.Equals(
                alert.Status?.State,
                "active",
                StringComparison.OrdinalIgnoreCase
            )
                ? "firing"
                : alert.Status?.State ?? "firing",
            Labels = alert.Labels ?? new Dictionary<string, string>(),
            Annotations = alert.Annotations ?? new Dictionary<string, string>(),
            StartsAt = alert.StartsAt,
            EndsAt = alert.EndsAt,
        };

    private sealed record AlertmanagerAlertDto(
        Dictionary<string, string>? Labels,
        Dictionary<string, string>? Annotations,
        DateTimeOffset? StartsAt,
        DateTimeOffset? EndsAt,
        AlertmanagerStatusDto? Status
    );

    private sealed record AlertmanagerStatusDto(
        [property: JsonPropertyName("state")] string? State
    );
}
