using System.Diagnostics.CodeAnalysis;
using System.IO;
using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using DSharpPlus.Net.Abstractions;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Options;
using DiscordConfig = MARS.Discord.Application.Configuration.DiscordConfiguration;

namespace MARS.Discord.Infrastructure.Services.Gateway;

[ExcludeFromCodeCoverage]
public class DiscordGatewayService(
    IOptions<DiscordConfig> configuration,
    IBusinessActivityLogger businessActivity,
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
    private readonly Lock _handlersLock = new();
    private readonly SemaphoreSlim _connectLock = new(1, 1);
    private readonly VoiceJoinCoordinator _voiceJoinCoordinator = new();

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
                _voiceJoinCoordinator.ClearAllSessions();
            }

            LogBotActivity(
                "disconnected",
                BusinessActivityOutcome.Succeeded,
                "отключился от Discord"
            );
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

    /// <summary>Сколько последних сообщений канала просматривает проверка ответа.</summary>
    internal const int OwnReplyLookupLimit = 50;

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
                    LogBotActivity(
                        "connected",
                        BusinessActivityOutcome.Succeeded,
                        "подключился к Discord"
                    );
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

    private void LogBotActivity(string action, BusinessActivityOutcome outcome, string summary) =>
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "discord-bot",
                Action = action,
                Outcome = outcome,
                ActorType = "service",
                ActorDisplayName = "MARS.Discord",
                Platform = "Discord",
                SubjectType = "discord-bot",
                Summary = summary,
            }
        );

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
