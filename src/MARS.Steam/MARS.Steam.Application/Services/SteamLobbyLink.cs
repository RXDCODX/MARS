namespace MARS.Steam.Application.Services;

/// <summary>
/// Ссылка на лобби для клиента Steam.
/// </summary>
/// <remarks>
/// Формат <c>steam://joinlobby/{appid}/{lobbyId}/{steamId64}</c>. Последний
/// сегмент — владелец лобби; когда Steam не сказал владельца, подставляется
/// SteamID64 цели: клиент принимает её так же, а ссылка остаётся рабочей.
/// </remarks>
public static class SteamLobbyLink
{
    public static string Build(int appId, string lobbyId, string steamId64) =>
        $"steam://joinlobby/{appId}/{lobbyId}/{steamId64}";
}
