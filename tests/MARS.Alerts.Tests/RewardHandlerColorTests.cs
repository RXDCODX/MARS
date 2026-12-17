using System.Drawing;
using System.Reflection;
using MARS.Alerts.Application.TwitchRewards.Handlers;
using TwitchLib.Api.Helix.Models.ChannelPoints.CreateCustomReward;

namespace MARS.Alerts.Tests;

/// <summary>
/// Цвет награды, отдаваемый в MARS.Twitch, должен быть в формате Twitch (#RRGGBB),
/// а не именем известного цвета вроде "Red".
/// </summary>
public class RewardHandlerColorTests
{
    [Fact]
    public void Цвет_Награды_Отдаётся_В_Hex()
    {
        var handler = new ColorProbeHandler();

        var snapshot = handler.CreateDefinitionSnapshot(isActive: true);

        Assert.Equal("#FF0000", snapshot.BackgroundColor);
        Assert.Equal("#FF0000", handler.BuildCreateRequest().BackgroundColor);
    }

    private sealed class ColorProbeHandler : RewardHandlerBase
    {
        public override int Cost { get; init; } = 10;
        public override string AlertDisplayName { get; set; } = "Red";
        public override Color Color { get; set; } = Color.FromArgb(255, 0, 0);

        public override Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public CreateCustomRewardsRequest BuildCreateRequest() =>
            (CreateCustomRewardsRequest)
                typeof(RewardHandlerBase)
                    .GetProperty(
                        "CreateCustomRewardsRequest",
                        BindingFlags.Instance | BindingFlags.NonPublic
                    )!
                    .GetValue(this)!;
    }
}
