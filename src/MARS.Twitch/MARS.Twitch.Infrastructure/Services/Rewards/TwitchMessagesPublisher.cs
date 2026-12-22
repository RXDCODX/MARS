using MARS.Shared.Constants.Twitch;
using MARS.Shared.Contracts.Messaging;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Extensions;
using MARS.Twitch.Infrastructure.Services.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TwitchLib.Client.Events;
using TwitchLib.Client.Interfaces;
using Wolverine;
using ChatMessage = TwitchLib.Client.Models.ChatMessage;

namespace MARS.Twitch.Infrastructure.Services.Rewards;

/// <summary>
/// Единственный публикатор событий чата.
/// </summary>
public class TwitchMessagesPublisher(
    ITwitchClient client,
    IHostApplicationLifetime lifetime,
    ITwitchEventValidationService validator,
    IServiceScopeFactory scopeFactory,
    ILogger<TwitchMessagesPublisher>? logger = null
) : BackgroundService
{
    private readonly CancellationToken _token = lifetime.ApplicationStopping;

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        lifetime.ApplicationStarted.Register(() =>
        {
            client.OnMessageReceived += ClientOnOnMessageReceived;
            client.OnMessageCleared += ClientOnOnMessageCleared;
        });

        lifetime.ApplicationStopping.Register(() =>
        {
            client.OnMessageReceived -= ClientOnOnMessageReceived;
            client.OnMessageCleared -= ClientOnOnMessageCleared;
        });

        return Task.CompletedTask;
    }

    private async Task ClientOnOnMessageCleared(object? sender, OnMessageClearedArgs args)
    {
        if (args.Channel.Equals(TwitchConstants.Channel, StringComparison.OrdinalIgnoreCase))
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            await bus.PublishAsync(
                new ChatMessageDeletedEvent
                {
                    MessageId = args.TargetMessageId,
                    Channel = args.Channel,
                    DeletedAt = DateTime.UtcNow,
                }
            );
        }
    }

    private async Task ClientOnOnMessageReceived(object? sender, OnMessageReceivedArgs args)
    {
        var vr = await validator
            .ForMessageReceived(args)
            .RequireChannel()
            .SkipBlacklisted()
            .ValidateWithResponseAsync(args.ChatMessage.Username);

        if (vr.IsInvalid)
        {
            return;
        }

        var chatMessage = new ChatEventMessageEvent
        {
            Id = args.ChatMessage.Id,
            UserId = args.ChatMessage.UserId,
            UserName = args.ChatMessage.Username,
            Message = args.ChatMessage.Message,
            IsModerator = args.ChatMessage.UserDetail.IsModerator,
            IsVip = args.ChatMessage.UserDetail.IsVip,
            IsBroadcaster = args.ChatMessage.UserId == TwitchConstants.ChannelId,
            ChatColor = args.ChatMessage.HexColor,
            CustomRewardId = args.ChatMessage.CustomRewardId,
            Bits = args.ChatMessage.Bits,
            BitsInDollars = args.ChatMessage.BitsInDollars,
            Channel = args.ChatMessage.Channel,
            EmoteReplacedMessage = args.ChatMessage.EmoteReplacedMessage,
            IsFirstMessage = args.ChatMessage.IsFirstMessage,
            IsHighlighted = args.ChatMessage.IsHighlighted,
            RoomId = args.ChatMessage.RoomId,
            BotUsername = args.ChatMessage.BotUsername,
            TmiSent = args.ChatMessage.TmiSent,
            IsSkippingSubMode = args.ChatMessage.IsSkippingSubMode,
            DisplayName = args.ChatMessage.DisplayName,
        };

        // Обогащаем событие данными пользователя (включая AliasNickname) на границе отправителя.
        try
        {
            await using var dbScope = scopeFactory.CreateAsyncScope();
            var db = dbScope.ServiceProvider.GetService<TwitchDbContext>();
            if (db is not null)
            {
                var entity = await db
                    .TwitchUsers.AsNoTracking()
                    .FirstOrDefaultAsync(u => u.TwitchId == args.ChatMessage.UserId, _token);
                if (entity is not null)
                {
                    chatMessage.User = new MARS.Shared.Kernel.TwitchUser
                    {
                        TwitchId = entity.TwitchId,
                        UserLogin = entity.UserLogin,
                        DisplayName = entity.DisplayName,
                        ProfileImageUrl = entity.ProfileImageUrl,
                        ChatColor = entity.ChatColor,
                        IsModerator = entity.IsModerator,
                        IsVip = entity.IsVip,
                        FollowedAt = entity.FollowedAt,
                        LastUpdated = entity.LastUpdated,
                        CreatedAt = entity.CreatedAt,
                        AliasNickname = entity.AliasNickname,
                        IsInBlockList = entity.IsInBlockList,
                    };
                }
            }
        }
        catch (OperationCanceledException) when (_token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Не блокируем публикацию сообщения из-за ошибки обогащения.
            logger?.LogDebug(ex, "Failed to enrich chat message event with user data");
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

        if (string.IsNullOrWhiteSpace(args.ChatMessage.CustomRewardId))
        {
            await bus.PublishAsync(chatMessage);
        }
        else
        {
            await bus.PublishAsync(new RewardInputChatMessageEvent { Message = chatMessage });
        }
    }
}
