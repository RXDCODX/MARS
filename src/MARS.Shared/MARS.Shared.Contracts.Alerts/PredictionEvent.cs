namespace MARS.Shared.Contracts.Alerts;

/// <summary>
/// Состояние прогноза Channel Points для оверлея.
/// Направление: MARS.Alerts → MARS.ClientUi.
/// </summary>
public sealed class PredictionEvent : OverlayEventAbstract
{
    /// <summary>Идентификатор прогноза Twitch.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Заголовок прогноза.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Фаза прогноза: <c>active</c>, <c>locked</c>, <c>resolved</c> или <c>canceled</c>.</summary>
    public string Phase { get; set; } = string.Empty;

    /// <summary>Когда прогноз начался.</summary>
    public DateTimeOffset? StartedAt { get; set; }

    /// <summary>Когда приём ставок закрывается (для <c>active</c> и <c>locked</c>).</summary>
    public DateTimeOffset? LocksAt { get; set; }

    /// <summary>Когда прогноз завершился (для <c>resolved</c> и <c>canceled</c>).</summary>
    public DateTimeOffset? EndedAt { get; set; }

    /// <summary>Идентификатор выигравшего исхода; <see langword="null"/>, пока победитель неизвестен.</summary>
    public string? WinningOutcomeId { get; set; }

    /// <summary>Исходы прогноза.</summary>
    public List<PredictionOutcomeEvent> Outcomes { get; set; } = [];
}
