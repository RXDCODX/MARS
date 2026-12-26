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

    [Fact]
    public void Build_Пустой_Список_Даёт_Пустые_Результаты()
    {
        var (bindings, ambiguous) = TwitchRewardAlertBindings.Build([]);

        Assert.Empty(bindings);
        Assert.Empty(ambiguous);
    }

    [Fact]
    public void Build_Игнорирует_Пустые_И_Некорректные_Id()
    {
        var (bindings, ambiguous) = TwitchRewardAlertBindings.Build([
            (100, Guid.Empty.ToString()),
            (100, " "),
            (100, string.Empty),
            (200, null),
        ]);

        Assert.Empty(bindings);
        Assert.Empty(ambiguous);
    }

    [Fact]
    public void Build_Разные_Валидные_Id_Одной_Стоимости_Неоднозначны()
    {
        var (bindings, ambiguous) = TwitchRewardAlertBindings.Build([
            (100, Guid.NewGuid().ToString()),
            (100, Guid.NewGuid().ToString()),
        ]);

        Assert.Empty(bindings);
        Assert.Equal([100], ambiguous);
    }

    [Fact]
    public void Build_Повтор_Одного_Id_Не_Делает_Стоимость_Неоднозначной()
    {
        var id = Guid.NewGuid();

        var (bindings, ambiguous) = TwitchRewardAlertBindings.Build([
            (100, id.ToString()),
            (100, id.ToString()),
        ]);

        Assert.Equal(id, Assert.Single(bindings).Value);
        Assert.Equal(100, Assert.Single(bindings).Key);
        Assert.Empty(ambiguous);
    }
}
