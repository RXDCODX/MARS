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

    public string? SessionId { get; set; } = "node-session";

    /// <summary>
    /// Подтверждать окончание трека сразу после play. Выключено в тестах
    /// отката: тогда релей обязан ждать таймаут и применить расчётную паузу.
    /// </summary>
    public bool AutoRaiseTrackEnd { get; set; } = true;

    /// <summary>
    /// Результаты voice update по порядку. Пусто — используется
    /// <see cref="SendVoiceUpdateResult"/>. Нужно сценариям, где первая
    /// передача сессии отклоняется, а повторная проходит.
    /// </summary>
    public ConcurrentQueue<bool> VoiceUpdateResults { get; } = new();

    /// <summary>
    /// Вызывается внутри voice update до возврата результата: позволяет
    /// сменить <see cref="SessionId"/>, как будто узел переподключился во время
    /// запроса.
    /// </summary>
    public Action? VoiceUpdateCallback { get; set; }

    /// <summary>Задерживает загрузку трека, чтобы очередь успела накопиться.</summary>
    public TaskCompletionSource? LoadTrackGate { get; set; }

    public ConcurrentQueue<string> ConnectCalls { get; } = new();

    public ConcurrentQueue<VoiceUpdate> VoiceUpdates { get; } = new();

    public ConcurrentQueue<string> LoadedUrls { get; } = new();

    public ConcurrentQueue<string> PlayedTracks { get; } = new();

    public ConcurrentQueue<ulong> StoppedGuilds { get; } = new();

    public ConcurrentQueue<ulong> DestroyedGuilds { get; } = new();

    public event Action<string>? NodeReady;

    public event Action<LavalinkTrackEndEvent>? TrackEnded;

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
        VoiceUpdateCallback?.Invoke();

        if (VoiceUpdateResults.TryDequeue(out var result))
        {
            return Task.FromResult(result);
        }

        return Task.FromResult(SendVoiceUpdateResult);
    }

    public async Task<string?> LoadTrackAsync(
        string url,
        CancellationToken cancellationToken = default
    )
    {
        LoadedUrls.Enqueue(url);

        var gate = LoadTrackGate;
        if (gate is not null)
        {
            await gate.Task.WaitAsync(cancellationToken);
        }

        return EncodedTrack;
    }

    public Task PlayAsync(
        ulong guildId,
        string encodedTrack,
        CancellationToken cancellationToken = default
    )
    {
        PlayedTracks.Enqueue(encodedTrack);

        if (AutoRaiseTrackEnd)
        {
            RaiseTrackEnd(guildId, encodedTrack, "FINISHED");
        }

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

    public void RaiseNodeReady(string sessionId)
    {
        SessionId = sessionId;
        NodeReady?.Invoke(sessionId);
    }

    public void RaiseTrackEnd(
        ulong guildId,
        string? encoded,
        string reason,
        string? identifier = null
    ) => TrackEnded?.Invoke(new LavalinkTrackEndEvent(guildId, encoded, reason, identifier));

    internal sealed record VoiceUpdate(
        ulong GuildId,
        ulong ChannelId,
        string SessionId,
        string Token,
        string Endpoint
    );
}
