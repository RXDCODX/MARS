namespace MARS.Telegram.Application.LinkRules;

/// <summary>
/// Переменная шаблона замены: как она называется в правиле, что означает и
/// какое значение подставлять в предпросмотре.
/// </summary>
public sealed record LinkRuleVariableInfo(string Name, string Description, string Example);

/// <summary>
/// Каталог переменных шаблона замены Telegram. Имена совпадают с ключами,
/// которые обработчик кладёт в <see cref="MARS.Shared.Kernel.Text.LinkRuleContext"/>,
/// а значения примеров используются REST-предпросмотром.
/// </summary>
public static class LinkRuleVariables
{
    public const string ChatId = "chatId";
    public const string ChatTitle = "chatTitle";
    public const string ChatType = "chatType";
    public const string MessageId = "messageId";
    public const string UserId = "userId";
    public const string Username = "username";
    public const string FirstName = "firstName";
    public const string LastName = "lastName";
    public const string DisplayName = "displayName";
    public const string UserMention = "userMention";
    public const string ChatMention = "chatMention";
    public const string MessageLink = "messageLink";
    public const string ReplyToId = "replyToId";
    public const string IsBot = "isBot";
    public const string Date = "date";
    public const string Time = "time";

    public static IReadOnlyList<LinkRuleVariableInfo> All { get; } =
    [
        new(ChatId, "Идентификатор чата в соглашении Bot API", "-1001234567890"),
        new(ChatTitle, "Название чата; если запись не найдена — идентификатор", "MARS"),
        new(ChatType, "Тип чата: channel для поста канала, иначе chat", "channel"),
        new(MessageId, "Идентификатор исходного сообщения", "42"),
        new(UserId, "Идентификатор автора сообщения", "123456789"),
        new(Username, "Username автора без символа @", "mars_user"),
        new(FirstName, "Имя автора", "Иван"),
        new(LastName, "Фамилия автора", "Петров"),
        new(DisplayName, "Отображаемое имя автора", "Иван Петров"),
        new(UserMention, "Ссылка на автора для тега <a href=\"...\">", "tg://user?id=123456789"),
        new(
            ChatMention,
            "Ссылка на пост канала, для остальных чатов пуста",
            "https://t.me/c/1234567890/42"
        ),
        new(MessageLink, "Ссылка на исходное сообщение", "https://t.me/c/1234567890/42"),
        new(ReplyToId, "Идентификатор сообщения, на которое отвечает автор", "41"),
        new(IsBot, "Признак бота у автора: true или false", "false"),
        new(Date, "Дата сообщения", "14.12.2026"),
        new(Time, "Время сообщения", "12:34"),
    ];
}
