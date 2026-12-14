namespace MARS.Steam.Application.Models;

public sealed record SteamSnapshotDto(
    SteamAccountDto? Account,
    IReadOnlyList<SteamTargetStateDto> Targets
);
