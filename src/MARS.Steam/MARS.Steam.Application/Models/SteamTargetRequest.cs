namespace MARS.Steam.Application.Models;

/// <summary>Создание и правка цели. <c>null</c> в полях правки означает «не менять».</summary>
public sealed record SteamTargetRequest(
    string SteamId64,
    string? DiscordUserId = null,
    int[]? AppIds = null,
    bool IsEnabled = true,
    string? MessageTemplate = null,
    bool SendNonJoinableLobbies = true
);
