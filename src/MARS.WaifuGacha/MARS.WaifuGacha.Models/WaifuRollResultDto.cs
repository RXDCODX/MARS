namespace MARS.WaifuGacha.Models;

public sealed record WaifuRollResultDto(
    WaifuDto? Waifu,
    HusbandDto? Husband,
    bool IsCooldown,
    int RemainingSeconds
);
