namespace MARS.Tekken.Domain.Entities;

public sealed class TrackerSettings
{
    private const int SingletonId = 1;
    private const int DefaultPollIntervalSeconds = 45;
    private const int MinPollIntervalSeconds = 15;
    private const int MaxPollIntervalSeconds = 600;

    public int Id { get; set; } = SingletonId;

    public int PollIntervalSeconds { get; set; } = DefaultPollIntervalSeconds;
}
