using System.Collections.Concurrent;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using MARS.TTS.Application.Models;
using MARS.TTS.Application.Ports;
using MARS.TTS.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace MARS.TTS.Application.Services;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class TtsQueueService(
    ITtsSynthesizer synthesizer,
    VoiceAssignmentService voices,
    ITtsBroadcaster broadcaster,
    ITtsHubPresence hubPresence,
    IOptions<TtsAssetsOptions> assetsOptions,
    ISevenTvEmoteService sevenTvEmoteService,
    IConfiguration configuration,
    IBusinessActivityLogger businessActivity,
    ILogger<TtsQueueService> logger
) : BackgroundService, ITtsQueue
{
    private readonly string _onnxDirectory = assetsOptions.Value.OnnxDirectory;
    private readonly bool _filterSevenTvEmotes = configuration.GetValue(
        "Tts:FilterSevenTvEmotes",
        true
    );
    private readonly ISevenTvEmoteService _sevenTvEmoteService = sevenTvEmoteService;
    private readonly ConcurrentQueue<QueuedMessage> _textQueue = new();
    private readonly ConcurrentDictionary<string, byte[]> _buffers = new();
    private readonly ConcurrentDictionary<string, DateTime> _dedup = new();
    private readonly ConcurrentDictionary<string, string> _assigned = new(
        StringComparer.OrdinalIgnoreCase
    );
    private readonly Lock _stateLock = new();
    private bool _isStopped;
    private double _volume = 1.0;
    private string? _lastSpeakerId;
    private const int MaxRendered = 64;
    private const long MaxBytes = 256 * 1024 * 1024;
    private const int MaxBufferedMessages = 50;
    private const int MaxBufferedChars = 4_000;
    private long _bufferBytes;
    private int _bufferedChars;

    /// <summary>
    /// Сколько фраза может ждать появления первого слушателя. Вход в голосовой
    /// канал Discord и handshake хаба занимают секунды; без этого окна ранний
    /// чат терялся бы целиком.
    /// </summary>
    internal TimeSpan ListenerGrace { get; set; } = TimeSpan.FromSeconds(5);

    internal int BufferedCount => _textQueue.Count;

    public bool IsStopped
    {
        get
        {
            lock (_stateLock)
            {
                return _isStopped;
            }
        }
    }

    public double Volume
    {
        get
        {
            lock (_stateLock)
            {
                return _volume;
            }
        }
    }

    public Task EnqueueAsync(ChatEventMessageEvent message, CancellationToken ct = default)
    {
        if (_isStopped)
        {
            logger.LogInformation("TTS queue is muted, dropping message {MessageId}", message.Id);
            return Task.CompletedTask;
        }
        if (string.IsNullOrWhiteSpace(message.Message))
        {
            logger.LogInformation("TTS queue dropping empty message {MessageId}", message.Id);
            return Task.CompletedTask;
        }
        if (!string.IsNullOrEmpty(message.Id) && _dedup.ContainsKey(message.Id))
        {
            logger.LogInformation("TTS queue dropping duplicate message {MessageId}", message.Id);
            return Task.CompletedTask;
        }

        if (!HasRoomFor(message.Message.Length))
        {
            logger.LogInformation(
                "TTS queue dropping message {MessageId}: buffer limit {LimitChars} characters exceeded",
                message.Id,
                MaxBufferedChars
            );
            return Task.CompletedTask;
        }

        _textQueue.Enqueue(new QueuedMessage(message, DateTime.UtcNow));
        Interlocked.Add(ref _bufferedChars, message.Message.Length);
        if (!string.IsNullOrEmpty(message.Id))
            _dedup[message.Id] = DateTime.UtcNow;
        logger.LogInformation(
            "TTS queue enqueued message {MessageId} from {UserName}",
            message.Id,
            message.UserName
        );
        return Task.CompletedTask;
    }

    public Task HandleDeletedAsync(string messageId, CancellationToken ct = default)
    {
        // remove from text queue by rebuilding (ConcurrentQueue has no Remove)
        var kept = new List<QueuedMessage>();
        var removedChars = 0;
        while (_textQueue.TryDequeue(out var queued))
        {
            if (queued.Message.Id != messageId)
                kept.Add(queued);
            else
                removedChars += queued.Message.Message.Length;
        }
        foreach (var queued in kept)
            _textQueue.Enqueue(queued);
        if (removedChars > 0)
            Interlocked.Add(ref _bufferedChars, -removedChars);
        // buffers for already-rendered deleted messages are left to TTL (finish playing)
        return Task.CompletedTask;
    }

    public Task SetMutedAsync(bool isMuted, double volume, CancellationToken ct = default)
    {
        var wasStopped = false;
        lock (_stateLock)
        {
            wasStopped = _isStopped;
            _isStopped = isMuted;
            _volume = Math.Clamp(volume, 0.0, 2.0);
        }
        if (isMuted)
        {
            while (_textQueue.TryDequeue(out _)) { }
            Interlocked.Exchange(ref _bufferedChars, 0);
        }
        _ = broadcaster.BroadcastStateChangedAsync(isMuted, _volume, ct);
        if (isMuted)
            _ = broadcaster.BroadcastStoppedAsync(ct);
        if (wasStopped != isMuted)
        {
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "tts",
                    Action = isMuted ? "muted" : "unmuted",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "service",
                    ActorDisplayName = "MARS.TTS",
                    SubjectType = "tts-queue",
                    Summary = isMuted ? "заглушил TTS" : "снял глушение TTS",
                }
            );
        }
        return Task.CompletedTask;
    }

    public Task SetVolumeAsync(double volume, CancellationToken ct = default)
    {
        var normalizedVolume = Math.Clamp(volume, 0.0, 2.0);
        var previousVolume = 0.0;
        var wasStopped = false;
        lock (_stateLock)
        {
            previousVolume = _volume;
            wasStopped = _isStopped;
            _volume = normalizedVolume;
            _isStopped = false;
        }
        _ = broadcaster.BroadcastStateChangedAsync(false, _volume, ct);
        if (wasStopped || Math.Abs(previousVolume - normalizedVolume) > 0.0001)
        {
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "tts",
                    Action = "volume-changed",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "service",
                    ActorDisplayName = "MARS.TTS",
                    SubjectType = "tts-queue",
                    Summary = "изменил громкость TTS",
                }
            );
        }
        return Task.CompletedTask;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (!_textQueue.TryPeek(out var queued))
            {
                await Task.Delay(50, stoppingToken);
                continue;
            }

            // Сообщения, пришедшие до первого слушателя, ждут его в пределах
            // ListenerGrace. Синтез не запускается, пока слушателя нет: ONNX
            // без получателя — потраченное впустую время.
            if (hubPresence.ConnectedClients == 0)
            {
                if (DateTime.UtcNow - queued.EnqueuedAt < ListenerGrace)
                {
                    await Task.Delay(50, stoppingToken);
                    continue;
                }

                if (_textQueue.TryDequeue(out var expired))
                {
                    Interlocked.Add(ref _bufferedChars, -expired.Message.Message.Length);
                    logger.LogInformation(
                        "TTS dropping message {MessageId}: no listeners within {GraceSeconds} seconds",
                        expired.Message.Id,
                        ListenerGrace.TotalSeconds
                    );
                }
                continue;
            }

            if (!_textQueue.TryDequeue(out var msg))
            {
                continue;
            }
            Interlocked.Add(ref _bufferedChars, -msg.Message.Message.Length);

            try
            {
                await ProcessAsync(msg.Message, stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "TTS failed for {User}", msg.Message.UserName);
            }
        }
    }

    private async Task ProcessAsync(ChatEventMessageEvent msg, CancellationToken ct)
    {
        var userId = msg.UserId;
        var (stylePath, voiceName, isNew) = voices.Resolve(userId);
        if (isNew)
        {
            var greeting = $"Привет, {msg.DisplayName}! Для тебя был выбран голос {voiceName}";
            await RenderAndPushAsync(msg, greeting, stylePath, ct, isGreeting: true);
        }
        var isConsecutive = userId == _lastSpeakerId;
        _lastSpeakerId = userId;
        var prefix = isConsecutive
            ? string.Empty
            : $"{(string.IsNullOrWhiteSpace(msg.DisplayName) ? msg.UserName : msg.DisplayName)} пишет: ";
        var filteredMessage = _filterSevenTvEmotes ? RemoveSevenTvEmotes(msg.Message) : msg.Message;
        if (string.IsNullOrWhiteSpace(filteredMessage))
        {
            logger.LogInformation(
                "TTS message {MessageId} became empty after filtering, skipping",
                msg.Id
            );
            return;
        }
        var text = prefix + filteredMessage;
        await RenderAndPushAsync(msg, text, stylePath, ct);
        logger.LogInformation(
            "TTS rendered message {MessageId} for {UserName}",
            msg.Id,
            msg.UserName
        );
    }

    private string RemoveSevenTvEmotes(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return string.Empty;
        }

        var words = message.Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );

        var filteredWords = words.Where(word => !_sevenTvEmoteService.IsEmote(word));

        return string.Join(' ', filteredWords).Trim();
    }

    private async Task RenderAndPushAsync(
        ChatEventMessageEvent msg,
        string text,
        string stylePath,
        CancellationToken ct,
        bool isGreeting = false
    )
    {
        if (string.IsNullOrWhiteSpace(text))
            return;
        if (_buffers.Count >= MaxRendered || _bufferBytes >= MaxBytes)
            return;
        var user = msg.User;
        var displayName = user?.AliasNickname ?? msg.DisplayName;
        var wav = await synthesizer.SynthesizeAsync(
            text,
            "na",
            _onnxDirectory,
            stylePath,
            8,
            1.05f,
            0.3f,
            ct
        );
        var id = Guid.NewGuid().ToString("N");
        _buffers[id] = wav.Wav;
        Interlocked.Add(ref _bufferBytes, wav.Wav.Length);
        _ = Task.Delay(TimeSpan.FromMinutes(10), ct)
            .ContinueWith(
                _ =>
                {
                    if (_buffers.TryRemove(id, out var b))
                        Interlocked.Add(ref _bufferBytes, -b.Length);
                },
                ct
            );
        await broadcaster.BroadcastAudioReadyAsync(
            id,
            msg.Id,
            wav.Wav,
            wav.SampleRate,
            (int)wav.Duration.TotalMilliseconds,
            new { msg.UserId, DisplayName = displayName },
            text,
            ct
        );
        if (!isGreeting)
        {
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "tts",
                    Action = "message-spoken",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "user",
                    ActorId = msg.UserId,
                    ActorDisplayName = displayName,
                    Platform = "Twitch",
                    SubjectType = "chat-message",
                    SubjectId = msg.Id,
                    Summary = "озвучил сообщение чата",
                }
            );
        }
    }

    /// <summary>
    /// Держит буфер текста в разумных пределах: при переполнении выбрасывается
    /// самое старое сообщение, а не свежий чат.
    /// </summary>
    private bool HasRoomFor(int incomingLength)
    {
        if (incomingLength > MaxBufferedChars)
        {
            return false;
        }

        while (true)
        {
            var chars = Volatile.Read(ref _bufferedChars);
            if (
                _textQueue.Count < MaxBufferedMessages
                && chars + incomingLength <= MaxBufferedChars
            )
            {
                return true;
            }

            if (!_textQueue.TryDequeue(out var dropped))
            {
                return true;
            }

            Interlocked.Add(ref _bufferedChars, -dropped.Message.Message.Length);
            logger.LogInformation(
                "TTS queue buffer is full, dropping oldest message {MessageId}",
                dropped.Message.Id
            );
        }
    }

    private sealed record QueuedMessage(ChatEventMessageEvent Message, DateTime EnqueuedAt);
}
