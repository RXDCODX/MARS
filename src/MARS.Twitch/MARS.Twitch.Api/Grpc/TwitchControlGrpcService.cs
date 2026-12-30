using System.Diagnostics.CodeAnalysis;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Contracts.Clients;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Extensions;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.AutoMessages;
using MARS.Twitch.Infrastructure.Services.BlackList;
using MARS.Twitch.Infrastructure.Services.Connection;
using MARS.Twitch.Infrastructure.Services.Emotes;
using MARS.Twitch.Infrastructure.Services.EventSub;
using MARS.Twitch.Infrastructure.Services.HelloVideos;
using MARS.Twitch.Infrastructure.Services.Management;
using MARS.Twitch.Infrastructure.Services.MiniGamesStats;
using MARS.Twitch.Infrastructure.Services.PuntoSwitcher;
using MARS.Twitch.Infrastructure.Services.Rewards;
using MARS.Twitch.Infrastructure.Services.StreamManagement;
using MARS.Twitch.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TwitchLib.Api.Helix.Models.Moderation.BanUser;
using TwitchLib.Api.Interfaces;
using TwitchLib.Client.Interfaces;
using AppEmoteCatalogEntry = MARS.Twitch.Application.Models.EmoteCatalogEntry;
using ProtoTwitch = MARS.Shared.Contracts.Twitch.Control;

namespace MARS.Twitch.Api.Grpc;

