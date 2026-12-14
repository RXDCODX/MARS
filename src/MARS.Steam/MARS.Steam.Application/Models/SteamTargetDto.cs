namespace MARS.Steam.Application.Models;

public sealed record SteamTargetDto(
    long Id,
    long StreamerId,
    string SteamId64,
    string? DiscordUserId,
    IReadOnlyList<int> AppIds,
    bool IsEnabled,
    string? MessageTemplate,
    bool SendNonJoinableLobbies,
    int? LastAppId,
    string? LastLobbyId,
    string? LastDestination,
    DateTime UpdatedAtUtc
);
