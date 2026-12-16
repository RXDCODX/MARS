namespace MARS.Tekken.Domain.Entities;

public sealed class TrackerSettings
{
    public const int SingletonId = 1;
    public const int DefaultPollIntervalSeconds = 45;
    public const int MinPollIntervalSeconds = 15;
    public const int MaxPollIntervalSeconds = 600;

    public int Id { get; set; } = SingletonId;

    public int PollIntervalSeconds { get; set; } = DefaultPollIntervalSeconds;
}
