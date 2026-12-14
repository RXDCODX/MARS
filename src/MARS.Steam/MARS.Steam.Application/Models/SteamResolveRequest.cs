namespace MARS.Steam.Application.Models;

/// <summary>Ссылка на профиль Steam, которую нужно превратить в SteamID64.</summary>
public sealed record SteamResolveRequest(string Input);
