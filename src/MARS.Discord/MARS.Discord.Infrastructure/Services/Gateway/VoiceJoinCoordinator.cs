using MARS.Discord.Application.Models;

namespace MARS.Discord.Infrastructure.Services.Gateway;

/// <summary>
/// Ожидание пары <c>VOICE_STATE_UPDATE</c> + <c>VOICE_SERVER_UPDATE</c> при
/// входе бота в голосовой канал и кэш уже полученных voice-сессий.
/// </summary>
/// <remarks>
/// <para>
/// Координатор вынесен из <see cref="DiscordGatewayService"/>, чтобы гонки
/// ожиданий и кэш можно было проверить без сети и живого Discord: он не знает
/// про DSharpPlus и работает только с идентификаторами и уже полученными
/// значениями. Отправка op 4 приходит снаружи делегатом.
/// </para>
/// <para>
/// На гильдию допускается один незавершённый вход. Пока ожидание в канале не
/// завершено, второй вход в <b>другой</b> канал той же гильдии отклоняется
/// (<see cref="VoiceJoinStatus.Rejected"/>), а не подменяет ожидание: иначе
/// первый вызывающий гарантированно получил бы таймаут, хотя события пришли.
/// Повторный вход в тот же канал присоединяется к текущему ожиданию, а вход в
/// канал, сессия которого ещё лежит в кэше, вообще не отправляет op 4.
/// </para>
/// </remarks>
internal sealed class VoiceJoinCoordinator
{
    internal static readonly TimeSpan DefaultSessionCacheLifetime = TimeSpan.FromSeconds(30);

    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _sessionCacheLifetime;
    private readonly Lock _lock = new();
    private readonly Dictionary<ulong, VoiceJoinAttempt> _waiters = [];
    private readonly Dictionary<ulong, CachedVoiceSession> _sessions = [];

    /// <summary>
    /// Последняя полученная voice-сессия гильдии без срока давности. Пока бот
    /// находится в канале, Discord не отзывает её token/endpoint, поэтому после
    /// переподключения узла Lavalink её можно передать новой сессии узла, не
    /// выходя из канала и не ожидая повторной пары событий gateway.
    /// </summary>
    private readonly Dictionary<ulong, DiscordVoiceSession> _lastSessions = [];

