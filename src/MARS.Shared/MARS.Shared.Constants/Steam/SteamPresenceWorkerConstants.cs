namespace MARS.Shared.Constants.Steam;

/// <summary>Расписание опроса presence целей Steam.</summary>
public static class SteamPresenceWorkerConstants
{
    /// <summary>Как часто сервис перечитывает presence целей.</summary>
    public static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    /// <summary>Пауза перед повторной попыткой, чтобы не долбить Steam и базу.</summary>
    public static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);
}
