using static MARS.Shared.Constants.Tekken.TrackerSettingsConstants;

namespace MARS.Tekken.Domain.Entities;

public sealed class TrackerSettings
{
    public int Id { get; set; } = SingletonId;

    public int PollIntervalSeconds { get; set; } = DefaultPollIntervalSeconds;
}
