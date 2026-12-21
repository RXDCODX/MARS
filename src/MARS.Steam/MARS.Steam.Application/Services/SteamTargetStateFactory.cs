using MARS.Shared.Constants.Steam;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Domain.Entities;

namespace MARS.Steam.Application.Services;

/// <summary>
/// Собирает состояние цели из её записанного лобби и текущего состояния сессии
/// Steam.
/// </summary>
/// <remarks>
/// Статус — одно поле-строка, а не отдельный флаг в снимке: дельты
/// <c>TargetStateChanged</c> уходят по одной цели и несут только её состояние,
/// поэтому «офлайн» должен быть виден на каждой цели, а не только в целом
/// снимке при подключении браузера.
/// </remarks>
public sealed class SteamTargetStateFactory(ISteamSession session) : ISteamTargetStateFactory
{
    public SteamTargetStateDto Create(SteamTarget target) =>
        new(
            target.Id,
            target.SteamId64,
            target.Streamer?.TwitchLogin ?? string.Empty,
            target.LastAppId,
            target.LastLobbyId,
            ResolveStatus(target),
            target.UpdatedAtUtc
        );

    private string ResolveStatus(SteamTarget target)
    {
        if (!session.IsConnected)
        {
            // Не залогинены — не знаем ничего: «не в лобби» было бы выдумкой.
            return SteamTargetStatus.AccountOffline;
        }

        if (!session.IsFriend(target.SteamId64))
        {
            return SteamTargetStatus.NotFriend;
        }

        return string.IsNullOrEmpty(target.LastLobbyId)
            ? SteamTargetStatus.NotInLobby
            : SteamTargetStatus.InLobby;
    }
}
