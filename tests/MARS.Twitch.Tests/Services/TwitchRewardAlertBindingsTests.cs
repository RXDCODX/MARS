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
    public void Build_Стоимость_С_Валидным_И_Невалидным_Id_Неоднозначна()
    {
        var validGuid = Guid.NewGuid();
        var anotherValidGuid = Guid.NewGuid();

        var (bindings, ambiguous) = TwitchRewardAlertBindings.Build([
            (100, validGuid.ToString()),
            (100, "not-a-guid"),
            (200, anotherValidGuid.ToString()),
            (200, Guid.Empty.ToString()),
            (300, Guid.NewGuid().ToString()),
        ]);

        Assert.Equal([300], bindings.Keys);
        Assert.Equal([100, 200], ambiguous);
    }

    [Fact]
    public void Build_Группа_Только_С_Невалидными_Id_Пропускается_Молча()
    {
        var (bindings, ambiguous) = TwitchRewardAlertBindings.Build([
            (100, "not-a-guid"),
            (100, " "),
            (200, null),
            (300, Guid.NewGuid().ToString()),
        ]);

        Assert.Equal([300], bindings.Keys);
        Assert.Empty(ambiguous);
    }

    [Fact]
    public void ApplyChanges_Удаляет_Записи_По_Id_Без_Учёта_Регистра()
    {
        var deletedId = Guid.NewGuid().ToString();
        var keptId = Guid.NewGuid().ToString();

        var result = TwitchRewardAlertBindings.ApplyChanges(
            [(341, deletedId), (500, keptId)],
            [deletedId.ToUpperInvariant()],
            []
        );

        Assert.Equal([(500, keptId)], result);
    }

    [Fact]
    public void ApplyChanges_Заменяет_Запись_По_Upserted_Id_С_Новой_Стоимостью()
    {
        var id = Guid.NewGuid().ToString();

        var result = TwitchRewardAlertBindings.ApplyChanges([(341, id)], [], [(999, id)]);

        Assert.Equal([(999, id)], result);
    }

    [Fact]
    public void ApplyChanges_Добавляет_Новые_Upserted_И_Сохраняет_Неизменённые()
    {
        var existingId = Guid.NewGuid().ToString();
        var addedId = Guid.NewGuid().ToString();

        var result = TwitchRewardAlertBindings.ApplyChanges(
            [(341, existingId)],
            [],
            [(500, addedId)]
        );

        Assert.Equal([(341, existingId), (500, addedId)], result);
    }

    [Fact]
    public void ApplyChanges_Пустые_Списки_Дают_Пустой_Результат()
    {
        var result = TwitchRewardAlertBindings.ApplyChanges([], [], []);

        Assert.Empty(result);
    }

    [Fact]
    public void ApplyChanges_Замена_Награды_Одной_Стоимости_Привязывает_Новый_Guid()
    {
        var oldGuid = Guid.NewGuid();
        var newGuid = Guid.NewGuid();
        var keptGuid = Guid.NewGuid();
        var oldId = oldGuid.ToString();
        var newId = newGuid.ToString();
        var keptId = keptGuid.ToString();

        var reconciled = TwitchRewardAlertBindings.ApplyChanges(
            [(341, oldId), (500, keptId)],
            [oldId.ToUpperInvariant()],
            [(341, newId)]
        );
        var (bindings, ambiguous) = TwitchRewardAlertBindings.Build(reconciled);

        Assert.Equal(2, bindings.Count);
        Assert.Equal(newGuid, bindings[341]);
        Assert.Equal(keptGuid, bindings[500]);
        Assert.DoesNotContain(oldGuid, bindings.Values);
        Assert.Empty(ambiguous);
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
