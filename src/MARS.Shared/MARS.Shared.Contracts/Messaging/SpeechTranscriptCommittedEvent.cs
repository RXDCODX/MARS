namespace MARS.Shared.Contracts.Messaging;

/// <summary>
/// Событие распознанной речи, подтверждённой браузером.
/// </summary>
/// <remarks>
/// Направление: <c>ИЗ MARS.Alerts (браузер) => В подписчиков</c>. Публикуется
/// REST-эндпоинтом <c>POST /api/Alerts/speech/commits</c> и используется
/// голосовой активацией алертов; контракт переиспользуемый, чтобы будущие
/// подписчики могли читать тот же поток без нового REST-маршрута.
/// </remarks>
public sealed class SpeechTranscriptCommittedEvent : IMarsEventMessage
{
    /// <summary>Идентификатор вкладки/сессии распознавания речи.</summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>Распознанный текст, подтверждённый браузером.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Момент подтверждения текста в UTC.</summary>
    public DateTime CommittedAtUtc { get; set; } = DateTime.UtcNow;
}
