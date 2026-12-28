namespace MARS.Discord.Application.Models;

/// <summary>Состояние периодической проверки техканала Discord.</summary>
public enum DiscordHealthProbeState
{
    Disabled,
    ConfigError,
    Idle,
    Checking,
    Succeeded,
    Failed,
}
