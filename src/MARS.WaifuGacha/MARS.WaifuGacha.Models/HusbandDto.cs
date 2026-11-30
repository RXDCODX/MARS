using MARS.Twitch.Models;

namespace MARS.WaifuGacha.Models;

public sealed record HusbandDto
{
    public required string TwitchId { get; init; }

    public DateTime WhenOrdered { get; init; }

    public string? WaifuBrideId { get; init; }

    public bool IsPrivated { get; init; }

    public long OrderCount { get; init; }

    public string? WaifuRollId { get; init; }

    public DateTime? WhenPrivated { get; init; }

    public int? LastWeddingCongratulatedMonths { get; init; }

    public bool IsAutoHelloEnabled { get; init; }

    public HusbandAutoHelloDto? HusbandGreetings { get; init; }

    public HusbandCoolDownDto? HusbandCoolDown { get; init; }

    public TwitchUserDto? TwitchUser { get; init; }
}
