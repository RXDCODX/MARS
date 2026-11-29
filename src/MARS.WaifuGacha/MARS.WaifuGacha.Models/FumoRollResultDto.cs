namespace MARS.WaifuGacha.Models;

public sealed record FumoRollResultDto(
    FumoDto? Fumo,
    int CollectedCount,
    int TotalCount,
    bool IsCooldown = false,
    int RemainingSeconds = 0
);
