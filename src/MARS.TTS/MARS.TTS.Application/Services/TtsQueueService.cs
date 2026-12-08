using System.Collections.Concurrent;
using MARS.Shared.Contracts.Messaging;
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
    ITtsPlaybackAvailability playbackAvailability,
    ITtsDiscordRelay discordRelay,
    IOptions<TtsAssetsOptions> assetsOptions,
    ILogger<TtsQueueService> logger,
    ISevenTvEmoteService sevenTvEmoteService,
    IConfiguration configuration
) : BackgroundService, ITtsQueue
{
    private readonly string _onnxDirectory = assetsOptions.Value.OnnxDirectory;
    private readonly bool _filterSevenTvEmotes = configuration.GetValue(
        "Tts:FilterSevenTvEmotes",
        true
    );
    private readonly ISevenTvEmoteService _sevenTvEmoteService = sevenTvEmoteService;
    private readonly ConcurrentQueue<ChatEventMessageEvent> _textQueue = new();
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
    private long _bufferBytes;

    public async Task EnqueueAsync(ChatEventMessageEvent message, CancellationToken ct = default)
    {
        if (_isStopped)
        {
            logger.LogInformation("TTS queue is muted, dropping message {MessageId}", message.Id);
            return;
        }
        if (string.IsNullOrWhiteSpace(message.Message))
        {
            logger.LogInformation("TTS queue dropping empty message {MessageId}", message.Id);
            return;
        }
        if (!await playbackAvailability.HasListenersAsync(ct))
        {
            logger.LogInformation(
                "TTS queue dropping message {MessageId}: no listeners (hub players absent, Discord relay inactive)",
                message.Id
            );
            return;
        }
        if (!string.IsNullOrEmpty(message.Id) && _dedup.ContainsKey(message.Id))
        {
            logger.LogInformation("TTS queue dropping duplicate message {MessageId}", message.Id);
            return;
        }
        _textQueue.Enqueue(message);
        if (!string.IsNullOrEmpty(message.Id))
            _dedup[message.Id] = DateTime.UtcNow;
        logger.LogInformation(
            "TTS queue enqueued message {MessageId} from {UserName}",
            message.Id,
            message.UserName
        );
    }

    public Task HandleDeletedAsync(string messageId, CancellationToken ct = default)
    {
        // remove from text queue by rebuilding (ConcurrentQueue has no Remove)
        var kept = new List<ChatEventMessageEvent>();
        while (_textQueue.TryDequeue(out var m))
        {
            if (m.Id != messageId)
                kept.Add(m);
        }
        foreach (var m in kept)
            _textQueue.Enqueue(m);
        // buffers for already-rendered deleted messages are left to TTL (finish playing)
        return Task.CompletedTask;
    }

    public Task SetMutedAsync(bool isMuted, double volume, CancellationToken ct = default)
    {
        lock (_stateLock)
        {
            _isStopped = isMuted;
            _volume = Math.Clamp(volume, 0.0, 2.0);
        }
        if (isMuted)
        {
            while (_textQueue.TryDequeue(out _)) { }
        }
        _ = broadcaster.BroadcastStateChangedAsync(isMuted, _volume, ct);
        if (isMuted)
            _ = broadcaster.BroadcastStoppedAsync(ct);
        return Task.CompletedTask;
    }

    public Task SetVolumeAsync(double volume, CancellationToken ct = default)
    {
        lock (_stateLock)
        {
            _volume = Math.Clamp(volume, 0.0, 2.0);
            _isStopped = false;
        }
        _ = broadcaster.BroadcastStateChangedAsync(false, _volume, ct);
        return Task.CompletedTask;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (_textQueue.TryDequeue(out var msg))
            {
                try
                {
                    await ProcessAsync(msg, stoppingToken);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "TTS failed for {User}", msg.UserName);
                }
            }
            else
            {
                await Task.Delay(50, stoppingToken);
            }
        }
    }

    private async Task ProcessAsync(ChatEventMessageEvent msg, CancellationToken ct)
    {
        // Проверка повторяется перед синтезом: между enqueue и обработкой плеер
        // или Discord могли отключиться, а ONNX-инференс дорогой и бессмысленный
        // без слушателей.
        if (!await playbackAvailability.HasListenersAsync(ct))
        {
            logger.LogInformation(
                "TTS skipping message {MessageId}: no listeners (hub players absent, Discord relay inactive)",
                msg.Id
            );
            return;
        }

        var userId = msg.UserId;
        var (stylePath, voiceName, isNew) = voices.Resolve(userId);
        if (isNew)
        {
            var greeting = $"Привет, {msg.DisplayName}! Для тебя был выбран голос {voiceName}";
            await RenderAndPushAsync(msg, greeting, stylePath, ct);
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
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(text))
            return;
        var hasBrowserPlayers = playbackAvailability.HasBrowserPlayers;
        if (hasBrowserPlayers && (_buffers.Count >= MaxRendered || _bufferBytes >= MaxBytes))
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

        // Буфер нужен браузерному плееру. В Discord-режиме он только занимал бы
        // память и упирался в лимит, останавливая синтез для голосового канала.
        if (hasBrowserPlayers)
        {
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
        }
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

        // Браузерный плеер остаётся основным путём; голосовой релей в Discord —
        // дополнение. Отвязанный вызов не задерживает очередь TTS и не ломает её,
        // если Discord недоступен.
        _ = RelayToDiscordAsync(wav.Wav, text, ct);
    }

    private async Task RelayToDiscordAsync(
        byte[] wav,
        string text,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await discordRelay.RelayAsync(wav, text, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ошибка отправки озвученной фразы в Discord");
        }
    }
}
