namespace MARS.WaifuGacha.Models;

public sealed record FrogRollResultDto(
    FrogDto? Frog,
    bool IsCooldown = false,
    int RemainingSeconds = 0
);
