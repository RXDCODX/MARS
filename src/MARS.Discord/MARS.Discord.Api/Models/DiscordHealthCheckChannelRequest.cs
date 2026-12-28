using System.Text.Json;

namespace MARS.Discord.Api.Models;

/// <summary>
/// Техканал проверки: строка с ID, число или <c>null</c> для очистки.
/// </summary>
public sealed class DiscordHealthCheckChannelRequest
{
    public JsonElement? ChannelId { get; init; }
}
