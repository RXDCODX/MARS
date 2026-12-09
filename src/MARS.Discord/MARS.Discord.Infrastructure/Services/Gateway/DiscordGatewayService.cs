using System.Diagnostics.CodeAnalysis;
using System.IO;
using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using DSharpPlus.Net.Abstractions;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using Microsoft.Extensions.Options;
using DiscordConfig = MARS.Discord.Application.Configuration.DiscordConfiguration;

namespace MARS.Discord.Infrastructure.Services.Gateway;

[ExcludeFromCodeCoverage]
public class DiscordGatewayService(
    IOptions<DiscordConfig> configuration,
    ILogger<DiscordGatewayService> logger
) : IDiscordGatewayService, IDiscordGatewayStatus, IHostedService
{
    private readonly DiscordConfig _configuration = configuration.Value;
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
    private static readonly TimeSpan VoiceSessionCacheLifetime = TimeSpan.FromSeconds(30);
    private readonly Lock _handlersLock = new();
    private readonly Lock _voiceJoinLock = new();
    private readonly SemaphoreSlim _connectLock = new(1, 1);
    private readonly Dictionary<ulong, VoiceJoinWaiter> _voiceJoinWaiters = [];
    private readonly Dictionary<ulong, CachedVoiceSession> _voiceSessionCache = [];

    public bool IsConnected { get; private set; }
    public DiscordClient? Client { get; private set; }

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

        // Сессия больше не действительна: следующий вход должен получить свежие
        // token и endpoint, а не отдать кэш.
        ClearCachedVoiceSession(guildId);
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
            return result;
        }

        result = GetCachedVoiceSession(guildId, channelId);
        if (result is not null)
        {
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
            return result;
        }

        var waiter = RegisterVoiceJoinWaiter(guildId, channelId);

        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken
            );
            timeoutCts.CancelAfter(VoiceJoinTimeout);

            await SendVoiceStateUpdateAsync(client, guildId, channelId, timeoutCts.Token);

            result = await waiter.Completion.Task.WaitAsync(timeoutCts.Token);
            if (result is not null)
            {
                StoreVoiceSession(result);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning(
                "Discord не подтвердил вход бота в голосовой канал {ChannelId} гильдии {GuildId} за {TimeoutSeconds} с",
                channelId,
                guildId,
                VoiceJoinTimeout.TotalSeconds
            );
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Ошибка входа бота в голосовой канал {ChannelId} гильдии {GuildId}",
                channelId,
                guildId
            );
        }
        finally
        {
            UnregisterVoiceJoinWaiter(guildId, waiter);
        }

        return result;
    }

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

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_configuration.Token))
        {
            logger.LogWarning("Discord token не задан, интеграция Discord отключена");
        }
        else
        {
            await EnsureConnectedAsync(cancellationToken);
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (Client is not null)
        {
            try
            {
                await Client.DisconnectAsync();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Ошибка при отключении Discord клиента");
            }
            finally
            {
                IsConnected = false;
                Client = null;
                ClearAllCachedVoiceSessions();
            }
        }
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
        DiscordClient? result = Client;

        if (result is null)
        {
            await _connectLock.WaitAsync(cancellationToken);
            try
            {
                result = Client;
                if (result is null)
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
                            events.HandleComponentInteractionCreated(
                                HandleComponentInteractionCreatedAsync
                            );
                        })
                        .SetLogLevel(LogLevel.Information);

                    result = builder.Build();
                    await result.ConnectAsync();

                    Client = result;
                    IsConnected = true;

                    logger.LogInformation("Discord клиент подключен");
                }
            }
            catch
            {
                // ignore
            }
            finally
            {
                _connectLock.Release();
            }
        }

        return result;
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

    private DiscordVoiceSession? GetCachedVoiceSession(ulong guildId, ulong channelId)
    {
        lock (_voiceJoinLock)
        {
            if (!_voiceSessionCache.TryGetValue(guildId, out var cached))
            {
                return null;
            }

            if (DateTimeOffset.UtcNow - cached.CachedAtUtc >= VoiceSessionCacheLifetime)
            {
                _voiceSessionCache.Remove(guildId);
                return null;
            }

            return cached.Session.ChannelId == channelId ? cached.Session : null;
        }
    }

    private void StoreVoiceSession(DiscordVoiceSession session)
    {
        lock (_voiceJoinLock)
        {
            _voiceSessionCache[session.GuildId] = new CachedVoiceSession(
                session,
                DateTimeOffset.UtcNow
            );
        }
    }

    private void ClearCachedVoiceSession(ulong guildId)
    {
        lock (_voiceJoinLock)
        {
            _voiceSessionCache.Remove(guildId);
        }
    }

    private void ClearAllCachedVoiceSessions()
    {
        lock (_voiceJoinLock)
        {
            _voiceSessionCache.Clear();
        }
    }

    private VoiceJoinWaiter RegisterVoiceJoinWaiter(ulong guildId, ulong channelId)
    {
        lock (_voiceJoinLock)
        {
            // Параллельный вызов для того же канала ждёт ту же пару событий,
            // а не подменяет ожидание и не зависает до таймаута.
            if (
                _voiceJoinWaiters.TryGetValue(guildId, out var existing)
                && existing.ChannelId == channelId
                && !existing.Completion.Task.IsCompleted
            )
            {
                return existing;
            }

            var waiter = new VoiceJoinWaiter(guildId, channelId);
            _voiceJoinWaiters[guildId] = waiter;
            return waiter;
        }
    }

    private void UnregisterVoiceJoinWaiter(ulong guildId, VoiceJoinWaiter waiter)
    {
        lock (_voiceJoinLock)
        {
            if (
                _voiceJoinWaiters.TryGetValue(guildId, out var current)
                && ReferenceEquals(current, waiter)
            )
            {
                _voiceJoinWaiters.Remove(guildId);
            }
        }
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
        var guildId = args.GuildId;
        if (botUserId is null || guildId is not { } guild || args.UserId != botUserId.Value)
        {
            return;
        }

        VoiceJoinWaiter? waiter;
        lock (_voiceJoinLock)
        {
            _voiceJoinWaiters.TryGetValue(guild, out waiter);
        }

        waiter?.SetVoiceState(args.ChannelId, args.SessionId);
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

        VoiceJoinWaiter? waiter;
        lock (_voiceJoinLock)
        {
            _voiceJoinWaiters.TryGetValue(guildId, out waiter);
        }

        waiter?.SetVoiceServer(args.Endpoint, args.VoiceToken);
    }

    /// <summary>
    /// Ожидание пары <c>VOICE_STATE_UPDATE</c> + <c>VOICE_SERVER_UPDATE</c>
    /// для одного входа в канал. События приходят в любом порядке, поэтому
    /// результат собирается по частям.
    /// </summary>
    private sealed class VoiceJoinWaiter
    {
        private readonly ulong _guildId;
        private readonly Lock _lock = new();
        private string? _sessionId;
        private string? _token;
        private string? _endpoint;
        private bool _completed;

        public VoiceJoinWaiter(ulong guildId, ulong channelId)
        {
            _guildId = guildId;
            ChannelId = channelId;
        }

        public ulong ChannelId { get; }

        public TaskCompletionSource<DiscordVoiceSession?> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void SetVoiceState(ulong? updatedChannelId, string sessionId)
        {
            if (updatedChannelId != ChannelId || string.IsNullOrWhiteSpace(sessionId))
            {
                return;
            }

            lock (_lock)
            {
                _sessionId = sessionId;
                TryComplete();
            }
        }

        public void SetVoiceServer(string endpoint, string voiceToken)
        {
            if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(voiceToken))
            {
                return;
            }

            lock (_lock)
            {
                _endpoint = endpoint;
                _token = voiceToken;
                TryComplete();
            }
        }

        private void TryComplete()
        {
            if (
                _completed
                || string.IsNullOrWhiteSpace(_sessionId)
                || string.IsNullOrWhiteSpace(_token)
                || string.IsNullOrWhiteSpace(_endpoint)
            )
            {
                return;
            }

            _completed = true;
            Completion.TrySetResult(
                new DiscordVoiceSession(_guildId, ChannelId, _sessionId, _token, _endpoint)
            );
        }
    }

    private sealed record CachedVoiceSession(
        DiscordVoiceSession Session,
        DateTimeOffset CachedAtUtc
    );
}
