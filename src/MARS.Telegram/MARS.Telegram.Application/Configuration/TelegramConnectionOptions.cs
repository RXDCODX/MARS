using static MARS.Shared.Constants.Telegram.TelegramConnectionOptionsConstants;

namespace MARS.Telegram.Application.Configuration;

/// <summary>
/// Параметры восстановления подключения к Telegram — общего для
/// пользовательского клиента и бота.
/// </summary>
/// <remarks>
/// Секция <c>Telegram:Connection</c>. Задержка растёт экспоненциально от
/// <see cref="InitialDelaySeconds"/> до <see cref="MaxDelaySeconds"/>, а проба
/// живости ходит в Telegram раз в <see cref="ProbeIntervalSeconds"/>. Значения в
/// секундах, а не в <see cref="TimeSpan"/>: конфигурация приходит из переменных
/// окружения, и «00:00:05» там читается хуже, чем «5».
/// </remarks>
public class TelegramConnectionOptions
{
    /// <summary>Первая пауза перед повтором входа.</summary>
    public int InitialDelaySeconds { get; set; } = 5;

    /// <summary>Потолок паузы между повторами.</summary>
    public int MaxDelaySeconds { get; set; } = 300;

    /// <summary>
    /// Как часто проверять, что установленное подключение ещё живо. Ноль или
    /// отрицательное значение отключает пробу.
    /// </summary>
    /// <remarks>
    /// Минута, а не пять: без пробы подключение бота один раз пережило обрыв
    /// транспорта на девятнадцать часов, потому что мёртвый клиент отдавался
    /// потребителям как рабочий.
    /// </remarks>
    public int ProbeIntervalSeconds { get; set; } = 60;

    /// <summary>
    /// Сколько ждать ответ на пробу. Зависший запрос — такой же признак мёртвого
    /// транспорта, как и ошибка: клиент библиотеки не принимает токен, поэтому
    /// ограничение накладывается на ожидание результата. Ноль или отрицательное
    /// значение означает «не ограничивать».
    /// </summary>
    public int ProbeTimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Предел одного лёгкого вызова клиента: отправка текста, пересылка,
    /// реакция, разрешение пира. Без него зависший вызов останавливает очередь
    /// обновлений бота (<c>reentrant: false</c>) целиком. Ноль или отрицательное
    /// значение означает «не ограничивать».
    /// </summary>
    public int CallTimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Предел вызова, который передаёт файл: отправка и скачивание медиа,
    /// загрузка файла, список участников канала. Отдельно от
    /// <see cref="CallTimeoutSeconds"/>: файл в двадцать мегабайт за полминуты
    /// может не уйти, и короткий предел рождал бы ложные сбои.
    /// </summary>
    public int MediaCallTimeoutSeconds { get; set; } = 300;
}
