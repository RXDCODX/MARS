using MARS.Shared.Constants.Platform;
using Serilog.Events;

namespace MARS.Shared.Constants.Platform;

public static class TelegramLogLevelConstants
{
    /// <summary>Порог по умолчанию: ошибки и только они.</summary>
    public const LogEventLevel Default = LogEventLevel.Error;
}
