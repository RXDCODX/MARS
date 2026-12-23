namespace MARS.Shared.Constants.MediaStorage;

/// <summary>
/// Расписание фонового прохода по мемам и дайджеста перекодирования.
/// </summary>
public static class MemeMediaTranscodeWorkerConstants
{
    /// <summary>Интервал прохода. В монолите — три часа.</summary>
    public static readonly TimeSpan PassInterval = TimeSpan.FromHours(3);

    /// <summary>Дайджест отправляется не чаще одного раза в сутки.</summary>
    public static readonly TimeSpan DigestInterval = TimeSpan.FromHours(24);

    /// <summary>Доставленные записи хранятся как аудит и старше этого срока удаляются.</summary>
    public static readonly TimeSpan DigestRetention = TimeSpan.FromDays(30);
}
