namespace MARS.Telegram.Infrastructure.MTProto.BotService;

/// <summary>
/// Обработчик изменения состава канала/супергруппы.
/// </summary>
/// <remarks>
/// Нужен, чтобы доступ к PyroAlerts появлялся сразу после вступления и исчезал
/// после выхода или кика, не дожидаясь периодической сверки.
/// </remarks>
public interface ITelegramChatMembershipHandler
{
    Task HandleAsync(TL.UpdateChannelParticipant update, CancellationToken cancellationToken);
}
