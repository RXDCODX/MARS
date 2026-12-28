using System.Collections.Concurrent;
using DSharpPlus;
using DSharpPlus.EventArgs;
using MARS.Discord.Application.Models;
using MARS.Discord.Infrastructure.Services.Gateway;

namespace MARS.Discord.Integration.Tests.Fakes;

/// <summary>
/// Подмена только внешней границы Discord API/токена: gRPC-контракт и
/// DiscordMessageGrpcService работают как в production, а исходящие сообщения
/// и файлы записываются в память.
/// </summary>
internal sealed class FakeDiscordGatewayService : IDiscordGatewayService
{
    public bool IsConnected => false;

    public DiscordClient? Client => null;

    public long ConnectionGeneration => 0;

    public List<SentMessage> SentMessages { get; } = [];

    public List<SentFile> SentFiles { get; } = [];

    public ulong? GetUserVoiceChannelId(ulong userId) => null;

    public ulong? GetGuildIdWithChannel(ulong channelId) => null;

    public Task SendVoiceLeaveAsync(ulong guildId, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<DiscordVoiceSession?> JoinVoiceChannelAsync(
        ulong guildId,
        ulong channelId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<DiscordVoiceSession?>(null);

    public DiscordVoiceSession? GetCachedVoiceSession(ulong guildId) => null;

    public void ClearVoiceSessionCache(ulong guildId) { }

    public void RegisterMessageCreatedHandler(
        Func<DiscordClient, MessageCreatedEventArgs, Task> handler
    ) { }

    public void RegisterVoiceStateUpdatedHandler(
        Func<DiscordClient, VoiceStateUpdatedEventArgs, Task> handler
    ) { }

    public void RegisterInteractionCreatedHandler(
        Func<DiscordClient, InteractionCreatedEventArgs, Task> handler
    ) { }

    public void RegisterComponentInteractionCreatedHandler(
        Func<DiscordClient, ComponentInteractionCreatedEventArgs, Task> handler
    ) { }

    public void RegisterConnectionEstablishedHandler(Func<Task> handler) { }

    public DiscordGatewayStatusSnapshot GetGatewayStatus() =>
        new(
            DiscordGatewayConnectionState.Disconnected,
            IsConnected: false,
            null,
            null,
            null,
            null,
            null,
            null,
            0,
            null
        );

    public Task<DiscordReconnectResult> ReconnectWithRebuildAsync(
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            new DiscordReconnectResult(false, "Discord недоступен", GetGatewayStatus())
        );

    public void NotifyHealthProbeSucceeded(long expectedGeneration) { }

    public void NotifyHealthProbeFailed(long expectedGeneration, string? error) { }

    public void NotifyHealthProbeUnauthorized(long expectedGeneration, string? error) { }

    public Task<DiscordClient?> EnsureConnectedAsync(
        CancellationToken cancellationToken = default
    ) => Task.FromResult<DiscordClient?>(null);

    public Task<DiscordOperationResult> SendMessageAsync(
        ulong channelId,
        string message,
        CancellationToken cancellationToken = default
    )
    {
        SentMessages.Add(new SentMessage(channelId, message, 0));
        return Task.FromResult(DiscordOperationResult.Ok());
    }

    public Task<DiscordOperationResult> SendReplyAsync(
        ulong channelId,
        string message,
        ulong replyToMessageId,
        CancellationToken cancellationToken = default
    )
    {
        SentMessages.Add(new SentMessage(channelId, message, replyToMessageId));
        return Task.FromResult(DiscordOperationResult.Ok());
    }

    public Task<DiscordOperationResult> DeleteMessageAsync(
        ulong channelId,
        ulong messageId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(DiscordOperationResult.Ok());

    public Task<IReadOnlyList<DiscordHistoryMessage>> GetChannelMessagesAsync(
        ulong channelId,
        ulong afterMessageId,
        int limit,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<DiscordHistoryMessage>>([]);

    public Task<bool> HasOwnReplyAsync(
        ulong channelId,
        ulong messageId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(false);

    public Task<IReadOnlyList<DiscordChannelOption>> ListGuildTextChannelsAsync(
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<DiscordChannelOption>>([]);

    public Task<DiscordOperationResult> SendFileAsync(
        ulong channelId,
        Stream stream,
        string fileName,
        string? caption,
        ulong replyToMessageId,
        int kind,
        CancellationToken cancellationToken = default
    )
    {
        SentFiles.Add(new SentFile(channelId, fileName, caption, replyToMessageId, kind));
        return Task.FromResult(DiscordOperationResult.Ok());
    }

    internal sealed record SentMessage(ulong ChannelId, string Message, ulong ReplyToMessageId);

    internal sealed record SentFile(
        ulong ChannelId,
        string FileName,
        string? Caption,
        ulong ReplyToMessageId,
        int Kind
    );
}
