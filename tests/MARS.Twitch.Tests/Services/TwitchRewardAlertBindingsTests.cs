using MARS.Twitch.Infrastructure.Services.ChannelRewards;

namespace MARS.Twitch.Tests.Services;

public class TwitchRewardAlertBindingsTests
{
    [Fact]
    public void Build_Включает_Уникальные_Стоимости_И_Пропускает_Неоднозначные()
    {
        var firstGuid = Guid.NewGuid();
        var secondGuid = Guid.NewGuid();
        var duplicateGuid = Guid.NewGuid();

        var (bindings, ambiguous) = TwitchRewardAlertBindings.Build([
            (300, secondGuid.ToString()),
            (100, firstGuid.ToString()),
            (100, firstGuid.ToString()),
            (200, Guid.NewGuid().ToString()),
            (200, duplicateGuid.ToString()),
            (400, "not-a-guid"),
            (0, Guid.NewGuid().ToString()),
        ]);

        Assert.Equal(new[] { 100, 300 }, bindings.Keys);
        Assert.Equal(firstGuid, bindings[100]);
        Assert.Equal(secondGuid, bindings[300]);
        Assert.Equal(new[] { 200 }, ambiguous);
    }
}
