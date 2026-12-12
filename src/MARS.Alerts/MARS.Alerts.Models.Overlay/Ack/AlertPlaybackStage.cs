namespace MARS.Alerts.Models.Overlay.Ack;

/// <summary>
/// Стадии отчёта оверлея о проигрывании. Строки, а не enum: они уходят на
/// провод в браузер и не должны зависеть от нумерации C#-перечисления.
/// </summary>
public static class AlertPlaybackStage
{
    /// <summary>Примитив смонтирован, показ начался.</summary>
    public const string Started = "started";

    /// <summary>Показ дошёл до конца без ошибок.</summary>
    public const string Played = "played";

    /// <summary>Показ завершился ошибкой или был снят без результата.</summary>
    public const string Failed = "failed";
}
