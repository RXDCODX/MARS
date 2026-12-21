using MARS.Shared.Constants.Telegram;
using MARS.Shared.Contracts.Commands.Catalog;
using MARS.Telegram.Host.Services.BotApi;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Приведение каталога MARS.Commands к ограничениям Bot API.
/// </summary>
/// <remarks>
/// Telegram отвечает 400 на весь список, если хотя бы одна команда не подходит
/// под его правила: имя из <c>[a-z0-9_]</c> длиной до 32 символов, описание
/// 3–256 символов, не больше 100 команд. Поэтому неподходящие записи обязаны
/// отбрасываться поштучно, а не ронять публикацию целиком.
/// </remarks>
public class TelegramCommandMenuTests
{
    [Fact]
    public void Меню_Нормализует_Имена_И_Сохраняет_Порядок()
    {
        var menu = TelegramCommandMenu.Build([
            Command("Help", "Справка по командам"),
            Command("/Start", "Стартовая команда"),
            Command("SR", "Текущий трек SoundRequest"),
        ]);

        Assert.Equal(["help", "start", "sr"], menu.Commands.Select(command => command.Command));
        Assert.Empty(menu.Rejected);
    }

    /// <summary>
    /// Меню общее для всех пользователей: администраторские команды в нём были бы
    /// доступны всем, а выполнялись только у администраторов.
    /// </summary>
    [Fact]
    public void Меню_Отбрасывает_Администраторские_Команды()
    {
        var menu = TelegramCommandMenu.Build([
            Command("help", "Справка по командам"),
            Command("whitelist", "Пользователи PyroAlerts", isAdmin: true),
        ]);

        Assert.Equal(["help"], menu.Commands.Select(command => command.Command));
        Assert.Single(menu.Rejected);
    }

    [Fact]
    public void Меню_Отбрасывает_Имена_Вне_Алфавита_BotApi()
    {
        var tooLong = new string('a', TelegramCommandMenuConstants.MaxCommandLength + 1);

        var menu = TelegramCommandMenu.Build([
            Command("with space", "Пробел в имени"),
            Command("привет", "Кириллица в имени"),
            Command(tooLong, "Слишком длинное имя"),
            Command("$bad", "Знак доллара в имени"),
        ]);

        Assert.Empty(menu.Commands);
        Assert.Equal(4, menu.Rejected.Count);
    }

    /// <summary>
    /// Описание короче трёх символов Telegram не принимает; имя команды говорит о
    /// ней больше пустой строки, но само может быть слишком коротким — тогда
    /// запись отбрасывается.
    /// </summary>
    [Fact]
    public void Меню_Подставляет_Имя_Вместо_Короткого_Описания()
    {
        var menu = TelegramCommandMenu.Build([Command("help", "  "), Command("sr", string.Empty)]);

        Assert.Equal(["help"], menu.Commands.Select(command => command.Command));
        Assert.Equal("help", menu.Commands[0].Description);
        Assert.Single(menu.Rejected);
    }

    [Fact]
    public void Меню_Обрезает_Длинное_Описание()
    {
        var menu = TelegramCommandMenu.Build([Command("long", new string('я', 300))]);

        Assert.Single(menu.Commands);
        Assert.Equal(
            TelegramCommandMenuConstants.MaxDescriptionLength,
            menu.Commands[0].Description.Length
        );
    }

    /// <summary>
    /// Обрезка не должна разрывать суррогатную пару: половинка эмодзи делает
    /// запрос невалидным, и Telegram отклоняет его целиком.
    /// </summary>
    [Fact]
    public void Меню_Не_Разрывает_Суррогатную_Пару_При_Обрезке()
    {
        var description =
            new string('a', TelegramCommandMenuConstants.MaxDescriptionLength - 1) + "😀";

        var menu = TelegramCommandMenu.Build([Command("emoji", description)]);

        Assert.Single(menu.Commands);
        Assert.Equal(
            TelegramCommandMenuConstants.MaxDescriptionLength - 1,
            menu.Commands[0].Description.Length
        );
        Assert.False(char.IsHighSurrogate(menu.Commands[0].Description[^1]));
    }

    [Fact]
    public void Меню_Убирает_Повторы_Имён_Без_Учёта_Регистра()
    {
        var menu = TelegramCommandMenu.Build([
            Command("help", "Справка по командам"),
            Command("Help", "Справка ещё раз"),
        ]);

        Assert.Single(menu.Commands);
        Assert.Single(menu.Rejected);
    }

    [Fact]
    public void Меню_Ограничено_Ста_Командами()
    {
        var catalog = Enumerable
            .Range(0, TelegramCommandMenuConstants.MaxCommands + 50)
            .Select(index => Command($"command{index}", "Описание команды"));

        var menu = TelegramCommandMenu.Build(catalog);

        Assert.Equal(TelegramCommandMenuConstants.MaxCommands, menu.Commands.Count);
        Assert.Equal(50, menu.Rejected.Count);
    }

    private static TelegramCommand Command(string name, string description, bool isAdmin = false) =>
        new()
        {
            Name = name,
            Description = description,
            IsAdmin = isAdmin,
        };
}
