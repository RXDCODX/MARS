namespace MARS.Telegram.Application.Services;

/// <summary>Порт доставки сообщений через принадлежащего сервису Telegram-бота.</summary>
public interface ITelegramMessageSender
{
    Task<int> SendToAdminsAsync(string message, CancellationToken cancellationToken);
    Task<bool> SendAsync(long chatId, string message, CancellationToken cancellationToken);

    Task<bool> SendAsync(
        long chatId,
        string message,
        long replyToMessageId,
        CancellationToken cancellationToken
    );

    Task<int> SendPlainToChatsAsync(
        IReadOnlyList<long> chatIds,
        string message,
        CancellationToken cancellationToken
    );
}

/// <summary>
/// Доставка администраторам с идентификаторами получателей: позволяет
/// проверить, что одно и то же сообщение дошло до одного и того же админа.
/// </summary>
public interface ITelegramAdminMessageSender
{
    Task<IReadOnlyList<long>> SendToAdminsWithRecipientsAsync(
        string message,
        CancellationToken cancellationToken
    );
}
