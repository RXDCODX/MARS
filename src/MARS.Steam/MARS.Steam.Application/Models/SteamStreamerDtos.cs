namespace MARS.Steam.Application.Models;

/// <summary>Стример со своими целями: один ответ на весь экран управления.</summary>
public sealed record SteamStreamerDto(
    long Id,
    string TwitchLogin,
    string? TwitchId,
    string? DiscordGuildId,
    string? DiscordChannelId,
    bool IsEnabled,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    IReadOnlyList<SteamTargetDto> Targets
);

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

/// <summary>Создание и правка стримера. <c>null</c> в полях правки означает «не менять».</summary>
public sealed record SteamStreamerRequest(
    string TwitchLogin,
    string? TwitchId = null,
    string? DiscordGuildId = null,
    string? DiscordChannelId = null,
    bool IsEnabled = true
);

/// <summary>Создание и правка цели. <c>null</c> в полях правки означает «не менять».</summary>
public sealed record SteamTargetRequest(
    string SteamId64,
    string? DiscordUserId = null,
    int[]? AppIds = null,
    bool IsEnabled = true,
    string? MessageTemplate = null,
    bool SendNonJoinableLobbies = true
);

/// <summary>Снимок состояния цели для хаба и <c>GET state</c>.</summary>
public sealed record SteamTargetStateDto(
    long TargetId,
    string SteamId64,
    string StreamerTwitchLogin,
    int? AppId,
    string? LobbyId,
    string Status,
    DateTime UpdatedAtUtc
);

public sealed record SteamSnapshotDto(
    SteamAccountDto? Account,
    IReadOnlyList<SteamTargetStateDto> Targets
);
