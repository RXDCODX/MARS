using static MARS.Shared.Constants.Twitch.TwitchRewardsOptionsConstants;

namespace MARS.Twitch.Infrastructure.Services.ChannelRewards;

public class TwitchRewardsOptions
{
    public int SyncIntervalMinutes { get; set; } = 5;

    public int[] ExcludeFromRandomPool { get; set; } = [];
}
