using MARS.Shared.Constants.Alerts;

namespace MARS.Shared.Constants.Alerts;

public static class AlertPlaybackStage
{
    /// <summary>Примитив смонтирован, показ начался.</summary>
    public const string Started = "started";

    /// <summary>Показ дошёл до конца без ошибок.</summary>
    public const string Played = "played";

    /// <summary>Показ завершился ошибкой или был снят без результата.</summary>
    public const string Failed = "failed";
}
