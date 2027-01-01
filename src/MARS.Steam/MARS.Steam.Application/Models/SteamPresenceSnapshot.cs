namespace MARS.Steam.Application.Models;

/// <summary>
/// Состояние цели в кэше сессии: был ли полный снимок presence, онлайн ли она
/// и в какой игре.
/// </summary>
public sealed record SteamPresenceSnapshot(bool HasFullState, bool IsOnline, int AppId);
