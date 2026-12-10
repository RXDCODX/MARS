using MARS.Telegram.Application.Models;
using MARS.Telegram.Infrastructure.MTProto.Messaging;

namespace MARS.Telegram.Infrastructure.MTProto.BotService;

/// <summary>
/// Бот как источник подключения для остальных служб сервиса.
/// </summary>
/// <remarks>
/// Клиент один на сервис: он держит сессию в базе, подписан на обновления, и
/// второй экземпляр того же бота зашёл бы под другой сессией. Наружу отдаётся не
/// сам клиент, а узкая поверхность <see cref="ITelegramBotConnection"/> — иначе
/// каждый обработчик зависел бы от всей библиотеки и от её невиртуальных методов.
/// </remarks>
public interface ITelegramBotSession
{
    /// <summary>
    /// Подключение бота. Ждёт входа не дольше отведённого времени; если токен не
    /// задан — сразу сообщает об этом.
    /// </summary>
    Task<ITelegramBotConnection> GetAsync(CancellationToken cancellationToken);

    Task SynchronizeCommandMenuAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Пассивный снимок состояния: подключён ли бот, кто он и чем закончилась
    /// последняя попытка подключения. Не инициирует вход.
    /// </summary>
    TelegramBotSessionSnapshot? Snapshot { get; }

    /// <summary>Текущее состояние цикла подключения.</summary>
    TelegramConnectionState State { get; }

    /// <summary>Последняя ошибка подключения или <c>null</c>, если её не было.</summary>
    Exception? LastFailure { get; }

    /// <summary>
    /// Смена состояния подключения. Подписчики — метрика и журнал переходов;
    /// обработчики синхронные и обязаны быть быстрыми.
    /// </summary>
    event Action<TelegramConnectionState>? StateChanged;

    /// <summary>
    /// Принудительный вход заново: сбрасывает клиента, паузу и ожидание
    /// авторизации.
    /// </summary>
    Task ReconnectAsync(CancellationToken cancellationToken);
}
