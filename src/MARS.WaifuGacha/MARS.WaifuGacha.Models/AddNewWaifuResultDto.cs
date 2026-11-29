namespace MARS.WaifuGacha.Models;

public sealed record AddNewWaifuResultDto(
    WaifuDto? Waifu,
    string DisplayName,
    string Color,
    bool VipDropped,
    int RollsUntilGuarantee
);
