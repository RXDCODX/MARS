namespace MARS.Shared.Contracts.Alerts;

/// <summary>
/// Вариант исхода прогноза Channel Points в событии оверлея.
/// </summary>
public sealed class PredictionOutcomeEvent
{
    /// <summary>Идентификатор исхода Twitch.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Текст исхода.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Цвет исхода в форме строки Twitch.</summary>
    public string Color { get; set; } = string.Empty;

    /// <summary>Сколько Channel Points поставлено на исход.</summary>
    public long ChannelPoints { get; set; }
}
