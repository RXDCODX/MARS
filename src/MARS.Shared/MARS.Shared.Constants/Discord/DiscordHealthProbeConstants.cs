using MARS.Shared.Constants.Discord;

namespace MARS.Shared.Constants.Discord;

public static class DiscordHealthProbeConstants
{
    public const string DiscordApiBaseUrl = "https://discord.com/api/v10/";
    public const int IntervalSeconds = 600;
    public const int EchoTimeoutSeconds = 30;
    public const int ManualTimeoutSeconds = 35;
    public const int RestTimeoutSeconds = 10;
    public const int SettingRetryInitialMilliseconds = 2_000;
    public const int SettingRetryMaxSeconds = 60;
    public const int StopTimeoutSeconds = 5;
}
