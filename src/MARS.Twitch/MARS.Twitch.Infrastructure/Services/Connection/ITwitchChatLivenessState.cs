namespace MARS.Twitch.Infrastructure.Services.Connection;

/// <summary>Диагностика активной проверки чата и входящих PING Twitch.</summary>
public interface ITwitchChatLivenessState
{
    TwitchChatLivenessSnapshot Snapshot { get; }

    void RecordPing(DateTimeOffset atUtc);

    void RecordProbe(DateTimeOffset atUtc, bool succeeded, string? error, int? latencyMs);
}
