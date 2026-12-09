using MARS.MediaStorage.Models;

namespace MARS.Shared.Contracts.Messaging;

/// <summary>
/// Wolverine-событие: участник донатного чата прислал медиа для оверлея.
/// Потребитель — MARS.Alerts (ветка <c>Alert</c> хаба).
/// </summary>
public sealed class PyroAlertRequested : IMarsEventMessage
{
    public required MediaInfo Media { get; init; }

    /// <summary>Идентификатор отправителя в Telegram.</summary>
    public long SenderUserId { get; init; }

    /// <summary>Отображаемое имя отправителя на момент отправки.</summary>
    public string? SenderName { get; init; }

    public PyroAlertSource Source { get; init; }
}
