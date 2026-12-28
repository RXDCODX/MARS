namespace MARS.Discord.Application.Models;

/// <summary>Итог ручного переподключения gateway с пересозданием клиента.</summary>
public sealed record DiscordReconnectResult(
    bool Success,
    string? Error,
    DiscordGatewayStatusSnapshot Status
);