[ExcludeFromCodeCoverage]
public sealed class TwitchControlGrpcService(
    ITwitchAPI api,
    ITwitchClient client,
    TokenService tokenService,
    ILeaderboardService leaderboardService,
    EventSubService eventSubService,
    ITwitchConnectionState twitchConnectionManager,
    TwitchStreamManagementService? streamManagementService = null,
    TwitchBlackListService? blackListService = null,
    AutoMessagesHandler? autoMessagesHandler = null,
    HelloVideoWorker? helloVideoWorker = null,
    MiniGamesManager? miniGamesManager = null,
    PuntoSwitcherService? puntoSwitcherService = null,
    ITwitchAuthNotifier? twitchAuthNotifier = null,
    ITwitchUserEnsureService? twitchUserEnsureService = null,
    TwitchUserInfoService? twitchUserInfoService = null,
    IDbContextFactory<TwitchDbContext>? twitchDbContextFactory = null,
    IBusinessActivityLogger? businessActivity = null,
    IEmoteCatalogCache? emoteCatalogCache = null,
    PendingRedemptionRefunder? pendingRedemptionRefunder = null,
    ILogger<TwitchControlGrpcService> logger = null!
) : ProtoTwitch.TwitchControlService.TwitchControlServiceBase
{
    private const int MaxMessageLength = 500;

    public override async Task<ProtoTwitch.TwitchUser> GetFullUserByLogin(
        ProtoTwitch.GetUserByLoginRequest request,
        ServerCallContext context
    )
    {
        var normalized = (request.Login ?? string.Empty).Trim().TrimStart('@');
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Логин не передан"));
        }

        var response = await api.Helix.Users.GetUsersAsync(null, new List<string> { normalized });
        var user = response?.Users?.FirstOrDefault();
        if (user is null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Пользователь не найден"));
        }

        return new ProtoTwitch.TwitchUser
        {
            TwitchId = user.Id,
            UserLogin = user.Login,
            DisplayName = user.DisplayName,
            ProfileImageUrl = user.ProfileImageUrl ?? string.Empty,
            ChatColor = twitchUserInfoService is null
                ? string.Empty
                : await twitchUserInfoService.GetUserChatColorAsync(
                    user.Id,
                    context.CancellationToken
                ) ?? string.Empty,
            IsModerator = false,
            IsVip = false,
        };
    }

    public override async Task<ProtoTwitch.TwitchUser> GetFullUserById(
        ProtoTwitch.GetUserByIdRequest request,
        ServerCallContext context
    )
    {
        var twitchId = (request.TwitchId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(twitchId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Twitch ID не передан"));
        }

        var response = await api.Helix.Users.GetUsersAsync(new List<string> { twitchId }, null);
        var user = response?.Users?.FirstOrDefault();
        if (user is null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Пользователь не найден"));
        }

        return new ProtoTwitch.TwitchUser
        {
            TwitchId = user.Id,
            UserLogin = user.Login,
            DisplayName = user.DisplayName,
            ProfileImageUrl = user.ProfileImageUrl ?? string.Empty,
            ChatColor = twitchUserInfoService is null
                ? string.Empty
                : await twitchUserInfoService.GetUserChatColorAsync(
                    user.Id,
                    context.CancellationToken
                ) ?? string.Empty,
            IsModerator = false,
            IsVip = false,
        };
    }

    public override async Task<ProtoTwitch.TwitchUser> EnsureUserByLogin(
        ProtoTwitch.GetUserByLoginRequest request,
        ServerCallContext context
    )
    {
        var normalized = (request.Login ?? string.Empty).Trim().TrimStart('@');
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Логин не передан"));
        }

        if (twitchUserEnsureService is null)
        {
            throw new RpcException(
                new Status(StatusCode.Unavailable, "Twitch user ensure service unavailable")
            );
        }

        var user = await twitchUserEnsureService.EnsureUserExistsByLoginAsync(
            normalized,
            context.CancellationToken
        );
        if (user is null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Пользователь не найден"));
        }

        return new ProtoTwitch.TwitchUser
        {
            TwitchId = user.TwitchId,
            UserLogin = user.UserLogin,
            DisplayName = user.DisplayName,
            ProfileImageUrl = user.ProfileImageUrl ?? string.Empty,
            ChatColor = user.ChatColor ?? string.Empty,
            IsModerator = user.IsModerator,
            IsVip = user.IsVip,
        };
    }

    public override async Task<ProtoTwitch.TwitchUser> GetStoredUserByLogin(
        ProtoTwitch.GetUserByLoginRequest request,
        ServerCallContext context
    )
    {
        var normalized = (request.Login ?? string.Empty).Trim().TrimStart('@').ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Логин не передан"));
        }

        if (twitchDbContextFactory is null)
        {
            throw new RpcException(
                new Status(StatusCode.Unavailable, "База пользователей Twitch недоступна")
            );
        }

        await using var db = await twitchDbContextFactory.CreateDbContextAsync(
            context.CancellationToken
        );
        var user = await db
            .TwitchUsers.AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.UserLogin.ToLower() == normalized,
                context.CancellationToken
            );
        if (user is null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Пользователь не найден"));
        }

        return new ProtoTwitch.TwitchUser
        {
            TwitchId = user.TwitchId,
            UserLogin = user.UserLogin,
            DisplayName = user.DisplayName,
            ProfileImageUrl = user.ProfileImageUrl ?? string.Empty,
            ChatColor = user.ChatColor ?? string.Empty,
            IsModerator = user.IsModerator,
            IsVip = user.IsVip,
        };
    }

    public override async Task<ProtoTwitch.BoolResult> SendChatMessage(
        ProtoTwitch.TwitchChatSendRequest request,
        ServerCallContext context
    )
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Message))
        {
            return new ProtoTwitch.BoolResult { Success = true };
        }

        var channel = string.IsNullOrWhiteSpace(request.Channel)
            ? TwitchConstants.Channel
            : request.Channel.Trim();
        var normalized = request
            .Message.Replace("\r\n", " ")
            .Replace("\n", " ")
            .Replace("\r", " ")
            .Replace("  ", " ")
            .Trim();

        var replyTo = request.ReplyTo?.Trim() ?? string.Empty;
        var firstChunk = true;

        while (normalized.Length > MaxMessageLength)
        {
            var splitAt = normalized.LastIndexOf(' ', MaxMessageLength);
            if (splitAt <= 0)
            {
                splitAt = MaxMessageLength;
            }

            await SendChunkAsync(
                channel,
                normalized[..splitAt],
                firstChunk ? replyTo : string.Empty
            );
            firstChunk = false;
            normalized = normalized[splitAt..].TrimStart(' ');
        }

        if (normalized.Length > 0)
        {
            await SendChunkAsync(channel, normalized, firstChunk ? replyTo : string.Empty);
        }

        return new ProtoTwitch.BoolResult { Success = true };
    }

    private async Task SendChunkAsync(string channel, string message, string replyTo)
    {
        if (!string.IsNullOrWhiteSpace(replyTo))
        {
            await client.SendReplyAsync(channel, replyTo, message);
            return;
        }

        await client.SendMessageAsync(channel, message);
    }

    public override async Task<ProtoTwitch.BoolResult> GrantVip(
        ProtoTwitch.TwitchVipGrantRequest request,
        ServerCallContext context
    )
    {
        if (request is null || string.IsNullOrWhiteSpace(request.UserId))
        {
            return new ProtoTwitch.BoolResult { Success = true };
        }

        var accessToken = tokenService.Token?.AccessToken;
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            logger?.LogWarning("VIP grant: no access token available");
            return new ProtoTwitch.BoolResult { Success = false };
        }

        try
        {
            await api.Helix.Channels.AddChannelVIPAsync(
                TwitchConstants.ChannelId,
                request.UserId,
                accessToken
            );
            logger?.LogInformation("VIP granted to user {UserId}", request.UserId);
            return new ProtoTwitch.BoolResult { Success = true };
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Twitch operation failed");
            return new ProtoTwitch.BoolResult { Success = false };
        }
    }

    public override async Task<ProtoTwitch.BoolResult> RefundReward(
        ProtoTwitch.RewardRefundRequest request,
        ServerCallContext context
    )
    {
        if (
            request is null
            || string.IsNullOrWhiteSpace(request.RewardId)
            || request.RedemptionIds.Count == 0
        )
        {
            logger?.LogWarning("Reward refund has no reward/redemption ids, skipped");
            businessActivity?.Log(
                new BusinessActivity
                {
                    Category = "twitch-reward",
                    Action = "reward-refunded",
                    Outcome = BusinessActivityOutcome.Rejected,
                    ActorType = "service",
                    ActorDisplayName = "MARS.Twitch",
                    Platform = "Twitch",
                    SubjectType = "reward",
                    Summary = "пропустил возврат награды без идентификаторов",
                }
            );
            return new ProtoTwitch.BoolResult { Success = true };
        }

        var accessToken = tokenService.Token?.AccessToken;
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            logger?.LogWarning("Reward refund: no access token available");
            businessActivity?.Log(
                new BusinessActivity
                {
                    Category = "twitch-reward",
                    Action = "reward-refunded",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "service",
                    ActorDisplayName = "MARS.Twitch",
                    Platform = "Twitch",
                    SubjectType = "reward",
                    SubjectId = request.RewardId,
                    Summary = "не удалось вернуть награду: нет токена Twitch",
                    Level = BusinessActivityLevel.Error,
                }
            );
            return new ProtoTwitch.BoolResult { Success = false };
        }

        try
        {
            await api.Helix.ChannelPoints.UpdateRedemptionStatusAsync(
                TwitchConstants.ChannelId,
                request.RewardId,
                request.RedemptionIds.ToList(),
                new TwitchLib.Api.Helix.Models.ChannelPoints.UpdateCustomRewardRedemptionStatus.UpdateCustomRewardRedemptionStatusRequest
                {
                    Status = TwitchLib.Api.Core.Enums.CustomRewardRedemptionStatus.CANCELED,
                },
                accessToken
            );

            logger?.LogInformation(
                "Refunded {Count} redemptions of reward {RewardId}: {Reason}",
                request.RedemptionIds.Count,
                request.RewardId,
                request.Reason
            );
            businessActivity?.Log(
                new BusinessActivity
                {
                    Category = "twitch-reward",
                    Action = "reward-refunded",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "service",
                    ActorDisplayName = "MARS.Twitch",
                    Platform = "Twitch",
                    SubjectType = "reward",
                    SubjectId = request.RewardId,
                    Summary = $"вернул {request.RedemptionIds.Count} погашений награды",
                    Metadata = new Dictionary<string, string?>
                    {
                        ["redemptionCount"] = request.RedemptionIds.Count.ToString(),
                    },
                }
            );
            return new ProtoTwitch.BoolResult { Success = true };
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Twitch operation failed");
            businessActivity?.Log(
                new BusinessActivity
                {
                    Category = "twitch-reward",
                    Action = "reward-refunded",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "service",
                    ActorDisplayName = "MARS.Twitch",
                    Platform = "Twitch",
                    SubjectType = "reward",
                    SubjectId = request.RewardId,
                    Summary = "не удалось вернуть награду",
                    Level = BusinessActivityLevel.Error,
                },
                ex
            );
            return new ProtoTwitch.BoolResult { Success = false };
        }
    }

    public override async Task<ProtoTwitch.UserRefundResponse> RefundUserPendingRedemptions(
        ProtoTwitch.UserRefundRequest request,
        ServerCallContext context
    )
    {
        var userId = (request?.UserId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new RpcException(
                new Status(StatusCode.InvalidArgument, "Twitch ID пользователя не передан")
            );
        }

        var reason = (request?.Reason ?? string.Empty).Trim();
        if (pendingRedemptionRefunder is null)
        {
            logger?.LogWarning("User refund: refunder service unavailable");
            return new ProtoTwitch.UserRefundResponse { Success = false };
        }

        if (string.IsNullOrWhiteSpace(tokenService.Token?.AccessToken))
        {
            logger?.LogWarning("User refund: no access token available ({Reason})", reason);
            return new ProtoTwitch.UserRefundResponse { Success = false };
        }

        var result = await pendingRedemptionRefunder.RefundAsync(userId, context.CancellationToken);

        logger?.LogInformation(
            "User refund for {UserId}: {Count} redemptions, {Points} points, reason: {Reason}",
            userId,
            result.RefundedCount,
            result.RefundedPoints,
            reason
        );
        businessActivity?.Log(
            new BusinessActivity
            {
                Category = "twitch-reward",
                Action = "user-redemptions-refunded",
                Outcome = result.Success
                    ? BusinessActivityOutcome.Succeeded
                    : BusinessActivityOutcome.Failed,
                ActorType = "service",
                ActorDisplayName = "MARS.Twitch",
                Platform = "Twitch",
                SubjectType = "user",
                SubjectId = userId,
                Summary = result.Success
                    ? $"вернул {result.RefundedCount} ожидающих погашений"
                    : $"частично вернул {result.RefundedCount} ожидающих погашений",
                Level = result.Success
                    ? BusinessActivityLevel.Information
                    : BusinessActivityLevel.Error,
                Metadata = new Dictionary<string, string?>
                {
                    ["reason"] = reason,
                    ["refundedPoints"] = result.RefundedPoints.ToString(),
                },
            }
        );

        return new ProtoTwitch.UserRefundResponse
        {
            Success = result.Success,
            RefundedCount = result.RefundedCount,
            RefundedPoints = result.RefundedPoints,
        };
    }

    public override async Task<ProtoTwitch.BoolResult> RecordMiniGameResult(
        ProtoTwitch.MiniGameResultRequest request,
        ServerCallContext context
    )
    {
        if (request is null || string.IsNullOrWhiteSpace(request.UserId))
        {
            logger?.LogWarning("MiniGame result has no user id, skipped");
            businessActivity?.Log(
                new BusinessActivity
                {
                    Category = "twitch-minigame",
                    Action = "win-recorded",
                    Outcome = BusinessActivityOutcome.Rejected,
                    ActorType = "service",
                    ActorDisplayName = "MARS.Twitch",
                    Platform = "Twitch",
                    SubjectType = "minigame",
                    Summary = "отклонил запись победы без пользователя",
                }
            );
            return new ProtoTwitch.BoolResult { Success = true };
        }

        try
        {
            switch (request.Game)
            {
                case "russian_roulette":
                    await leaderboardService.RecordRouletteWinAsync(
                        request.UserId,
                        request.WithWaifu,
                        context.CancellationToken
                    );
                    break;
                case "quiz":
                    await leaderboardService.RecordTriviaWinAsync(
                        request.UserId,
                        request.WithWaifu,
                        context.CancellationToken
                    );
                    break;
                case "audio_quiz":
                    logger?.LogInformation("AudioQuiz win by {UserName}", request.UserName);
                    break;
            }

            businessActivity?.Log(
                new BusinessActivity
                {
                    Category = "twitch-minigame",
                    Action = "win-recorded",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "user",
                    ActorId = request.UserId,
                    ActorDisplayName = request.UserName,
                    Platform = "Twitch",
                    SubjectType = "minigame",
                    SubjectId = request.Game,
                    Summary = $"записал победу в мини-игре {request.Game}",
                    Metadata = new Dictionary<string, string?>
                    {
                        ["withWaifu"] = request.WithWaifu.ToString(),
                    },
                }
            );
            return new ProtoTwitch.BoolResult { Success = true };
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Failed to record mini-game result");
            businessActivity?.Log(
                new BusinessActivity
                {
                    Category = "twitch-minigame",
                    Action = "win-recorded",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "user",
                    ActorId = request.UserId,
                    ActorDisplayName = request.UserName,
                    Platform = "Twitch",
                    SubjectType = "minigame",
                    SubjectId = request.Game,
                    Summary = "не удалось записать победу в мини-игре",
                    Level = BusinessActivityLevel.Error,
                },
                ex
            );
            return new ProtoTwitch.BoolResult { Success = false };
        }
    }

    public override async Task<ProtoTwitch.LeaderboardTopResponse> GetLeaderboardTop(
        ProtoTwitch.GetLeaderboardTopRequest request,
        ServerCallContext context
    )
    {
        var result = await leaderboardService.GetTopAsync(request.Count, context.CancellationToken);
        if (!result.Success || result.Result is null)
        {
            throw new RpcException(
                new Status(
                    StatusCode.Internal,
                    result.ErrorMessage ?? "Не удалось получить топ победителей мини-игр"
                )
            );
        }

        var response = new ProtoTwitch.LeaderboardTopResponse();
        response.Entries.AddRange(
            result.Result.Select(user => new ProtoTwitch.LeaderboardEntry
            {
                TwitchId = user.TwitchId,
                DisplayName = user.TwitchUser?.DisplayName ?? string.Empty,
                TotalWins = user.TotalWins,
                RussianRouletteWins = user.RussianRouletteWins,
                TriviaWins = user.TriviaWins,
            })
        );

        return response;
    }

    public override async Task<ProtoTwitch.LeaderboardStatsResponse> GetUserStats(
        ProtoTwitch.GetUserStatsRequest request,
        ServerCallContext context
    )
    {
        var result = await leaderboardService.GetUserStatsAsync(
            request.TwitchId,
            context.CancellationToken
        );
        if (!result.Success)
        {
            throw new RpcException(
                new Status(
                    StatusCode.Internal,
                    result.ErrorMessage ?? "Не удалось получить статистику мини-игр"
                )
            );
        }

        var stats = result.Result!;
        var response = new ProtoTwitch.LeaderboardStatsResponse
        {
            Place = stats.Place,
            HasUser = stats.User is not null,
        };

        if (stats.User is not null)
        {
            response.User = new ProtoTwitch.LeaderboardEntry
            {
                TwitchId = stats.User.TwitchId,
                DisplayName = stats.User.TwitchUser?.DisplayName ?? string.Empty,
                TotalWins = stats.User.TotalWins,
                RussianRouletteWins = stats.User.RussianRouletteWins,
                TriviaWins = stats.User.TriviaWins,
            };
        }

        return response;
    }

    public override Task<ProtoTwitch.TwitchConnectionState> GetConnectionState(
        Empty request,
        ServerCallContext context
    ) =>
        Task.FromResult(
            new ProtoTwitch.TwitchConnectionState
            {
                IsEventSubConnected = eventSubService.IsWebSocketConnected,
                IsTwitchChatConnected = twitchConnectionManager.IsConnected,
                JoinedChannels = twitchConnectionManager.JoinedChannels ?? string.Empty,
                LastConnectedAt =
                    twitchConnectionManager.LastConnectedAt?.ToString("yyyy-MM-dd HH:mm:ss")
                    ?? string.Empty,
                LastDisconnectedAt =
                    twitchConnectionManager.LastDisconnectedAt?.ToString("yyyy-MM-dd HH:mm:ss")
                    ?? string.Empty,
                LastDisconnectReason = twitchConnectionManager.LastDisconnectReason ?? string.Empty,
                ReconnectAttempts = twitchConnectionManager.ReconnectAttempts,
                IsReconnecting = twitchConnectionManager.IsReconnecting,
            }
        );

    public override async Task<ProtoTwitch.StreamTitleResponse> GetStreamTitle(
        Empty request,
        ServerCallContext context
    )
    {
        var title = streamManagementService is null
            ? null
            : await streamManagementService.GetCurrentTitleAsync();
        return new ProtoTwitch.StreamTitleResponse { Title = title ?? string.Empty };
    }

    public override async Task<ProtoTwitch.BoolResult> ChangeStreamTitle(
        ProtoTwitch.ChangeStreamTitleRequest request,
        ServerCallContext context
    )
    {
        var title = (request?.Title ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            return new ProtoTwitch.BoolResult { Success = false };
        }

        if (title.Length > 140)
        {
            title = title[..140];
        }

        var success = streamManagementService is null
            ? false
            : await streamManagementService.ChangeStreamTitleAsync(title);
        return new ProtoTwitch.BoolResult { Success = success };
    }

    public override async Task<ProtoTwitch.StreamGameResponse> GetStreamGame(
        Empty request,
        ServerCallContext context
    )
    {
        var gameName = streamManagementService is null
            ? null
            : await streamManagementService.GetCurrentGameNameAsync();
        return new ProtoTwitch.StreamGameResponse { GameName = gameName ?? string.Empty };
    }

    public override async Task<ProtoTwitch.ChangeStreamGameResult> ChangeStreamGame(
        ProtoTwitch.ChangeStreamGameRequest request,
        ServerCallContext context
    )
    {
        var gameName = (request?.GameName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(gameName))
        {
            return new ProtoTwitch.ChangeStreamGameResult { Failed = true };
        }

        var result = streamManagementService is null
            ? StreamGameChangeResult.Failed()
            : await streamManagementService.ChangeStreamGameAsync(gameName);
        var response = new ProtoTwitch.ChangeStreamGameResult
        {
            Success = result.Success,
            GameName = result.GameName ?? string.Empty,
            Failed = result.IsFailure,
        };
        response.Candidates.AddRange(result.Candidates);
        return response;
    }

    public override async Task<ProtoTwitch.TwitchUser> AddBlacklistedUser(
        ProtoTwitch.BlacklistUserRequest request,
        ServerCallContext context
    )
    {
        var user = blackListService is null
            ? null
            : await blackListService.AddTwitchBlacklistedUserAsync(
                request?.Input,
                true,
                context.CancellationToken
            );
        if (user is null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Пользователь не найден"));
        }

        return new ProtoTwitch.TwitchUser
        {
            TwitchId = user.TwitchId,
            UserLogin = user.DisplayName ?? string.Empty,
            DisplayName = user.DisplayName ?? string.Empty,
        };
    }

    public override async Task<ProtoTwitch.BoolResult> RemoveBlacklistedUser(
        ProtoTwitch.BlacklistUserRequest request,
        ServerCallContext context
    )
    {
        var user = blackListService is null
            ? null
            : await blackListService.RemoveTwitchBlacklistedUserAsync(
                request?.Input,
                context.CancellationToken
            );
        return new ProtoTwitch.BoolResult { Success = user is not null };
    }

    public override async Task<ProtoTwitch.BoolResult> Reconnect(
        Empty request,
        ServerCallContext context
    )
    {
        var success = twitchConnectionManager is TwitchConnectionManager manager
            ? await manager.ReconnectAsync()
            : false;
        return new ProtoTwitch.BoolResult { Success = success };
    }

    public override async Task<ProtoTwitch.StringResult> ExecuteAutoMessage(
        Empty request,
        ServerCallContext context
    )
    {
        if (autoMessagesHandler is not null)
            await autoMessagesHandler.ExecuteAutoMessage();
        return new ProtoTwitch.StringResult { Text = "Авто-сообщение отправлено.", Success = true };
    }

    public override async Task<ProtoTwitch.StringResult> TestHelloVideo(
        ProtoTwitch.HelloVideoRequest request,
        ServerCallContext context
    )
    {
        var result = helloVideoWorker is null
            ? null
            : await helloVideoWorker.TestVideo(request?.Name ?? string.Empty, request?.Color);
        return new ProtoTwitch.StringResult
        {
            Text = result ?? "Не удалось сгенерировать видео.",
            Success = !string.IsNullOrWhiteSpace(result),
        };
    }

    public override async Task<ProtoTwitch.BoolResult> CancelMiniGames(
        Empty request,
        ServerCallContext context
    )
    {
        if (miniGamesManager is not null)
            await miniGamesManager.CancelAllGamesAsync();
        return new ProtoTwitch.BoolResult { Success = true };
    }

    public override async Task<ProtoTwitch.BoolResult> TogglePuntoSwitcher(
        Empty request,
        ServerCallContext context
    )
    {
        var enabled = puntoSwitcherService is null
            ? false
            : await puntoSwitcherService.ToggleFilterAsync(context.CancellationToken);
        return new ProtoTwitch.BoolResult { Success = enabled };
    }

    public override async Task<ProtoTwitch.StringResult> GetEventSubSubscriptions(
        Empty request,
        ServerCallContext context
    )
    {
        var response = await eventSubService.GetEventSubsAsync();
        if (response?.Subscriptions is null || response.Subscriptions.Length == 0)
        {
            return new ProtoTwitch.StringResult
            {
                Text = "Активных EventSub-подписок нет.",
                Success = true,
            };
        }

        var lines = response.Subscriptions.Select(subscription =>
            $"{subscription.Type} - {subscription.Status}"
        );
        return new ProtoTwitch.StringResult { Text = string.Join("\n", lines), Success = true };
    }

    public override async Task<ProtoTwitch.StringResult> ResubscribeEventSub(
        Empty request,
        ServerCallContext context
    )
    {
        var result = await eventSubService.ResubscribeToEventSubAsync();
        return new ProtoTwitch.StringResult { Text = result, Success = true };
    }

    public override async Task<ProtoTwitch.BoolResult> TimeoutUser(
        ProtoTwitch.TimeoutUserRequest request,
        ServerCallContext context
    )
    {
        if (string.IsNullOrWhiteSpace(request?.UserId))
        {
            return new ProtoTwitch.BoolResult { Success = false };
        }

        var accessToken = tokenService.Token?.AccessToken;
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return new ProtoTwitch.BoolResult { Success = false };
        }

        try
        {
            var response = await api.Helix.Users.GetUsersAsync(new List<string> { request.UserId });
            var user = response?.Users?.FirstOrDefault();
            if (user is null)
            {
                return new ProtoTwitch.BoolResult { Success = false };
            }

            await api.Helix.Moderation.BanUserAsync(
                TwitchConstants.ChannelId,
                TwitchConstants.BotId,
                new TwitchLib.Api.Helix.Models.Moderation.BanUser.BanUserRequest
                {
                    UserId = request.UserId,
                    Duration = 1,
                    Reason = "vanish",
                },
                tokenService.Token!.AccessToken
            );
            return new ProtoTwitch.BoolResult { Success = true };
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Twitch timeout operation failed");
            return new ProtoTwitch.BoolResult { Success = false };
        }
    }

    public override async Task<ProtoTwitch.SevenTvEmotesResponse> GetSevenTvEmotes(
        Empty request,
        ServerCallContext context
    )
    {
        var response = new ProtoTwitch.SevenTvEmotesResponse();
        if (twitchDbContextFactory is null)
        {
            return response;
        }

        try
        {
            await using var db = await twitchDbContextFactory.CreateDbContextAsync(
                context.CancellationToken
            );
            var names = await db
                .SevenTvEmotes.AsNoTracking()
                .Select(e => e.Name)
                .ToListAsync(context.CancellationToken);
            response.Names.AddRange(names);
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Failed to read 7TV emotes from database");
        }

        return response;
    }

    public override async Task<ProtoTwitch.EmoteCatalogResponse> GetEmoteCatalog(
        Empty request,
        ServerCallContext context
    )
    {
        var entries = emoteCatalogCache is null
            ? null
            : await emoteCatalogCache.GetCatalogAsync(context.CancellationToken);

        if (entries is null || entries.Count == 0)
        {
            entries = await LoadEmoteCatalogFromDatabaseAsync(context.CancellationToken);
            if (entries.Count > 0 && emoteCatalogCache is not null)
            {
                await emoteCatalogCache.SetCatalogAsync(entries, context.CancellationToken);
            }
        }

        var response = new ProtoTwitch.EmoteCatalogResponse();
        response.Entries.AddRange(
            entries.Select(entry => new ProtoTwitch.EmoteCatalogEntry
            {
                Provider = entry.Provider,
                Scope = entry.Scope,
                EmoteId = entry.EmoteId,
                Name = entry.Name,
            })
        );

        return response;
    }

    private async Task<List<AppEmoteCatalogEntry>> LoadEmoteCatalogFromDatabaseAsync(
        CancellationToken cancellationToken
    )
    {
        if (twitchDbContextFactory is null)
        {
            return [];
        }

        try
        {
            await using var db = await twitchDbContextFactory.CreateDbContextAsync(
                cancellationToken
            );
            return await db
                .Emotes.AsNoTracking()
                .Select(e => new AppEmoteCatalogEntry
                {
                    Provider = e.Provider,
                    Scope = e.Scope,
                    EmoteId = e.EmoteId,
                    Name = e.Name,
                    Flags = e.Flags,
                    Animated = e.Animated,
                    ZeroWidth = e.ZeroWidth,
                    Width = e.Width,
                    Height = e.Height,
                    ContentType = e.ContentType,
                })
                .ToListAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Failed to read emote catalog from database");
            return [];
        }
    }

    public override async Task<ProtoTwitch.BoolResult> JoinChannelAndSend(
        ProtoTwitch.JoinChannelAndSendRequest request,
        ServerCallContext context
    )
    {
        if (
            string.IsNullOrWhiteSpace(request?.Channel)
            || string.IsNullOrWhiteSpace(request.Message)
        )
        {
            return new ProtoTwitch.BoolResult { Success = false };
        }

        try
        {
            await client.SendMessageAsync(request.Channel, request.Message);
            return new ProtoTwitch.BoolResult { Success = true };
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Twitch join/send operation failed");
            return new ProtoTwitch.BoolResult { Success = false };
        }
    }

    public override async Task<ProtoTwitch.BoolResult> NotifyMissingTwitchToken(
        Empty request,
        ServerCallContext context
    )
    {
        var success = twitchAuthNotifier is null
            ? false
            : await twitchAuthNotifier.NotifyMissingTokenAsync();
        return new ProtoTwitch.BoolResult { Success = success };
    }
}
