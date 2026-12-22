namespace MARS.Telegram.Application.Services;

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
