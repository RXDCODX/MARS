namespace MARS.WaifuGacha.Models;

public sealed record MikuRollResultDto(
    MikuModuleDto? Module,
    int CollectedCount,
    int TotalCount,
    bool IsCooldown = false,
    int RemainingSeconds = 0
);
