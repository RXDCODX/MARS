namespace MARS.Telegram.Host.Services.BotApi;

/// <summary>Публикует меню команд бота в Telegram по каталогу MARS.Commands.</summary>
public interface ITelegramCommandMenuPublisher
{
    Task PublishAsync(CancellationToken cancellationToken);
}
