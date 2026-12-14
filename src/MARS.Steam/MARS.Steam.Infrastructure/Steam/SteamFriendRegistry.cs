using System.Collections.Concurrent;

namespace MARS.Steam.Infrastructure.Steam;

/// <summary>
/// Список друзей бот-аккаунта: по нему решается, придёт ли presence цели.
/// </summary>
/// <remarks>
/// Отдельный тип, а не поле сессии: правило «кто друг» проверяется тестом без
/// Steam, а сессия только наполняет список по событиям SteamKit2.
/// </remarks>
public sealed class SteamFriendRegistry
{
    private readonly ConcurrentDictionary<ulong, byte> _friends = new();

    /// <summary>Заменяет список целиком: Steam присылает полный список при изменении.</summary>
    public void Replace(IEnumerable<ulong> friendIds)
    {
        _friends.Clear();

        foreach (var friendId in friendIds)
        {
            _friends[friendId] = 0;
        }
    }

    public bool IsFriend(ulong steamId) => _friends.ContainsKey(steamId);

    public void Clear() => _friends.Clear();
}
