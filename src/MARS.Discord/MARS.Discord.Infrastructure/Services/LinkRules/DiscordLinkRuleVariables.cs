namespace MARS.Discord.Infrastructure.Services.LinkRules;

/// <summary>
/// Переменные шаблонов замены Discord. Каталог для панели и значения для
/// сообщения живут в одном месте, чтобы UI не предлагал переменную, которой
/// обработчик не умеет подставить.
/// </summary>
public static class DiscordLinkRuleVariables
{
    private const string ExampleChannelId = "123456789012345678";
    private const string ExampleGuildId = "987654321098765432";

    public static IReadOnlyList<LinkRuleVariableDescriptor> Catalog { get; } =
    [
        new("chatId", "Идентификатор чата (канала)", ExampleChannelId),
        new("chatTitle", "Название канала", "general"),
        new("chatType", "Тип чата", "guild"),
        new("guildId", "Идентификатор гильдии", ExampleGuildId),
        new("channelId", "Идентификатор канала", ExampleChannelId),
        new("channelMention", "Упоминание канала", $"<#{ExampleChannelId}>"),
        new("messageId", "Идентификатор сообщения", "111222333444555666"),
        new("userId", "Идентификатор автора", "777888999000111222"),
        new("username", "Имя автора", "pyro"),
        new("displayName", "Отображаемое имя автора", "Pyro"),
        new("userMention", "Упоминание автора", "<@777888999000111222>"),
        new(
            "messageLink",
            "Ссылка на сообщение",
            $"https://discord.com/channels/{ExampleGuildId}/{ExampleChannelId}/111222333444555666"
        ),
        new("replyToId", "Идентификатор сообщения, на которое отвечают", "999888777666555444"),
        new("isBot", "Автор — бот", "false"),
        new("date", "Дата сообщения", "14.12.2026"),
        new("time", "Время сообщения", "12:30"),
    ];

    /// <summary>
    /// Примерные значения для предпросмотра: каждое имя каталога получает
    /// значение, иначе предпросмотр молча не срабатывал бы на переменных.
    /// </summary>
    public static IReadOnlyDictionary<string, string?> CreatePreviewValues()
    {
        var values = new Dictionary<string, string?>(StringComparer.Ordinal);

        foreach (var variable in Catalog)
        {
            values[variable.Name] = variable.Example;
        }

        return values;
    }
}
