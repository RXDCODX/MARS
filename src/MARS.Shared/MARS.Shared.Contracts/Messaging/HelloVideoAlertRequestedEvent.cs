using MARS.MediaStorage.Models;
using MARS.Twitch.Models;

namespace MARS.Shared.Contracts.Messaging;

/// <summary>
/// Запрос на показ приветственного видео зрителю.
/// </summary>
/// <remarks>
/// Направление: <c>ИЗ MARS.Twitch => В MARS.Alerts</c>. Публикуется
/// <c>HelloVideoNotifier</c> вместо общего <see cref="RewardRedeemedEvent"/>:
/// hello-video требует подтверждения проигрывания, а общий reward-поток
/// обслуживает десятки обработчиков, которым ack не нужен.
/// <c>AttemptId</c> становится <c>CorrelationId</c> конверта оверлея и
/// возвращается в <see cref="OverlayPlaybackReportedEvent"/>.
/// </remarks>
public sealed class HelloVideoAlertRequestedEvent : IMarsEventMessage
{
    /// <summary>Идентификатор попытки показа; он же корреляция ack.</summary>
    public Guid AttemptId { get; set; }

    /// <summary>Идентификатор зрителя в Twitch.</summary>
    public string TwitchId { get; set; } = string.Empty;

    /// <summary>Отображаемое имя зрителя.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Цвет имени в чате.</summary>
    public string? ChatColor { get; set; }

    /// <summary>Текст сообщения зрителя, попавший в шаблон алерта.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Медиа, привязанное к зрителю.</summary>
    public Guid MediaInfoId { get; set; }

    /// <summary>
    /// Полное медиа, прочитанное публикующей стороной из MARS.MediaStorage.
    /// Потребитель не ходит в чужой сервис повторно.
    /// </summary>
    public MediaInfo? Media { get; set; }

    /// <summary>Пользователь для подстановки цвета и текста в шаблон алерта.</summary>
    public TwitchUserDto? User { get; set; }

    /// <summary>Момент публикации запроса.</summary>
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
}