    internal VoiceJoinCoordinator(
        TimeProvider? timeProvider = null,
        TimeSpan? sessionCacheLifetime = null
    )
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _sessionCacheLifetime = sessionCacheLifetime ?? DefaultSessionCacheLifetime;
    }

    /// <summary>Сколько ожиданий входа сейчас зарегистрировано.</summary>
    internal int PendingJoinCount
    {
        get
        {
            lock (_lock)
            {
                return _waiters.Count;
            }
        }
    }

    /// <summary>
    /// Входит в канал: отдаёт сессию из кэша, присоединяется к уже идущему
    /// ожиданию того же канала или отправляет op 4 и ждёт пару событий.
    /// </summary>
    /// <param name="sendJoinRequest">
    /// Отправка op 4. Не вызывается при попадании в кэш и для второго
    /// вызывающего, который присоединился к чужому ожиданию.
    /// </param>
    /// <param name="timeout">Предел ожидания пары событий.</param>
    internal async Task<VoiceJoinResult> JoinAsync(
        ulong guildId,
        ulong channelId,
        Func<CancellationToken, Task> sendJoinRequest,
        TimeSpan timeout,
        CancellationToken cancellationToken
    )
    {
        VoiceJoinAttempt attempt;
        var ownsRequest = false;

        lock (_lock)
        {
            var cached = GetCachedSessionCore(guildId, channelId);
            if (cached is not null)
            {
                return new VoiceJoinResult(VoiceJoinStatus.AlreadyJoined, cached);
            }

            if (_waiters.TryGetValue(guildId, out var existing))
            {
                if (existing.ChannelId == channelId)
                {
                    existing.AddReference();
                    attempt = existing;
                }
                else if (!existing.IsCompleted)
                {
                    // Не подменяем чужое ожидание: его вызывающий уже ждёт
                    // события, которые придут именно для его канала.
                    return new VoiceJoinResult(VoiceJoinStatus.Rejected, null);
                }
                else
                {
                    attempt = new VoiceJoinAttempt(guildId, channelId);
                    _waiters[guildId] = attempt;
                    ownsRequest = true;
                }
            }
            else
            {
                attempt = new VoiceJoinAttempt(guildId, channelId);
                _waiters[guildId] = attempt;
                ownsRequest = true;
            }
        }

        using var timeoutCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken
        );
        timeoutCancellation.CancelAfter(timeout);

        try
        {
            if (ownsRequest)
            {
                await sendJoinRequest(timeoutCancellation.Token);
            }

            var session = await attempt.Completion.WaitAsync(timeoutCancellation.Token);
            StoreSession(session);
            return new VoiceJoinResult(VoiceJoinStatus.Joined, session);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Отмена взведена собственным таймаутом: у вызывающего всё в порядке.
            return new VoiceJoinResult(VoiceJoinStatus.TimedOut, null);
        }
        finally
        {
            EndJoin(attempt);
        }
    }

    /// <summary>
    /// <c>VOICE_STATE_UPDATE</c> бота. События других каналов и гильдий
    /// игнорируются.
    /// </summary>
    internal void ObserveVoiceState(ulong guildId, ulong? channelId, string? sessionId)
    {
        VoiceJoinAttempt? attempt;
        lock (_lock)
        {
            _waiters.TryGetValue(guildId, out attempt);
        }

        attempt?.ObserveVoiceState(channelId, sessionId);
    }

    /// <summary>
    /// <c>VOICE_SERVER_UPDATE</c>. Событие адресовано гильдии, поэтому
    /// ожидание ищется по ней, а не по каналу.
    /// </summary>
    internal void ObserveVoiceServer(ulong guildId, string? endpoint, string? token)
    {
        VoiceJoinAttempt? attempt;
        lock (_lock)
        {
            _waiters.TryGetValue(guildId, out attempt);
        }

        attempt?.ObserveVoiceServer(endpoint, token);
    }

    /// <summary>
    /// Последняя voice-сессия гильдии независимо от срока жизни короткого кэша.
    /// </summary>
    /// <remarks>
    /// Возвращается до тех пор, пока сессия не будет сброшена
    /// (<see cref="ClearSession"/>), то есть пока бот не вышел из канала.
    /// Нужна восстановлению плеера после переподключения узла Lavalink: в канале
    /// бот остаётся, и повторный op 4 не даст новых событий gateway.
    /// </remarks>
    internal DiscordVoiceSession? GetLastSession(ulong guildId)
    {
        lock (_lock)
        {
            return _lastSessions.TryGetValue(guildId, out var session) ? session : null;
        }
    }

    internal void ClearSession(ulong guildId)
    {
        lock (_lock)
        {
            _sessions.Remove(guildId);
            _lastSessions.Remove(guildId);
        }
    }

    internal void ClearAllSessions()
    {
        lock (_lock)
        {
            _sessions.Clear();
            _lastSessions.Clear();
        }
    }

    private DiscordVoiceSession? GetCachedSessionCore(ulong guildId, ulong channelId)
    {
        if (!_sessions.TryGetValue(guildId, out var cached))
        {
            return null;
        }

        if (_timeProvider.GetUtcNow() - cached.CachedAtUtc >= _sessionCacheLifetime)
        {
            _sessions.Remove(guildId);
            return null;
        }

        return cached.Session.ChannelId == channelId ? cached.Session : null;
    }

    private void StoreSession(DiscordVoiceSession session)
    {
        lock (_lock)
        {
            _sessions[session.GuildId] = new CachedVoiceSession(session, _timeProvider.GetUtcNow());
            _lastSessions[session.GuildId] = session;
        }
    }

    private void EndJoin(VoiceJoinAttempt attempt)
    {
        lock (_lock)
        {
            if (attempt.ReleaseReference() > 0)
            {
                return;
            }

            if (
                _waiters.TryGetValue(attempt.GuildId, out var current)
                && ReferenceEquals(current, attempt)
            )
            {
                _waiters.Remove(attempt.GuildId);
            }
        }
    }

    internal enum VoiceJoinStatus
    {
        /// <summary>Пара событий пришла, сессия получена.</summary>
        Joined,

        /// <summary>Сессия этого канала ещё лежит в кэше.</summary>
        AlreadyJoined,

        /// <summary>Уже идёт вход в другой канал этой гильдии.</summary>
        Rejected,

        /// <summary>Discord не прислал пару событий за отведённое время.</summary>
        TimedOut,
    }

    internal readonly record struct VoiceJoinResult(
        VoiceJoinStatus Status,
        DiscordVoiceSession? Session
    );

    private sealed record CachedVoiceSession(
        DiscordVoiceSession Session,
        DateTimeOffset CachedAtUtc
    );
}
