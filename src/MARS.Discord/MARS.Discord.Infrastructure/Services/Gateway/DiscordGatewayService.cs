using System.Diagnostics.CodeAnalysis;
using System.IO;
using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using DSharpPlus.Net.Abstractions;
using DSharpPlus.Voice;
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
    private readonly Lock _handlersLock = new();
    private readonly SemaphoreSlim _connectLock = new(1, 1);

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
                            events.HandleInteractionCreated(HandleInteractionCreatedAsync);
                            events.HandleComponentInteractionCreated(
                                HandleComponentInteractionCreatedAsync
                            );
                        })
                        .UseVoice()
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
}
