using MARS.Telegram.Domain.Entities;

namespace MARS.Telegram.Application.PyroAlerts;

/// <summary>
/// Соглашение об идентификаторах Telegram-чатов.
/// </summary>
/// <remarks>
/// Конфигурация и Bot API используют форму <c>-100XXXXXXXXXX</c>, а MTProto
/// присылает положительный native id канала. Сравнивать их напрямую нельзя:
/// без нормализации донатный чат никогда бы не совпал с сообщением.
/// </remarks>
public static class PyroAlertsChatId
{
    private const long ChannelIdOffset = 1_000_000_000_000L;

    /// <summary>Приводит идентификатор в форме Bot API к native id MTProto.</summary>
    public static long ToNative(long id) =>
        id <= -ChannelIdOffset ? -id - ChannelIdOffset
        : id < 0 ? -id
        : id;

    /// <summary>
    /// Приводит native id MTProto к форме Bot API: у канала <c>-100…</c>, у
    /// группы <c>-id</c>, у пользователя идентификатор положительный.
    /// </summary>
    public static long ToBotApi(long nativeId, TelegramPeerKind kind) =>
        kind switch
        {
            TelegramPeerKind.Channel => -ChannelIdOffset - nativeId,
            TelegramPeerKind.Chat => -nativeId,
            _ => nativeId,
        };

    /// <summary>Совпадает ли native id сообщения с настроенным идентификатором чата.</summary>
    public static bool Matches(long? configuredId, long nativeChatId) =>
        configuredId is { } id && ToNative(id) == nativeChatId;
}
