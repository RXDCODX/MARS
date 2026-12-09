using MARS.Discord.Application.Models;

namespace MARS.Discord.Infrastructure.Services.Gateway;

/// <summary>
/// Одно ожидание входа бота в голосовой канал: собирает
/// <c>VOICE_STATE_UPDATE</c> (SessionId) и <c>VOICE_SERVER_UPDATE</c>
/// (Token, Endpoint) в любом порядке и завершается, когда пришли оба.
/// </summary>
/// <remarks>
/// Ожидание может быть общим для нескольких вызывающих: повторный вход в тот же
/// канал присоединяется к уже идущему ожиданию, а не создаёт второе. Число
/// ссылок считает <see cref="VoiceJoinCoordinator"/>.
/// </remarks>
internal sealed class VoiceJoinAttempt
{
    private readonly Lock _lock = new();
    private readonly TaskCompletionSource<DiscordVoiceSession> _completion = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );
    private string? _sessionId;
    private string? _endpoint;
    private string? _token;
    private bool _completed;
    private int _references = 1;

    internal VoiceJoinAttempt(ulong guildId, ulong channelId)
    {
        GuildId = guildId;
        ChannelId = channelId;
    }

    internal ulong GuildId { get; }

    internal ulong ChannelId { get; }

    internal Task<DiscordVoiceSession> Completion => _completion.Task;

    internal bool IsCompleted => _completion.Task.IsCompleted;

    /// <summary>
    /// Добавляет ещё одного ожидающего. Ожидание снимается только после того,
    /// как от него откажутся все ссылки.
    /// </summary>
    internal void AddReference() => Interlocked.Increment(ref _references);

    /// <summary>Снимает ссылку и возвращает число оставшихся.</summary>
    internal int ReleaseReference() => Interlocked.Decrement(ref _references);

    internal void ObserveVoiceState(ulong? channelId, string? sessionId)
    {
        // Событие чужого канала (в том числе выход с channel_id = null) не
        // относится к этому входу и не должно его завершать.
        if (channelId != ChannelId || string.IsNullOrWhiteSpace(sessionId))
        {
            return;
        }

        lock (_lock)
        {
            _sessionId = sessionId;
            CompleteIfReady();
        }
    }

    internal void ObserveVoiceServer(string? endpoint, string? token)
    {
        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(token))
        {
            return;
        }

        lock (_lock)
        {
            _endpoint = endpoint;
            _token = token;
            CompleteIfReady();
        }
    }

    private void CompleteIfReady()
    {
        if (
            _completed
            || string.IsNullOrWhiteSpace(_sessionId)
            || string.IsNullOrWhiteSpace(_endpoint)
            || string.IsNullOrWhiteSpace(_token)
        )
        {
            return;
        }

        _completed = true;
        _completion.TrySetResult(
            new DiscordVoiceSession(GuildId, ChannelId, _sessionId, _token, _endpoint)
        );
    }
}
