using System.Globalization;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;

namespace MARS.Steam.Application.Services;

/// <summary>
/// Общий сборщик контекста сообщения о лобби для presence и приглашений.
/// </summary>
public static class SteamMessageContextBuilder
{
    public static async Task<SteamMessageContext> BuildAsync(
        ISteamAppNameResolver appNames,
        int appId,
        string lobbyId,
        SteamLobbyDetails? details,
        string linkOwnerSteamId64,
        string subjectSteamId64,
        CancellationToken cancellationToken = default
    )
    {
        var game = await ResolveGameAsync(appNames, appId, cancellationToken);

        var role = details?.OwnerSteamId64 switch
        {
            null => string.Empty,
            var owner when string.Equals(owner, subjectSteamId64, StringComparison.Ordinal) =>
                "владелец",
            _ => "участник",
        };

        var status = details?.Joinable switch
        {
            true => "открыто",
            false => "только для приглашённых",
            null => "неизвестен",
        };

        return new SteamMessageContext(
            game,
            appId.ToString(CultureInfo.InvariantCulture),
            lobbyId,
            SteamLobbyLink.Build(appId, lobbyId, linkOwnerSteamId64),
            role,
            details is null
                ? string.Empty
                : details.MemberCount.ToString(CultureInfo.InvariantCulture),
            details is null || details.MaxMembers <= 0
                ? string.Empty
                : details.MaxMembers.ToString(CultureInfo.InvariantCulture),
            status
        );
    }

    public static async Task<string> ResolveGameAsync(
        ISteamAppNameResolver appNames,
        int appId,
        CancellationToken cancellationToken = default
    )
    {
        if (appId == 0)
        {
            return string.Empty;
        }

        // Справочник не ответил — в сообщении остаётся appid: ссылка важнее
        // названия игры.
        return await appNames.ResolveAsync(appId, cancellationToken)
            ?? appId.ToString(CultureInfo.InvariantCulture);
    }
}
