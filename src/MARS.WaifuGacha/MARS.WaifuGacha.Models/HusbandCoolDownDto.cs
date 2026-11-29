namespace MARS.WaifuGacha.Models;

public sealed record HusbandCoolDownDto
{
    public required Guid Guid { get; init; }

    public required string HusbandId { get; init; }

    public DateTime Time { get; init; }
}
