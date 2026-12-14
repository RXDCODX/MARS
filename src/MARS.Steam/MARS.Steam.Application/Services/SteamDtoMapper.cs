using MARS.Steam.Application.Models;
using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Application.Services;

/// <summary>
/// Преобразование доменных сущностей в ответы UI.
/// </summary>
/// <remarks>
/// Доменные сущности наружу не отдаются: у них есть навигация и шифротекст
/// токена, а контракт UI должен оставаться плоским и стабильным.
/// </remarks>
public static class SteamDtoMapper
{
    public static SteamAccountDto ToDto(SteamAccount account) =>
        new(
            account.Id,
            account.SteamId64,
            account.AccountName,
            account.CreatedAtUtc,
            account.LastLogonAtUtc,
            account.LastError,
            !string.IsNullOrEmpty(account.RefreshToken)
        );

    public static SteamStreamerDto ToDto(SteamStreamer streamer) =>
        new(
            streamer.Id,
            streamer.TwitchLogin,
            streamer.TwitchId,
            streamer.DiscordGuildId,
            streamer.DiscordChannelId,
            streamer.IsEnabled,
            streamer.CreatedAtUtc,
            streamer.UpdatedAtUtc,
            streamer.Targets.Select(ToDto).ToList()
        );

    public static SteamTargetDto ToDto(SteamTarget target) =>
        new(
            target.Id,
            target.StreamerId,
            target.SteamId64,
            target.DiscordUserId,
            target.AppIds,
            target.IsEnabled,
            target.MessageTemplate,
            target.SendNonJoinableLobbies,
            target.LastAppId,
            target.LastLobbyId,
            target.LastDestination,
            target.UpdatedAtUtc
        );

    /// <summary>Состояние цели для хаба и <c>GET state</c>.</summary>
    public static SteamTargetStateDto ToStateDto(SteamTarget target) =>
        new(
            target.Id,
            target.SteamId64,
            target.Streamer?.TwitchLogin ?? string.Empty,
            target.LastAppId,
            target.LastLobbyId,
            string.IsNullOrEmpty(target.LastLobbyId) ? "не в лобби" : "в лобби",
            target.UpdatedAtUtc
        );
}
