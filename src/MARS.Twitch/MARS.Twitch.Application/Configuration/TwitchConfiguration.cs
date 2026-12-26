using MARS.Shared.Constants.Twitch;
using static MARS.Shared.Constants.Twitch.TwitchConfigurationConstants;

namespace MARS.Twitch.Application.Configuration;

public class TwitchConfiguration
{
#pragma warning disable CS8618
    public string ClientId { get; set; }
    public string ClientSecret { get; set; }

    /// <summary>
    /// Полный адрес обработчика кода авторизации — тот, что подставляется в
    /// ссылку авторизации и в обмен кода на токен.
    /// </summary>
    /// <remarks>
    /// Twitch требует, чтобы адрес совпадал в обоих местах, а внутри контейнера
    /// адрес самого сервиса браузеру недоступен: снаружи сервис публикуется через
    /// Gateway. Не задан — берётся адрес сервиса, чего хватает для запуска на хосте.
    /// </remarks>
    public string AuthRedirectUri { get; set; }

    /// <summary>
    /// Как часто повторяется просьба пройти авторизацию, пока токена нет.
    /// </summary>
    /// <remarks>
    /// Не задано — сутки. Меньше значит заметнее в чате, но чаще спам: цикл старта
    /// повторяет попытку каждые 30 секунд, и просьба без интервала уходила бы
    /// постоянно.
    /// </remarks>
    public TimeSpan AuthRequestInterval { get; set; } = TimeSpan.FromDays(1);
#pragma warning restore CS8618

    public string TransportProtocol { get; set; } = "WebSocket";

    /// <summary>
    /// Канал, в котором активный бот-аккаунт проверяет доставку сообщений.
    /// </summary>
    /// <remarks>
    /// По умолчанию <see cref="TwitchConstants.BotName"/>. Пустое значение
    /// заменяется значением по умолчанию при чтении настройки.
    /// </remarks>
    public string ChatProbeChannel { get; set; } = TwitchConstants.BotName;

    /// <summary>Интервал между активными проверками чата. По умолчанию 30 минут.</summary>
    public TimeSpan ChatProbeInterval { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Ожидание готовности канала и подтверждения проверки. По умолчанию 30 секунд.
    /// </summary>
    public TimeSpan ChatProbeTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Допустимое время без входящего PING от Twitch. По умолчанию 10 минут.
    /// </summary>
    public TimeSpan ChatPingTimeout { get; set; } = TimeSpan.FromMinutes(10);
}
