namespace MARS.Telegram.Application.Configuration;

/// <summary>
/// Параметры восстановления пользовательского подключения к Telegram.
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
    public const string SectionName = "Telegram:Connection";

    /// <summary>Первая пауза перед повтором входа.</summary>
    public int InitialDelaySeconds { get; set; } = 5;

    /// <summary>Потолок паузы между повторами.</summary>
    public int MaxDelaySeconds { get; set; } = 300;

    /// <summary>
    /// Как часто проверять, что установленное подключение ещё живо. Ноль или
    /// отрицательное значение отключает пробу.
    /// </summary>
    public int ProbeIntervalSeconds { get; set; } = 300;
}
