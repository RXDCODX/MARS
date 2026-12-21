using MARS.Shared.Constants.Platform;

namespace MARS.Shared.Constants.Platform;

public static class TelegramLogOptionsConstants
{
    public const string EnabledKey = "Telegram:LogEnabled";

    public const string MinimumLevelKey = "Telegram:LogMinimumLevel";

    public const string QueueCapacityKey = "Telegram:LogQueueCapacity";

    public const string MaxAttemptsKey = "Telegram:LogMaxAttempts";

    public const bool DefaultEnabled = true;

    public const string DefaultMinimumLevel = "Error";

    public const int DefaultQueueCapacity = 256;

    public const int DefaultMaxAttempts = 3;
}
