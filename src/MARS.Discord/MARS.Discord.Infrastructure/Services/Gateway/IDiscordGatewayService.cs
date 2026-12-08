using System.Diagnostics.CodeAnalysis;
using System.IO;
using DSharpPlus;
using DSharpPlus.EventArgs;
using MARS.Discord.Application.Models;

namespace MARS.Discord.Infrastructure.Services.Gateway;

public interface IDiscordGatewayService
{
    bool IsConnected { get; }
    DiscordClient? Client { get; }

    /// <summary>
    /// Голосовой канал, в котором сейчас находится пользователь, или
    /// <c>null</c>, если он не в голосе или состояние ещё не пришло.
    /// </summary>
    ulong? GetUserVoiceChannelId(ulong userId);

    /// <summary>Гильдия, которой принадлежит канал, или <c>null</c>.</summary>
    ulong? GetGuildIdWithChannel(ulong channelId);

    /// <summary>
    /// Просит Discord отключить бота от голосового канала гильдии.
    /// </summary>
    /// <remarks>
    /// Не ждёт закрытия voice-websocket: <c>VoiceNextConnection.Dispose</c>
    /// синхронно ждёт его без таймаута, поэтому единственный надёжный способ
    /// выйти — отправить состояние голоса с <c>channel_id = null</c>.
    /// </remarks>
    Task SendVoiceLeaveAsync(ulong guildId, CancellationToken cancellationToken = default);

    void RegisterMessageCreatedHandler(Func<DiscordClient, MessageCreatedEventArgs, Task> handler);
    void RegisterVoiceStateUpdatedHandler(
        Func<DiscordClient, VoiceStateUpdatedEventArgs, Task> handler
    );
    void RegisterInteractionCreatedHandler(
        Func<DiscordClient, InteractionCreatedEventArgs, Task> handler
    );
    void RegisterComponentInteractionCreatedHandler(
        Func<DiscordClient, ComponentInteractionCreatedEventArgs, Task> handler
    );

    Task<DiscordClient?> EnsureConnectedAsync(CancellationToken cancellationToken = default);
    Task<DiscordOperationResult> SendMessageAsync(
        ulong channelId,
        string message,
        CancellationToken cancellationToken = default
    );

    Task<DiscordOperationResult> SendFileAsync(
        ulong channelId,
        Stream stream,
        string fileName,
        string? caption,
        ulong replyToMessageId,
        int kind,
        CancellationToken cancellationToken = default
    );
}
