using System.Collections.Concurrent;
using MARS.Discord.Infrastructure.Services.Lavalink;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Заглушка узла Lavalink: запоминает команды и отдаёт заранее заданный
/// encoded-трек, поэтому воспроизведение проверяется без сети и без узла.
/// </summary>
internal sealed class FakeLavalinkNodeClient : ILavalinkNodeClient
{
    public bool IsConnected { get; set; }

    public bool ConnectResult { get; set; } = true;

    public bool SendVoiceUpdateResult { get; set; } = true;

    public string? EncodedTrack { get; set; } = "encoded-track";

    public ConcurrentQueue<string> ConnectCalls { get; } = new();

    public ConcurrentQueue<VoiceUpdate> VoiceUpdates { get; } = new();

    public ConcurrentQueue<string> LoadedUrls { get; } = new();

    public ConcurrentQueue<string> PlayedTracks { get; } = new();

    public ConcurrentQueue<ulong> StoppedGuilds { get; } = new();

    public ConcurrentQueue<ulong> DestroyedGuilds { get; } = new();

    public Task<bool> ConnectAsync(string botUserId, CancellationToken cancellationToken = default)
    {
        ConnectCalls.Enqueue(botUserId);
        IsConnected = ConnectResult;
        return Task.FromResult(ConnectResult);
    }

    public Task<bool> SendVoiceUpdateAsync(
        ulong guildId,
        string sessionId,
        string token,
        string endpoint,
        CancellationToken cancellationToken = default
    ) => SendVoiceUpdateAsync(guildId, 0, sessionId, token, endpoint, cancellationToken);

    public Task<bool> SendVoiceUpdateAsync(
        ulong guildId,
        ulong channelId,
        string sessionId,
        string token,
        string endpoint,
        CancellationToken cancellationToken = default
    )
    {
        VoiceUpdates.Enqueue(new VoiceUpdate(guildId, channelId, sessionId, token, endpoint));
        return Task.FromResult(SendVoiceUpdateResult);
    }

    public Task<string?> LoadTrackAsync(string url, CancellationToken cancellationToken = default)
    {
        LoadedUrls.Enqueue(url);
        return Task.FromResult(EncodedTrack);
    }

    public Task PlayAsync(
        ulong guildId,
        string encodedTrack,
        CancellationToken cancellationToken = default
    )
    {
        PlayedTracks.Enqueue(encodedTrack);
        return Task.CompletedTask;
    }

    public Task StopAsync(ulong guildId, CancellationToken cancellationToken = default)
    {
        StoppedGuilds.Enqueue(guildId);
        return Task.CompletedTask;
    }

    public Task DestroyAsync(ulong guildId, CancellationToken cancellationToken = default)
    {
        DestroyedGuilds.Enqueue(guildId);
        return Task.CompletedTask;
    }

    internal sealed record VoiceUpdate(
        ulong GuildId,
        ulong ChannelId,
        string SessionId,
        string Token,
        string Endpoint
    );
}
