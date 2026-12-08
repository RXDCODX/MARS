using MARS.Telegram.Application.Models;

namespace MARS.Telegram.Infrastructure.MTProto.PrivateChannelsResender;

/// <summary>
/// Порт получения авторизованного пользовательского клиента.
/// </summary>
/// <remarks>
/// Пока подключения нет, <see cref="GetClientAsync"/> ждёт, а не бросает: сервис,
/// которому Telegram недоступен, обязан простаивать и не трогать базу. Смену
/// клиента (переавторизация, обрыв, повторный вход) подписчики узнают из
/// <see cref="StateChanged"/> и переподписываются на новый экземпляр.
/// </remarks>
public interface IWTelegramChannelClientProvider
{
    /// <summary>Смена состояния подключения; обработчик синхронный и короткий.</summary>
    event Action<TelegramConnectionState, IWTelegramChannelClient?>? StateChanged;

    /// <summary>Текущее состояние подключения.</summary>
    TelegramConnectionState State { get; }

    /// <summary>
    /// Ждёт подключения и отдаёт общий клиент. Отменяется токеном остановки
    /// службы.
    /// </summary>
    Task<IWTelegramChannelClient> GetClientAsync(CancellationToken cancellationToken = default);
}
