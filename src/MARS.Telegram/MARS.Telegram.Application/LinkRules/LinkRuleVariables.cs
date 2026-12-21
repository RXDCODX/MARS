namespace MARS.Telegram.Application.LinkRules;

/// <summary>
/// Каталог переменных шаблона замены Telegram. Имена совпадают с ключами,
/// которые обработчик кладёт в <see cref="MARS.Shared.Kernel.Text.LinkRuleContext"/>,
/// а значения примеров используются REST-предпросмотром.
/// </summary>
public static class LinkRuleVariables
{
    private const string ChatId = "chatId";
    private const string ChatTitle = "chatTitle";
    private const string ChatType = "chatType";
    private const string MessageId = "messageId";
    private const string UserId = "userId";
    private const string Username = "username";
    private const string FirstName = "firstName";
    private const string LastName = "lastName";
    private const string DisplayName = "displayName";
    private const string UserMention = "userMention";
    private const string ChatMention = "chatMention";
    private const string MessageLink = "messageLink";
    private const string ReplyToId = "replyToId";
    private const string IsBot = "isBot";
    private const string Date = "date";
    private const string Time = "time";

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
            "Ссылка на исходный пост; доступна только в постах канала, в группах и личке пуста",
            "https://t.me/c/1234567890/42"
        ),
        new(
            MessageLink,
            "Ссылка на пост в канале или супергруппе; в личке и обычных группах пуста",
            "https://t.me/c/1234567890/42"
        ),
        new(ReplyToId, "Идентификатор сообщения, на которое отвечает автор", "41"),
        new(IsBot, "Признак бота у автора: true или false", "false"),
        new(Date, "Дата сообщения", "14.12.2026"),
        new(Time, "Время сообщения", "12:34"),
    ];
}
