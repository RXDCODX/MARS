using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using DSharpPlus.Exceptions;
using DSharpPlus.Net.Abstractions;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Options;
using static MARS.Shared.Constants.Discord.DiscordGatewayServiceConstants;
using DiscordConfig = MARS.Discord.Application.Configuration.DiscordConfiguration;

namespace MARS.Discord.Infrastructure.Services.Gateway;

[ExcludeFromCodeCoverage]
public class DiscordGatewayService(
    IOptions<DiscordConfig> configuration,
    IBusinessActivityLogger businessActivity,
    ILogger<DiscordGatewayService> logger,
    TimeProvider? timeProvider = null
) : IDiscordGatewayService, IDiscordGatewayStatus, IHostedService
{
    private readonly DiscordConfig _configuration = configuration.Value;
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    private readonly DiscordGatewayStatusTracker _statusTracker = new(
        timeProvider ?? TimeProvider.System,
        new DiscordGatewayReliabilityOptions()
    );
    private readonly List<Func<DiscordClient, MessageCreatedEventArgs, Task>> _messageHandlers = [];
    private readonly List<
        Func<DiscordClient, VoiceStateUpdatedEventArgs, Task>
    > _voiceStateHandlers = [];
    private readonly List<
        Func<DiscordClient, InteractionCreatedEventArgs, Task>
    > _interactionHandlers = [];
    private readonly List<
        Func<DiscordClient, ComponentInteractionCreatedEventArgs, Task>
    > _componentInteractionHandlers = [];
    private static readonly TimeSpan VoiceJoinTimeout = TimeSpan.FromSeconds(20);
    private readonly Lock _handlersLock = new();
    private readonly VoiceJoinCoordinator _voiceJoinCoordinator = new();
    private readonly Lock _lifecycleLock = new();
    private readonly Lock _wakeLock = new();
    private readonly Lock _livenessLock = new();
    private readonly Lock _stateSignalLock = new();
    private readonly Lock _sampleLock = new();
    private readonly Lock _recoveryFlagsLock = new();
    private readonly DiscordGatewayRecoverySequence _recoverySequence = new(logger);
    private TaskCompletionSource _wakeSignal = NewSignal();
    private TaskCompletionSource _livenessSignal = NewSignal();
    private TaskCompletionSource _stateSignal = NewSignal();
    private volatile DiscordClient? _client;
    private CancellationTokenSource? _supervisorCancellation;
    private Task? _supervisorTask;
    private long _livenessVersion;
    private int? _sampledLatencyMs;
    private long _sampledReceivedFrames = -1;
    private DateTimeOffset? _nextTokenCheckAtUtc;
    private bool _forceRebuildOnRecovery;

    internal DiscordGatewayReliabilityOptions ReliabilityOptions => _statusTracker.Options;

    public bool IsConnected =>
        _statusTracker.IsConnected && _client is { } client && IsSessionAlive(client);

    public DiscordClient? Client => IsConnected ? _client : null;

    public DiscordGatewayStatusSnapshot GetGatewayStatus()
    {
        var snapshot = _statusTracker.Snapshot;
        var isConnected =
            snapshot.State == DiscordGatewayConnectionState.Connected
            && _client is { } client
            && IsSessionAlive(client);
        return snapshot with { IsConnected = isConnected };
    }

    public ulong? GetUserVoiceChannelId(ulong userId)
    {
        var client = Client;
        if (client is null)
        {
            return null;
        }

        foreach (var guild in client.Guilds.Values)
        {
            if (guild.VoiceStates.TryGetValue(userId, out var state))
            {
                return state.ChannelId;
            }
        }

        return null;
    }

    public ulong? GetGuildIdWithChannel(ulong channelId)
    {
        var client = Client;
        if (client is null)
        {
            return null;
        }

        foreach (var guild in client.Guilds.Values)
        {
            if (guild.Channels.ContainsKey(channelId))
            {
                return guild.Id;
            }
        }

        return null;
    }

    public async Task SendVoiceLeaveAsync(
        ulong guildId,
        CancellationToken cancellationToken = default
    )
    {
        var client = Client;
        if (client is null || guildId == 0)
        {
            return;
        }

        // SendPayloadAsync помечен как experimental, но это единственный
        // публичный путь попросить gateway выйти из голосового канала.
        try
        {
#pragma warning disable DSP0004
            await client
                .SendPayloadAsync(
                    GatewayOpCode.VoiceStateUpdate,
                    new
                    {
                        guild_id = guildId,
                        channel_id = (ulong?)null,
                        self_deaf = false,
                        self_mute = false,
                    },
                    guildId
                )
                .WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
#pragma warning restore DSP0004

            LogVoiceActivity(
                "left",
                BusinessActivityOutcome.Succeeded,
                "вышел из голосового канала",
                guildId
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogVoiceActivity(
                "leave-failed",
                BusinessActivityOutcome.Failed,
                "ошибка выхода из голосового канала",
                guildId,
                exception: exception
            );
            throw;
        }
        finally
        {
            // Кэш чистится и при ошибке отправки: если gateway не подтвердил
            // выход, сессия всё равно протухла, и следующий вход должен
            // получить свежие token и endpoint, а не отдать старые.
            _voiceJoinCoordinator.ClearSession(guildId);
        }
    }

    public async Task<DiscordVoiceSession?> JoinVoiceChannelAsync(
        ulong guildId,
        ulong channelId,
        CancellationToken cancellationToken = default
    )
    {
        DiscordVoiceSession? result = null;

        if (guildId == 0 || channelId == 0)
        {
            logger.LogWarning(
                "Вход в голосовой канал пропущен: некорректные GuildId={GuildId} или ChannelId={ChannelId}",
                guildId,
                channelId
            );
            LogVoiceActivity(
                "join-failed",
                BusinessActivityOutcome.Rejected,
                "не удалось войти в голосовой канал: некорректные параметры",
                channelId,
                guildId: guildId,
                reason: "invalid-parameters"
            );
            return result;
        }

        var client = await EnsureConnectedAsync(cancellationToken);
        if (client is null)
        {
            logger.LogWarning(
                "Вход в голосовой канал {ChannelId} гильдии {GuildId} невозможен: Discord клиент недоступен",
                channelId,
                guildId
            );
            LogVoiceActivity(
                "join-failed",
                BusinessActivityOutcome.Failed,
                "не удалось войти в голосовой канал: Discord недоступен",
                channelId,
                guildId: guildId,
                reason: "client-unavailable"
            );
            return result;
        }

        try
        {
            var join = await _voiceJoinCoordinator.JoinAsync(
                guildId,
                channelId,
                token => SendVoiceStateUpdateAsync(client, guildId, channelId, token),
                VoiceJoinTimeout,
                cancellationToken
            );

            result = join.Session;

            switch (join.Status)
            {
                case VoiceJoinCoordinator.VoiceJoinStatus.Joined:
                    LogVoiceActivity(
                        "joined",
                        BusinessActivityOutcome.Succeeded,
                        "подключился к голосовому каналу",
                        channelId,
                        guildId: guildId
                    );
                    break;

                case VoiceJoinCoordinator.VoiceJoinStatus.Rejected:
                    logger.LogWarning(
                        "Вход в канал {ChannelId} гильдии {GuildId} отклонён: уже ожидается вход в другой канал этой гильдии",
                        channelId,
                        guildId
                    );
                    LogVoiceActivity(
                        "join-failed",
                        BusinessActivityOutcome.Rejected,
                        "не удалось войти в голосовой канал: уже ожидается вход в другой канал",
                        channelId,
                        guildId: guildId,
                        reason: "join-in-progress"
                    );
                    break;

                case VoiceJoinCoordinator.VoiceJoinStatus.TimedOut:
                    logger.LogWarning(
                        "Discord не подтвердил вход бота в голосовой канал {ChannelId} гильдии {GuildId} за {TimeoutSeconds} с",
                        channelId,
                        guildId,
                        VoiceJoinTimeout.TotalSeconds
                    );
                    LogVoiceActivity(
                        "join-failed",
                        BusinessActivityOutcome.Failed,
                        "не удалось войти в голосовой канал: истекло время ожидания",
                        channelId,
                        guildId: guildId,
                        reason: "timeout"
                    );
                    break;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Ошибка входа бота в голосовой канал {ChannelId} гильдии {GuildId}",
                channelId,
                guildId
            );
            LogVoiceActivity(
                "join-failed",
                BusinessActivityOutcome.Failed,
                "ошибка входа в голосовой канал",
                channelId,
                guildId: guildId,
                reason: "exception",
                exception: ex
            );
        }

        return result;
    }

    private void LogVoiceActivity(
        string action,
        BusinessActivityOutcome outcome,
        string summary,
        ulong subjectId,
        ulong? guildId = null,
        string? reason = null,
        Exception? exception = null
    )
    {
        var activity = new BusinessActivity
        {
            Category = "discord-voice",
            Action = action,
            Outcome = outcome,
            Level =
                outcome == BusinessActivityOutcome.Failed
                    ? BusinessActivityLevel.Error
                    : BusinessActivityLevel.Information,
            ActorType = "service",
            ActorDisplayName = "MARS.Discord",
            Platform = "Discord",
            SubjectType = "voice-channel",
            SubjectId = subjectId.ToString(),
            Summary = summary,
            Metadata =
                guildId is null && reason is null
                    ? null
                    : new Dictionary<string, string?>
                    {
                        ["guildId"] = guildId?.ToString(),
                        ["reason"] = reason,
                    },
        };

        if (exception is null)
        {
            businessActivity.Log(activity);
        }
        else
        {
            businessActivity.Log(activity, exception);
        }
    }

    public void ClearVoiceSessionCache(ulong guildId) =>
        _voiceJoinCoordinator.ClearSession(guildId);

    public DiscordVoiceSession? GetCachedVoiceSession(ulong guildId) =>
        _voiceJoinCoordinator.GetLastSession(guildId);

    public void RegisterMessageCreatedHandler(
        Func<DiscordClient, MessageCreatedEventArgs, Task> handler
    )
    {
        lock (_handlersLock)
        {
            _messageHandlers.Add(handler);
        }
    }

    public void RegisterVoiceStateUpdatedHandler(
        Func<DiscordClient, VoiceStateUpdatedEventArgs, Task> handler
    )
    {
        lock (_handlersLock)
        {
            _voiceStateHandlers.Add(handler);
        }
    }

    public void RegisterInteractionCreatedHandler(
        Func<DiscordClient, InteractionCreatedEventArgs, Task> handler
    )
    {
        lock (_handlersLock)
        {
            _interactionHandlers.Add(handler);
        }
    }

    public void RegisterComponentInteractionCreatedHandler(
        Func<DiscordClient, ComponentInteractionCreatedEventArgs, Task> handler
    )
    {
        lock (_handlersLock)
        {
            _componentInteractionHandlers.Add(handler);
        }
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_configuration.Token))
        {
            logger.LogWarning("Discord token не задан, интеграция Discord отключена");
            _statusTracker.RecordTokenInvalid(
                "token-missing",
                "Токен Discord не задан в конфигурации"
            );
            LogBotActivity(
                "token-invalid",
                BusinessActivityOutcome.Failed,
                "токен Discord не задан",
                new Dictionary<string, string?> { ["reason"] = "token-missing" }
            );
            SignalStateChanged();
            return Task.CompletedTask;
        }

        StartSupervisor();
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        CancellationTokenSource? supervisorCancellation;
        Task? supervisorTask;

        lock (_lifecycleLock)
        {
            supervisorCancellation = _supervisorCancellation;
            supervisorTask = _supervisorTask;
            _supervisorCancellation = null;
            _supervisorTask = null;
        }

        if (supervisorCancellation is not null)
        {
            await supervisorCancellation.CancelAsync();
            SignalWake();
        }

        if (supervisorTask is not null)
        {
            try
            {
                await supervisorTask.WaitAsync(
                    ReliabilityOptions.ShutdownTimeout,
                    _timeProvider,
                    CancellationToken.None
                );
            }
            catch (TimeoutException)
            {
                logger.LogWarning(
                    "Супервизор Discord gateway не завершился за {Timeout}",
                    ReliabilityOptions.ShutdownTimeout
                );
            }
            catch (OperationCanceledException)
            {
                // Штатная отмена фонового цикла при остановке хоста.
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Ошибка остановки супервизора Discord gateway");
            }
        }

        supervisorCancellation?.Dispose();

        var client = _client;
        if (client is not null)
        {
            await DisposeClientAsync(client);
            ClearClientReference(client);
            _voiceJoinCoordinator.ClearAllSessions();

            LogBotActivity(
                "disconnected",
                BusinessActivityOutcome.Succeeded,
                "отключился от Discord"
            );
        }

        _statusTracker.RecordStopped();
        SignalStateChanged();
    }

    public async Task<DiscordOperationResult> SendMessageAsync(
        ulong channelId,
        string message,
        CancellationToken cancellationToken = default
    )
    {
        var result = DiscordOperationResult.Bad("Discord клиент недоступен");

        if (channelId != 0 && !string.IsNullOrWhiteSpace(message))
        {
            try
            {
                var client = await EnsureConnectedAsync(cancellationToken);
                if (client is not null)
                {
                    var channel = await client.GetChannelAsync(channelId);
                    if (channel is not null)
                    {
                        await channel.SendMessageAsync(message);
                        result = DiscordOperationResult.Ok("Сообщение отправлено в Discord");
                    }
                    else
                    {
                        result = DiscordOperationResult.Bad("Discord канал не найден");
                    }
                }
                else
                {
                    result = DiscordOperationResult.Bad(
                        "Не удалось инициализировать Discord клиент"
                    );
                }
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Ошибка отправки сообщения в Discord канал {ChannelId}",
                    channelId
                );
                result = DiscordOperationResult.Bad($"Ошибка Discord отправки: {ex.Message}");
            }
        }
        else
        {
            result = DiscordOperationResult.Bad("Неверные параметры для отправки в Discord");
        }

        return result;
    }

    public async Task<DiscordOperationResult> SendReplyAsync(
        ulong channelId,
        string message,
        ulong replyToMessageId,
        CancellationToken cancellationToken = default
    )
    {
        var result = DiscordOperationResult.Bad("Discord клиент недоступен");

        if (channelId != 0 && replyToMessageId != 0 && !string.IsNullOrWhiteSpace(message))
        {
            try
            {
                var client = await EnsureConnectedAsync(cancellationToken);
                if (client is not null)
                {
                    var channel = await client.GetChannelAsync(channelId);
                    if (channel is not null)
                    {
                        var builder = new DiscordMessageBuilder()
                            .WithContent(message)
                            .WithReply(replyToMessageId);
                        await channel.SendMessageAsync(builder);
                        result = DiscordOperationResult.Ok("Ответ отправлен в Discord");
                    }
                    else
                    {
                        result = DiscordOperationResult.Bad("Discord канал не найден");
                    }
                }
                else
                {
                    result = DiscordOperationResult.Bad(
                        "Не удалось инициализировать Discord клиент"
                    );
                }
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Ошибка отправки ответа в Discord канал {ChannelId} на сообщение {MessageId}",
                    channelId,
                    replyToMessageId
                );
                result = DiscordOperationResult.Bad($"Ошибка Discord отправки: {ex.Message}");
            }
        }
        else
        {
            result = DiscordOperationResult.Bad("Неверные параметры для отправки в Discord");
        }

        return result;
    }

    public async Task<DiscordOperationResult> DeleteMessageAsync(
        ulong channelId,
        ulong messageId,
        CancellationToken cancellationToken = default
    )
    {
        var result = DiscordOperationResult.Bad("Discord клиент недоступен");

        if (channelId != 0 && messageId != 0)
        {
            try
            {
                var client = await EnsureConnectedAsync(cancellationToken);
                if (client is not null)
                {
                    var channel = await client.GetChannelAsync(channelId);
                    if (channel is not null)
                    {
                        // В DSharpPlus v5 удаление принимает DiscordMessage, а не
                        // только id, поэтому сообщение сначала запрашивается.
                        var target = await channel.GetMessageAsync(messageId);
                        await channel.DeleteMessageAsync(target);
                        result = DiscordOperationResult.Ok("Сообщение удалено из Discord");
                    }
                    else
                    {
                        result = DiscordOperationResult.Bad("Discord канал не найден");
                    }
                }
                else
                {
                    result = DiscordOperationResult.Bad(
                        "Не удалось инициализировать Discord клиент"
                    );
                }
            }
            catch (DSharpPlus.Exceptions.UnauthorizedException ex)
            {
                logger.LogWarning(
                    ex,
                    "Нет прав на удаление сообщения {MessageId} в Discord канале {ChannelId}",
                    messageId,
                    channelId
                );
                result = DiscordOperationResult.Bad("Нет прав на удаление сообщения в Discord");
            }
            catch (DSharpPlus.Exceptions.NotFoundException ex)
            {
                logger.LogWarning(
                    ex,
                    "Сообщение {MessageId} в Discord канале {ChannelId} уже отсутствует",
                    messageId,
                    channelId
                );
                result = DiscordOperationResult.Bad("Сообщение уже удалено");
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Ошибка удаления сообщения {MessageId} в Discord канале {ChannelId}",
                    messageId,
                    channelId
                );
                result = DiscordOperationResult.Bad($"Ошибка Discord удаления: {ex.Message}");
            }
        }
        else
        {
            result = DiscordOperationResult.Bad("Неверные параметры для удаления в Discord");
        }

        return result;
    }

    public async Task<IReadOnlyList<DiscordHistoryMessage>> GetChannelMessagesAsync(
        ulong channelId,
        ulong afterMessageId,
        int limit,
        CancellationToken cancellationToken = default
    )
    {
        var result = new List<DiscordHistoryMessage>();

        if (channelId == 0 || limit <= 0)
        {
            return result;
        }

        try
        {
            var client = await EnsureConnectedAsync(cancellationToken);
            if (client is null)
            {
                return result;
            }

            var channel = await client.GetChannelAsync(channelId);
            if (channel is null)
            {
                return result;
            }

            var selfId = client.CurrentUser?.Id;

            // GetMessagesAfterAsync этой версии DSharpPlus падает с NRE, поэтому
            // «после» отбирается из последних сообщений канала.
            await foreach (var message in channel.GetMessagesAsync(limit, cancellationToken))
            {
                if (message.Author is not { } author)
                {
                    continue;
                }

                if (afterMessageId != 0 && message.Id <= afterMessageId)
                {
                    continue;
                }

                string? displayName = null;
                if (
                    channel.Guild is { } guild
                    && guild.Members is { } members
                    && members.TryGetValue(author.Id, out var member)
                )
                {
                    displayName = member.DisplayName;
                }

                result.Add(
                    new DiscordHistoryMessage(
                        message.Id,
                        channel.GuildId ?? 0,
                        channelId,
                        channel.Name,
                        author.Id,
                        author.Username,
                        displayName ?? author.GlobalName ?? author.Username,
                        author.IsBot,
                        message.Reference?.Message?.Id,
                        message.Content ?? string.Empty,
                        message.Timestamp,
                        message.Attachments is { Count: > 0 },
                        selfId is { } id && author.Id == id
                    )
                );
            }
        }
        catch (Exception ex)
        {
            // Не глотаем: догон не должен отвечать вслепую, если историю прочитать нельзя.
            logger.LogWarning(
                ex,
                "Не удалось прочитать историю Discord канала {ChannelId}",
                channelId
            );
            throw;
        }

        return result;
    }

    public async Task<bool> HasOwnReplyAsync(
        ulong channelId,
        ulong messageId,
        CancellationToken cancellationToken = default
    )
    {
        if (channelId == 0 || messageId == 0)
        {
            return false;
        }

        // GetMessagesAfterAsync в DSharpPlus 5.0.0-nightly падает с NRE, поэтому
        // читаем последние сообщения: ответ новее исходного и попадает в ту же
        // выборку, а признак ответа — Reference, а не текст (ссылка может повториться).
        var messages = await GetChannelMessagesAsync(
            channelId,
            0,
            OwnReplyLookupLimit,
            cancellationToken
        );

        return IsOwnReply(messages, messageId);
    }

    /// <summary>
    /// Есть ли среди сообщений ответ бота на <paramref name="messageId"/>.
    /// Совпадение только по <c>Reference</c>: одинаковый текст бывает у разных сообщений.
    /// </summary>
    internal static bool IsOwnReply(
        IReadOnlyList<DiscordHistoryMessage> messages,
        ulong messageId
    ) => messages.Any(message => message.IsOwnMessage && message.ReferenceMessageId == messageId);

    public async Task<IReadOnlyList<DiscordChannelOption>> ListGuildTextChannelsAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = new List<DiscordChannelOption>();
        var client = Client;

        if (client is null)
        {
            return result;
        }

        foreach (
            var guild in client.Guilds.Values.OrderBy(guild => guild.Name, StringComparer.Ordinal)
        )
        {
            IReadOnlyList<DiscordChannel> channels;
            try
            {
                // Кэш guild.Channels в v5 при подключении не заполняется, поэтому
                // список запрашивается у Discord явно.
                channels = await guild.GetChannelsAsync();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Не удалось получить каналы гильдии {GuildId}", guild.Id);
                continue;
            }

            foreach (
                var channel in channels
                    .Where(channel => channel.Type == DiscordChannelType.Text)
                    .OrderBy(channel => channel.Position)
                    .ThenBy(channel => channel.Name, StringComparer.Ordinal)
            )
            {
                result.Add(
                    new DiscordChannelOption(
                        channel.Id.ToString(),
                        $"{guild.Name} / #{channel.Name}"
                    )
                );
            }
        }

        return result;
    }

    public async Task<DiscordOperationResult> SendFileAsync(
        ulong channelId,
        Stream stream,
        string fileName,
        string? caption,
        ulong replyToMessageId,
        int kind,
        CancellationToken cancellationToken = default
    )
    {
        var result = DiscordOperationResult.Bad("Discord клиент недоступен");

        if (channelId != 0 && stream is not null && !string.IsNullOrWhiteSpace(fileName))
        {
            try
            {
                var client = await EnsureConnectedAsync(cancellationToken);
                if (client is not null)
                {
                    var channel = await client.GetChannelAsync(channelId);
                    if (channel is not null)
                    {
                        var builder = new DiscordMessageBuilder();
                        if (!string.IsNullOrWhiteSpace(caption))
                        {
                            builder.WithContent(caption);
                        }
                        if (replyToMessageId != 0)
                        {
                            builder.WithReply(replyToMessageId, false, false);
                        }
                        builder.AddFile(fileName, stream, true);

                        await client.SendMessageAsync(channel, builder);
                        result = DiscordOperationResult.Ok("Файл отправлен в Discord");
                    }
                    else
                    {
                        result = DiscordOperationResult.Bad("Discord канал не найден");
                    }
                }
                else
                {
                    result = DiscordOperationResult.Bad(
                        "Не удалось инициализировать Discord клиент"
                    );
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка отправки файла в Discord канал {ChannelId}", channelId);
                result = DiscordOperationResult.Bad($"Ошибка Discord отправки: {ex.Message}");
            }
        }
        else
        {
            result = DiscordOperationResult.Bad("Неверные параметры для отправки в Discord");
        }

        return result;
    }

    public async Task<DiscordClient?> EnsureConnectedAsync(
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(_configuration.Token))
        {
            return null;
        }

        if (IsConnected && _client is { } connected)
        {
            return connected;
        }

        // Невалидный/отсутствующий токен — не ждём таймаута: восстановление
        // продолжается в фоне, а вызывающий получает null и не висит.
        if (_statusTracker.Snapshot.State == DiscordGatewayConnectionState.Faulted)
        {
            return null;
        }

        StartSupervisor();

        var deadline = _timeProvider.GetUtcNow() + ReliabilityOptions.EnsureConnectedTimeout;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (IsConnected && _client is { } client)
            {
                return client;
            }

            var snapshot = _statusTracker.Snapshot;
            if (snapshot.State == DiscordGatewayConnectionState.Faulted)
            {
                return null;
            }

            var remaining = deadline - _timeProvider.GetUtcNow();
            if (remaining <= TimeSpan.Zero)
            {
                logger.LogWarning(
                    "Discord клиент не подключился за {Timeout}: состояние {State}",
                    ReliabilityOptions.EnsureConnectedTimeout,
                    snapshot.State
                );
                return null;
            }

            await WaitForStateChangeAsync(remaining, cancellationToken);
        }
    }

    private void StartSupervisor()
    {
        lock (_lifecycleLock)
        {
            if (_supervisorTask is not null)
            {
                return;
            }

            _supervisorCancellation = new CancellationTokenSource();
            _supervisorTask = Task.Run(() => RunSupervisorAsync(_supervisorCancellation.Token));
        }
    }

    private async Task RunSupervisorAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var snapshot = _statusTracker.Snapshot;

                if (snapshot.State == DiscordGatewayConnectionState.Connected)
                {
                    if (_client is { } client && IsSessionAlive(client))
                    {
                        SampleClientLiveness(client);

                        if (_statusTracker.IsHeartbeatTimedOut())
                        {
                            MarkConnectionLost(
                                client,
                                "heartbeat-timeout",
                                "heartbeat не приходил дольше допустимого интервала",
                                tokenInvalid: false,
                                forceRebuild: false
                            );
                            continue;
                        }

                        await CheckTokenIfDueAsync(client, cancellationToken);
                        if (
                            _statusTracker.Snapshot.State == DiscordGatewayConnectionState.Connected
                        )
                        {
                            await WaitForWakeOrDelayAsync(
                                ReliabilityOptions.WatchdogPollInterval,
                                cancellationToken
                            );
                        }

                        continue;
                    }

                    if (_client is { } lostClient)
                    {
                        MarkConnectionLost(
                            lostClient,
                            "session-not-connected",
                            "соединение gateway не активно",
                            tokenInvalid: false,
                            forceRebuild: false
                        );
                    }
                    else if (
                        _statusTracker.RecordConnectionLost(
                            "session-not-connected",
                            "клиент отсутствует",
                            tokenInvalid: false
                        )
                    )
                    {
                        SignalStateChanged();
                    }

                    continue;
                }

                var nextAttempt = _statusTracker.Snapshot.NextReconnectAtUtc;
                if (nextAttempt is { } next)
                {
                    var delay = next - _timeProvider.GetUtcNow();
                    if (delay > TimeSpan.Zero)
                    {
                        await WaitForWakeOrDelayAsync(delay, cancellationToken);
                        continue;
                    }
                }

                await AttemptConnectionAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                var error = DescribeException(exception);
                logger.LogError(exception, "Ошибка супервизора Discord gateway: {Error}", error);
                _statusTracker.RecordAttemptFailed(error, tokenInvalid: false);
                SignalStateChanged();

                try
                {
                    await WaitForWakeOrDelayAsync(
                        ReliabilityOptions.InitialReconnectDelay,
                        cancellationToken
                    );
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }

    private async Task AttemptConnectionAsync(CancellationToken cancellationToken)
    {
        var snapshot = _statusTracker.Snapshot;
        var existing = _client;
        var initialAttempt =
            existing is null && snapshot.State == DiscordGatewayConnectionState.Disconnected;
        var hadConnectedBefore = snapshot.LastConnectedAtUtc is not null;

        bool forceRebuild;
        lock (_recoveryFlagsLock)
        {
            forceRebuild = _forceRebuildOnRecovery;
            _forceRebuildOnRecovery = false;
        }

        if (initialAttempt)
        {
            _statusTracker.BeginInitialConnect();
            SignalStateChanged();
            logger.LogInformation("Discord gateway: подключаюсь");
            LogBotActivity(
                "connect-attempt",
                BusinessActivityOutcome.Accepted,
                "подключаюсь к Discord"
            );
        }
        else
        {
            _statusTracker.BeginReconnectAttempt();
            SignalStateChanged();
            var attempt = _statusTracker.Snapshot.ReconnectAttempts;
            logger.LogWarning("Discord gateway: попытка переподключения #{Attempt}", attempt);
            LogBotActivity(
                "reconnect-attempt",
                BusinessActivityOutcome.Accepted,
                "попытка переподключения к Discord",
                new Dictionary<string, string?>
                {
                    ["attempt"] = attempt.ToString(CultureInfo.InvariantCulture),
                }
            );
        }

        var recovered = await _recoverySequence.RecoverAsync(
            hasExistingClient: existing is not null,
            forceRebuild,
            trySoftReconnect: _ => TrySoftReconnectAsync(existing!, cancellationToken),
            disposeExisting: () => CleanupFailedClientAsync(existing!),
            rebuildAndConnect: async token =>
            {
                var client = BuildClient();
                SetClientForConnect(client);
                return await TryConnectNewClientAsync(client, token);
            },
            cancellationToken
        );

        if (recovered && _client is { } establishedClient)
        {
            OnConnectionEstablished(establishedClient, hadConnectedBefore);
        }
    }

    private DiscordClient BuildClient()
    {
        var intents =
            DiscordIntents.Guilds
            | DiscordIntents.GuildMessages
            | DiscordIntents.MessageContents
            | DiscordIntents.GuildVoiceStates;

        var builder = DiscordClientBuilder
            .CreateDefault(_configuration.Token, intents)
            .ConfigureEventHandlers(events =>
            {
                events.HandleMessageCreated(HandleMessageCreatedAsync);
                events.HandleVoiceStateUpdated(HandleVoiceStateUpdatedAsync);
                events.HandleVoiceServerUpdated(HandleVoiceServerUpdatedAsync);
                events.HandleInteractionCreated(HandleInteractionCreatedAsync);
                events.HandleComponentInteractionCreated(HandleComponentInteractionCreatedAsync);

                // В DSharpPlus 5.0.0-nightly-02624 HeartbeatedEventArgs помечен
                // Obsolete и не вызывается; жизнь сессии подтверждают эти события
                // и опрос GetConnectionLatency/GetGatewayMetrics в watchdog.
                events.HandleSocketOpened(HandleSocketOpenedAsync);
                events.HandleSocketClosed(HandleSocketClosedAsync);
                events.HandleZombied(HandleZombiedAsync);
                events.HandleSessionCreated(HandleSessionCreatedAsync);
                events.HandleSessionResumed(HandleSessionResumedAsync);
            })
            .SetLogLevel(LogLevel.Information);

        return builder.Build();
    }

    private void SetClientForConnect(DiscordClient client)
    {
        _client = client;
        _nextTokenCheckAtUtc = null;
        ResetSamplingBaseline(client);
    }

    private async Task<bool> TrySoftReconnectAsync(
        DiscordClient client,
        CancellationToken cancellationToken
    )
    {
        var sinceVersion = CurrentLivenessVersion();

        try
        {
            var reconnectTask = client.ReconnectAsync();
            _ = ObserveBackgroundTaskAsync(reconnectTask, "ReconnectAsync");
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Discord gateway: ReconnectAsync не запустился");
            return false;
        }

        return await WaitForLivenessAsync(
            client,
            sinceVersion,
            ReliabilityOptions.ReconnectTimeout,
            cancellationToken,
            acceptCurrentSessionAlive: false
        );
    }

    private async Task<bool> TryConnectNewClientAsync(
        DiscordClient client,
        CancellationToken cancellationToken
    )
    {
        var sinceVersion = CurrentLivenessVersion();

        try
        {
            await WaitWithTimeoutAsync(
                client.ConnectAsync(),
                ReliabilityOptions.ConnectTimeout,
                "ConnectAsync",
                cancellationToken
            );

            if (
                !await WaitForLivenessAsync(
                    client,
                    sinceVersion,
                    ReliabilityOptions.ConnectConfirmationTimeout,
                    cancellationToken,
                    acceptCurrentSessionAlive: true
                )
            )
            {
                throw new TimeoutException(
                    $"Discord не подтвердил готовность gateway за {ReliabilityOptions.ConnectConfirmationTimeout.TotalSeconds:0.#} с"
                );
            }

            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await CleanupFailedClientAsync(client);
            throw;
        }
        catch (Exception exception)
        {
            var tokenInvalid = IsUnauthorized(exception);
            var error = DescribeException(exception);
            await CleanupFailedClientAsync(client);

            logger.LogError(exception, "Не удалось подключиться к Discord gateway: {Error}", error);
            _statusTracker.RecordAttemptFailed(error, tokenInvalid);
            LogBotActivity(
                tokenInvalid ? "token-invalid" : "connect-failed",
                BusinessActivityOutcome.Failed,
                tokenInvalid ? "Discord отклонил токен бота" : "не удалось подключиться к Discord",
                new Dictionary<string, string?> { ["error"] = error },
                exception
            );
            SignalStateChanged();
            return false;
        }
    }

    private async Task CleanupFailedClientAsync(DiscordClient client)
    {
        await DisposeClientAsync(client);
        ClearClientReference(client);
        _voiceJoinCoordinator.ClearAllSessions();
    }

    private void OnConnectionEstablished(DiscordClient client, bool hadConnectedBefore)
    {
        if (!ReferenceEquals(client, _client))
        {
            return;
        }

        var latency = ReadLatencyMs(client);
        ResetSamplingBaseline(client);
        _voiceJoinCoordinator.ClearAllSessions();
        _statusTracker.MarkConnected(latency);
        _nextTokenCheckAtUtc = _timeProvider.GetUtcNow() + ReliabilityOptions.TokenCheckInterval;

        logger.LogInformation(
            "Discord клиент {Action}",
            hadConnectedBefore ? "переподключён" : "подключён"
        );
        LogBotActivity(
            hadConnectedBefore ? "reconnected" : "connected",
            BusinessActivityOutcome.Succeeded,
            hadConnectedBefore ? "восстановил подключение к Discord" : "подключился к Discord",
            new Dictionary<string, string?>
            {
                ["latencyMs"] = latency?.ToString(CultureInfo.InvariantCulture),
            }
        );
        SignalStateChanged();
    }

    private async Task<bool> WaitForLivenessAsync(
        DiscordClient client,
        long sinceVersion,
        TimeSpan timeout,
        CancellationToken cancellationToken,
        bool acceptCurrentSessionAlive
    )
    {
        var deadline = _timeProvider.GetUtcNow() + timeout;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (CurrentLivenessVersion() > sinceVersion)
            {
                return true;
            }

            if (acceptCurrentSessionAlive && IsSessionAlive(client))
            {
                SampleClientLiveness(client);
                return true;
            }

            var remaining = deadline - _timeProvider.GetUtcNow();
            if (remaining <= TimeSpan.Zero)
            {
                return false;
            }

            var wait =
                remaining < ReliabilityOptions.WatchdogPollInterval
                    ? remaining
                    : ReliabilityOptions.WatchdogPollInterval;

            using var waitCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var pulseTask = WaitForLivenessPulseAsync(waitCts.Token);
            var delayTask = Task.Delay(wait, _timeProvider, waitCts.Token);
            await Task.WhenAny(pulseTask, delayTask);
            await waitCts.CancelAsync();
            cancellationToken.ThrowIfCancellationRequested();
            SampleClientLiveness(client);
        }
    }

    private async Task WaitForLivenessPulseAsync(CancellationToken cancellationToken)
    {
        Task signal;
        lock (_livenessLock)
        {
            signal = _livenessSignal.Task;
        }

        await signal.WaitAsync(cancellationToken);
    }

    private async Task CheckTokenIfDueAsync(
        DiscordClient client,
        CancellationToken cancellationToken
    )
    {
        var now = _timeProvider.GetUtcNow();
        if (_nextTokenCheckAtUtc is { } next && now < next)
        {
            return;
        }

        _nextTokenCheckAtUtc = now + ReliabilityOptions.TokenCheckInterval;

        try
        {
            // Публичная REST-проверка DSharpPlus с bot-токеном: при невалидном
            // токене возвращает 401/UnauthorizedException, как /users/@me.
            await WaitWithTimeoutAsync(
                client.GetCurrentApplicationAsync(),
                ReliabilityOptions.TokenCheckTimeout,
                "REST-проверка токена",
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (IsUnauthorized(exception))
        {
            logger.LogWarning(exception, "Discord отклонил токен при REST-проверке (401)");
            if (ReferenceEquals(client, _client))
            {
                MarkConnectionLost(
                    client,
                    "token-unauthorized",
                    "Discord отклонил токен бота при REST-проверке (401 Unauthorized)",
                    tokenInvalid: true,
                    forceRebuild: true
                );
            }
        }
        catch (TimeoutException exception)
        {
            logger.LogWarning(
                exception,
                "REST-проверка токена Discord не завершилась за {Timeout}",
                ReliabilityOptions.TokenCheckTimeout
            );
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "REST-проверка токена Discord не удалась; gateway не пересоздаётся"
            );
        }
    }

    private void MarkConnectionLost(
        DiscordClient client,
        string reason,
        string? error,
        bool tokenInvalid,
        bool forceRebuild
    )
    {
        if (!ReferenceEquals(client, _client))
        {
            return;
        }

        var detail = SanitizeDetail(error);
        if (!_statusTracker.RecordConnectionLost(reason, detail, tokenInvalid))
        {
            return;
        }

        if (forceRebuild)
        {
            lock (_recoveryFlagsLock)
            {
                _forceRebuildOnRecovery = true;
            }
        }

        _voiceJoinCoordinator.ClearAllSessions();
        logger.LogWarning(
            "Discord gateway: соединение потеряно ({Reason}): {Error}",
            reason,
            detail
        );
        LogBotActivity(
            tokenInvalid ? "token-invalid" : "connection-lost",
            BusinessActivityOutcome.Failed,
            tokenInvalid ? "Discord отклонил токен бота" : "соединение с Discord потеряно",
            new Dictionary<string, string?> { ["reason"] = reason, ["error"] = detail }
        );
        SignalWake();
        SignalStateChanged();
    }

    private void RecordClientAlive(DiscordClient client, string source)
    {
        if (!ReferenceEquals(client, _client))
        {
            return;
        }

        var latency = ReadLatencyMs(client);
        _statusTracker.RecordHeartbeat(latency);
        SignalLiveness();
        logger.LogDebug(
            "Discord gateway: подтверждение жизни ({Source}), ping={LatencyMs} мс",
            source,
            latency
        );
    }

    private Task HandleSocketOpenedAsync(DiscordClient client, SocketOpenedEventArgs args)
    {
        RecordClientAlive(client, "socket-opened");
        return Task.CompletedTask;
    }

    private Task HandleSocketClosedAsync(DiscordClient client, SocketClosedEventArgs args)
    {
        var detail = string.IsNullOrWhiteSpace(args.CloseMessage)
            ? $"код {args.CloseCode}"
            : $"код {args.CloseCode}: {args.CloseMessage}";
        MarkConnectionLost(
            client,
            "socket-closed",
            $"gateway закрыт ({detail})",
            tokenInvalid: false,
            forceRebuild: false
        );
        return Task.CompletedTask;
    }

    private Task HandleZombiedAsync(DiscordClient client, ZombiedEventArgs args)
    {
        MarkConnectionLost(
            client,
            "zombied",
            $"DSharpPlus счёл соединение zombied после {args.Failures} неудачных heartbeat",
            tokenInvalid: false,
            forceRebuild: false
        );
        return Task.CompletedTask;
    }

    private Task HandleSessionCreatedAsync(DiscordClient client, SessionCreatedEventArgs args)
    {
        RecordClientAlive(client, "session-created");
        return Task.CompletedTask;
    }

    private Task HandleSessionResumedAsync(DiscordClient client, SessionResumedEventArgs args)
    {
        RecordClientAlive(client, "session-resumed");
        return Task.CompletedTask;
    }

    private bool SampleClientLiveness(DiscordClient client)
    {
        var latency = ReadLatencyMs(client);
        var received = ReadReceivedFrames(client);
        bool changed;

        lock (_sampleLock)
        {
            changed = latency != _sampledLatencyMs || received != _sampledReceivedFrames;
            if (!changed)
            {
                return false;
            }

            _sampledLatencyMs = latency;
            _sampledReceivedFrames = received;
        }

        _statusTracker.RecordHeartbeat(latency);
        SignalLiveness();
        return true;
    }

    private void ResetSamplingBaseline(DiscordClient client)
    {
        lock (_sampleLock)
        {
            _sampledLatencyMs = ReadLatencyMs(client);
            _sampledReceivedFrames = ReadReceivedFrames(client);
        }
    }

    private void SignalWake()
    {
        TaskCompletionSource signal;
        lock (_wakeLock)
        {
            signal = _wakeSignal;
            _wakeSignal = NewSignal();
        }

        signal.TrySetResult();
    }

    private void SignalStateChanged()
    {
        TaskCompletionSource signal;
        lock (_stateSignalLock)
        {
            signal = _stateSignal;
            _stateSignal = NewSignal();
        }

        signal.TrySetResult();
    }

    private void SignalLiveness()
    {
        TaskCompletionSource signal;
        lock (_livenessLock)
        {
            _livenessVersion++;
            signal = _livenessSignal;
            _livenessSignal = NewSignal();
        }

        signal.TrySetResult();
    }

    private long CurrentLivenessVersion()
    {
        lock (_livenessLock)
        {
            return _livenessVersion;
        }
    }

    private async Task WaitForStateChangeAsync(
        TimeSpan timeout,
        CancellationToken cancellationToken
    )
    {
        Task signal;
        lock (_stateSignalLock)
        {
            signal = _stateSignal.Task;
        }

        using var waitCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var delayTask = Task.Delay(timeout, _timeProvider, waitCts.Token);
        await Task.WhenAny(signal, delayTask);
        await waitCts.CancelAsync();
        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task WaitForWakeOrDelayAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        if (delay <= TimeSpan.Zero)
        {
            return;
        }

        Task wake;
        lock (_wakeLock)
        {
            wake = _wakeSignal.Task;
        }

        using var waitCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var delayTask = Task.Delay(delay, _timeProvider, waitCts.Token);
        await Task.WhenAny(wake, delayTask);
        await waitCts.CancelAsync();
        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task WaitWithTimeoutAsync(
        Task task,
        TimeSpan timeout,
        string operation,
        CancellationToken cancellationToken
    )
    {
        using var waitCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var delayTask = Task.Delay(timeout, _timeProvider, waitCts.Token);
        var completed = await Task.WhenAny(task, delayTask);
        if (completed == delayTask)
        {
            _ = ObserveBackgroundTaskAsync(task, operation);
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException(
                $"Операция Discord {operation} не завершилась за {timeout.TotalSeconds:0.#} с"
            );
        }

        await waitCts.CancelAsync();
        await task;
    }

    private async Task DisposeClientAsync(DiscordClient client)
    {
        try
        {
            await client.DisconnectAsync().WaitAsync(ReliabilityOptions.ShutdownTimeout);
        }
        catch (TimeoutException)
        {
            logger.LogWarning(
                "Отключение Discord клиента не завершилось за {Timeout}",
                ReliabilityOptions.ShutdownTimeout
            );
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Ошибка отключения Discord клиента");
        }

        try
        {
            await Task.Run(client.Dispose).WaitAsync(ReliabilityOptions.ShutdownTimeout);
        }
        catch (TimeoutException)
        {
            logger.LogWarning(
                "Освобождение Discord клиента не завершилось за {Timeout}",
                ReliabilityOptions.ShutdownTimeout
            );
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Ошибка освобождения Discord клиента");
        }
    }

    private void ClearClientReference(DiscordClient client)
    {
        if (!ReferenceEquals(_client, client))
        {
            return;
        }

        _client = null;
        lock (_sampleLock)
        {
            _sampledLatencyMs = null;
            _sampledReceivedFrames = -1;
        }
    }

    private async Task ObserveBackgroundTaskAsync(Task task, string operation)
    {
        try
        {
            await task;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Фоновая операция Discord {Operation} завершилась ошибкой",
                operation
            );
        }
    }

    private static TaskCompletionSource NewSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static bool IsSessionAlive(DiscordClient client)
    {
        try
        {
            return client.AllShardsConnected;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static int? ReadLatencyMs(DiscordClient client)
    {
        try
        {
            var latency = client.GetConnectionLatency(0);
            return latency > TimeSpan.Zero ? (int)Math.Round(latency.TotalMilliseconds) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static long ReadReceivedFrames(DiscordClient client)
    {
        try
        {
            return (long)client.GetGatewayMetrics().EventsReceived;
        }
        catch (Exception)
        {
            return -1;
        }
    }

    private static bool IsUnauthorized(Exception exception) =>
        exception is UnauthorizedException
        || exception.InnerException is UnauthorizedException
        || exception is HttpRequestException { StatusCode: System.Net.HttpStatusCode.Unauthorized };

    private string DescribeException(Exception exception)
    {
        var message = string.IsNullOrWhiteSpace(exception.Message)
            ? exception.GetType().Name
            : $"{exception.GetType().Name}: {exception.Message}";
        return SanitizeDetail(message) ?? exception.GetType().Name;
    }

    private string? SanitizeDetail(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = value.Trim();
        if (!string.IsNullOrWhiteSpace(_configuration.Token))
        {
            text = text.Replace(_configuration.Token, "***", StringComparison.Ordinal);
        }

        return text.Length <= 300 ? text : text[..300];
    }

    private void LogBotActivity(
        string action,
        BusinessActivityOutcome outcome,
        string summary,
        IReadOnlyDictionary<string, string?>? metadata = null,
        Exception? exception = null
    )
    {
        var activity = new BusinessActivity
        {
            Category = "discord-bot",
            Action = action,
            Outcome = outcome,
            Level =
                outcome == BusinessActivityOutcome.Failed
                    ? BusinessActivityLevel.Error
                    : BusinessActivityLevel.Information,
            ActorType = "service",
            ActorDisplayName = "MARS.Discord",
            Platform = "Discord",
            SubjectType = "discord-bot",
            Summary = summary,
            Metadata = metadata,
        };

        if (exception is null)
        {
            businessActivity.Log(activity);
        }
        else
        {
            businessActivity.Log(activity, exception);
        }
    }

    private async Task HandleMessageCreatedAsync(DiscordClient client, MessageCreatedEventArgs args)
    {
        List<Func<DiscordClient, MessageCreatedEventArgs, Task>> handlersCopy;

        lock (_handlersLock)
        {
            handlersCopy = [.. _messageHandlers];
        }

        foreach (var handler in handlersCopy)
        {
            try
            {
                await handler(client, args);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка обработки MessageCreated обработчиком");
            }
        }
    }

    private async Task HandleVoiceStateUpdatedAsync(
        DiscordClient client,
        VoiceStateUpdatedEventArgs args
    )
    {
        TryCompleteVoiceJoinFromVoiceState(client, args);

        List<Func<DiscordClient, VoiceStateUpdatedEventArgs, Task>> handlersCopy;

        lock (_handlersLock)
        {
            handlersCopy = [.. _voiceStateHandlers];
        }

        foreach (var handler in handlersCopy)
        {
            try
            {
                await handler(client, args);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка обработки VoiceStateUpdated обработчиком");
            }
        }
    }

    private Task HandleVoiceServerUpdatedAsync(
        DiscordClient client,
        VoiceServerUpdatedEventArgs args
    )
    {
        TryCompleteVoiceJoinFromVoiceServer(args);

        return Task.CompletedTask;
    }

    private async Task HandleInteractionCreatedAsync(
        DiscordClient client,
        InteractionCreatedEventArgs args
    )
    {
        List<Func<DiscordClient, InteractionCreatedEventArgs, Task>> handlersCopy;

        lock (_handlersLock)
        {
            handlersCopy = [.. _interactionHandlers];
        }

        foreach (var handler in handlersCopy)
        {
            try
            {
                await handler(client, args);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка обработки InteractionCreated обработчиком");
            }
        }
    }

    private async Task HandleComponentInteractionCreatedAsync(
        DiscordClient client,
        ComponentInteractionCreatedEventArgs args
    )
    {
        List<Func<DiscordClient, ComponentInteractionCreatedEventArgs, Task>> handlersCopy;

        lock (_handlersLock)
        {
            handlersCopy = [.. _componentInteractionHandlers];
        }

        foreach (var handler in handlersCopy)
        {
            try
            {
                await handler(client, args);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка обработки ComponentInteractionCreated обработчиком");
            }
        }
    }

    private static async Task SendVoiceStateUpdateAsync(
        DiscordClient client,
        ulong guildId,
        ulong channelId,
        CancellationToken cancellationToken
    )
    {
        // SendPayloadAsync помечен как experimental, но это единственный публичный
        // путь отправить op 4 вручную, не создавая voice-сессию DSharpPlus.
#pragma warning disable DSP0004
        await client
            .SendPayloadAsync(
                GatewayOpCode.VoiceStateUpdate,
                new
                {
                    guild_id = guildId,
                    channel_id = channelId,
                    self_deaf = false,
                    self_mute = false,
                },
                guildId
            )
            .WaitAsync(cancellationToken);
#pragma warning restore DSP0004
    }

    private void TryCompleteVoiceJoinFromVoiceState(
        DiscordClient client,
        VoiceStateUpdatedEventArgs args
    )
    {
        if (client is null || args is null)
        {
            return;
        }

        var botUserId = client.CurrentUser?.Id;
        if (botUserId is null || args.GuildId is not { } guild || args.UserId != botUserId.Value)
        {
            return;
        }

        _voiceJoinCoordinator.ObserveVoiceState(guild, args.ChannelId, args.SessionId);
    }

    private void TryCompleteVoiceJoinFromVoiceServer(VoiceServerUpdatedEventArgs args)
    {
        if (args is null)
        {
            return;
        }

        var guildId = args.Guild?.Id ?? 0;
        if (guildId == 0)
        {
            return;
        }

        _voiceJoinCoordinator.ObserveVoiceServer(guildId, args.Endpoint, args.VoiceToken);
    }
}
