namespace MARS.Shared.Constants.Steam;

/// <summary>Окно антифлуда исходящих сообщений Steam.</summary>
public static class InMemoryOutboundRateLimiterConstants
{
    /// <summary>
    /// Окно, в течение которого повторная отправка в тот же канал назначения
    /// отклоняется. Живёт в памяти намеренно: после рестарта одна лишняя
    /// ссылка безобидна, а запись в базу на каждое сообщение — нет.
    /// </summary>
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(10);
}
