using System.Diagnostics.CodeAnalysis;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Grpc.Net.ClientFactory;
using MARS.Twitch.Models;
using DomainTwitch = MARS.Shared.Contracts.Clients;
using ProtoTwitch = MARS.Shared.Contracts.Twitch.Control;

namespace MARS.Platform.Infrastructure.Grpc.Twitch;

[ExcludeFromCodeCoverage]
internal sealed class TwitchApi(GrpcClientFactory clientFactory) : ITwitchApi
{
    public async Task<MARS.Twitch.Models.TwitchUserDto?> GetFullUserByLoginAsync(
        string login,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(login))
        {
            return null;
        }

        try
        {
            var response = await clientFactory
                .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>(
                    "TwitchCore"
                )
                .GetFullUserByLoginAsync(
                    new ProtoTwitch.GetUserByLoginRequest { Login = login },
                    cancellationToken: cancellationToken
                );

            return new MARS.Twitch.Models.TwitchUserDto
            {
                TwitchId = response.TwitchId,
                UserLogin = response.UserLogin,
                DisplayName = response.DisplayName,
                ProfileImageUrl = string.IsNullOrWhiteSpace(response.ProfileImageUrl)
                    ? null
                    : response.ProfileImageUrl,
                ChatColor = string.IsNullOrWhiteSpace(response.ChatColor)
                    ? null
                    : response.ChatColor,
                IsModerator = response.IsModerator,
                IsVip = response.IsVip,
                IsBroadcaster = response.IsBroadcaster,
                IsSimpleUser = response.IsSimpleUser,
                AliasNickname = string.IsNullOrWhiteSpace(response.AliasNickname)
                    ? null
                    : response.AliasNickname,
                IsInBlockList = response.IsInBlockList,
                FollowedAt = response.FollowedAt is null ? null : response.FollowedAt.ToDateTime(),
                LastUpdated = response.LastUpdated is null
                    ? null
                    : response.LastUpdated.ToDateTime(),
                CreatedAt = response.CreatedAt is null ? null : response.CreatedAt.ToDateTime(),
            };
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<MARS.Twitch.Models.TwitchUserDto?> GetFullUserByIdAsync(
        string twitchId,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(twitchId))
        {
            return null;
        }

        try
        {
            var response = await clientFactory
                .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>(
                    "TwitchCore"
                )
                .GetFullUserByIdAsync(
                    new ProtoTwitch.GetUserByIdRequest { TwitchId = twitchId },
                    cancellationToken: cancellationToken
                );

            return new MARS.Twitch.Models.TwitchUserDto
            {
                TwitchId = response.TwitchId,
                UserLogin = response.UserLogin,
                DisplayName = response.DisplayName,
                ProfileImageUrl = string.IsNullOrWhiteSpace(response.ProfileImageUrl)
                    ? null
                    : response.ProfileImageUrl,
                ChatColor = string.IsNullOrWhiteSpace(response.ChatColor)
                    ? null
                    : response.ChatColor,
                IsModerator = response.IsModerator,
                IsVip = response.IsVip,
                IsBroadcaster = response.IsBroadcaster,
                IsSimpleUser = response.IsSimpleUser,
                AliasNickname = string.IsNullOrWhiteSpace(response.AliasNickname)
                    ? null
                    : response.AliasNickname,
                IsInBlockList = response.IsInBlockList,
                FollowedAt = response.FollowedAt is null ? null : response.FollowedAt.ToDateTime(),
                LastUpdated = response.LastUpdated is null
                    ? null
                    : response.LastUpdated.ToDateTime(),
                CreatedAt = response.CreatedAt is null ? null : response.CreatedAt.ToDateTime(),
            };
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<MARS.Twitch.Models.TwitchUserDto?> EnsureUserByLoginAsync(
        string login,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(login))
        {
            return null;
        }

        try
        {
            var response = await clientFactory
                .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>(
                    "TwitchCore"
                )
                .EnsureUserByLoginAsync(
                    new ProtoTwitch.GetUserByLoginRequest { Login = login },
                    cancellationToken: cancellationToken
                );

            return new MARS.Twitch.Models.TwitchUserDto
            {
                TwitchId = response.TwitchId,
                UserLogin = response.UserLogin,
                DisplayName = response.DisplayName,
                ProfileImageUrl = string.IsNullOrWhiteSpace(response.ProfileImageUrl)
                    ? null
                    : response.ProfileImageUrl,
                ChatColor = string.IsNullOrWhiteSpace(response.ChatColor)
                    ? null
                    : response.ChatColor,
                IsModerator = response.IsModerator,
                IsVip = response.IsVip,
                IsBroadcaster = response.IsBroadcaster,
                IsSimpleUser = response.IsSimpleUser,
                AliasNickname = string.IsNullOrWhiteSpace(response.AliasNickname)
                    ? null
                    : response.AliasNickname,
                IsInBlockList = response.IsInBlockList,
                FollowedAt = response.FollowedAt is null ? null : response.FollowedAt.ToDateTime(),
                LastUpdated = response.LastUpdated is null
                    ? null
                    : response.LastUpdated.ToDateTime(),
                CreatedAt = response.CreatedAt is null ? null : response.CreatedAt.ToDateTime(),
            };
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<MARS.Twitch.Models.TwitchUserDto?> GetStoredUserByLoginAsync(
        string login,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(login))
        {
            return null;
        }

        try
        {
            var response = await clientFactory
                .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>(
                    "TwitchCore"
                )
                .GetStoredUserByLoginAsync(
                    new ProtoTwitch.GetUserByLoginRequest { Login = login },
                    cancellationToken: cancellationToken
                );

            return new MARS.Twitch.Models.TwitchUserDto
            {
                TwitchId = response.TwitchId,
                UserLogin = response.UserLogin,
                DisplayName = response.DisplayName,
                ProfileImageUrl = string.IsNullOrWhiteSpace(response.ProfileImageUrl)
                    ? null
                    : response.ProfileImageUrl,
                ChatColor = string.IsNullOrWhiteSpace(response.ChatColor)
                    ? null
                    : response.ChatColor,
                IsModerator = response.IsModerator,
                IsVip = response.IsVip,
                IsBroadcaster = response.IsBroadcaster,
                IsSimpleUser = response.IsSimpleUser,
                AliasNickname = string.IsNullOrWhiteSpace(response.AliasNickname)
                    ? null
                    : response.AliasNickname,
                IsInBlockList = response.IsInBlockList,
                FollowedAt = response.FollowedAt is null ? null : response.FollowedAt.ToDateTime(),
                LastUpdated = response.LastUpdated is null
                    ? null
                    : response.LastUpdated.ToDateTime(),
                CreatedAt = response.CreatedAt is null ? null : response.CreatedAt.ToDateTime(),
            };
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<bool> SendChatMessageAsync(
        ProtoTwitch.TwitchChatSendRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .SendChatMessageAsync(
                new ProtoTwitch.TwitchChatSendRequest
                {
                    Channel = request.Channel,
                    Message = request.Message,
                    ReplyTo = request.ReplyTo ?? string.Empty,
                },
                cancellationToken: cancellationToken
            );

        return response.Success;
    }

    public async Task<bool> GrantVipAsync(
        string userId,
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .GrantVipAsync(
                new ProtoTwitch.TwitchVipGrantRequest { UserId = userId },
                cancellationToken: cancellationToken
            );

        return response.Success;
    }

    public async Task<bool> RefundRewardAsync(
        string rewardId,
        IReadOnlyList<string> redemptionIds,
        string? reason,
        CancellationToken cancellationToken = default
    )
    {
        var request = new ProtoTwitch.RewardRefundRequest
        {
            RewardId = rewardId,
            Reason = reason ?? string.Empty,
        };
        request.RedemptionIds.AddRange(redemptionIds);

        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .RefundRewardAsync(request, cancellationToken: cancellationToken);

        return response.Success;
    }

    public async Task<bool> RecordMiniGameResultAsync(
        string game,
        string userId,
        string userName,
        bool withWaifu,
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .RecordMiniGameResultAsync(
                new ProtoTwitch.MiniGameResultRequest
                {
                    Game = game,
                    UserId = userId,
                    UserName = userName,
                    WithWaifu = withWaifu,
                },
                cancellationToken: cancellationToken
            );

        return response.Success;
    }

    public async Task<DomainTwitch.LeaderboardTop?> GetLeaderboardTopAsync(
        int count,
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .GetLeaderboardTopAsync(
                new ProtoTwitch.GetLeaderboardTopRequest { Count = count },
                cancellationToken: cancellationToken
            );

        return new DomainTwitch.LeaderboardTop(response.Entries.Select(ToModel).ToList());
    }

    public async Task<DomainTwitch.LeaderboardStats?> GetUserStatsAsync(
        string twitchId,
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .GetUserStatsAsync(
                new ProtoTwitch.GetUserStatsRequest { TwitchId = twitchId },
                cancellationToken: cancellationToken
            );

        return new DomainTwitch.LeaderboardStats(
            response.Place,
            response.HasUser ? ToModel(response.User) : null
        );
    }

    public async Task<TwitchConnectionState> GetConnectionStateAsync(
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .GetConnectionStateAsync(new Empty(), cancellationToken: cancellationToken);

        return new TwitchConnectionState(
            response.IsEventSubConnected,
            response.IsTwitchChatConnected,
            response.JoinedChannels,
            response.LastConnectedAt,
            response.LastDisconnectedAt,
            response.LastDisconnectReason,
            response.ReconnectAttempts,
            response.IsReconnecting
        );
    }

    public async Task<string?> GetStreamTitleAsync(CancellationToken cancellationToken = default)
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .GetStreamTitleAsync(new Empty(), cancellationToken: cancellationToken);
        return string.IsNullOrWhiteSpace(response.Title) ? null : response.Title;
    }

    public async Task<bool> ChangeStreamTitleAsync(
        string title,
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .ChangeStreamTitleAsync(
                new ProtoTwitch.ChangeStreamTitleRequest { Title = title },
                cancellationToken: cancellationToken
            );
        return response.Success;
    }

    public async Task<string?> GetStreamGameAsync(CancellationToken cancellationToken = default)
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .GetStreamGameAsync(new Empty(), cancellationToken: cancellationToken);
        return string.IsNullOrWhiteSpace(response.GameName) ? null : response.GameName;
    }

    public async Task<StreamGameChangeResult> ChangeStreamGameAsync(
        string gameName,
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .ChangeStreamGameAsync(
                new ProtoTwitch.ChangeStreamGameRequest { GameName = gameName },
                cancellationToken: cancellationToken
            );
        return new StreamGameChangeResult(
            response.Success,
            string.IsNullOrWhiteSpace(response.GameName) ? null : response.GameName,
            response.Candidates.ToArray(),
            response.Failed
        );
    }

    public async Task<bool> AddBlacklistedUserAsync(
        string input,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await clientFactory
                .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>(
                    "TwitchCore"
                )
                .AddBlacklistedUserAsync(
                    new ProtoTwitch.BlacklistUserRequest { Input = input },
                    cancellationToken: cancellationToken
                );
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            // Деградация: TwitchCore недоступен — считаем операцию не выполненной.
            return false;
        }
    }

    public async Task<bool> RemoveBlacklistedUserAsync(
        string input,
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .RemoveBlacklistedUserAsync(
                new ProtoTwitch.BlacklistUserRequest { Input = input },
                cancellationToken: cancellationToken
            );
        return response.Success;
    }

    public async Task<bool> ReconnectAsync(CancellationToken cancellationToken = default)
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .ReconnectAsync(new Empty(), cancellationToken: cancellationToken);
        return response.Success;
    }

    public async Task ExecuteAutoMessageAsync(CancellationToken cancellationToken = default)
    {
        await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .ExecuteAutoMessageAsync(new Empty(), cancellationToken: cancellationToken);
    }

    public async Task<string?> TestHelloVideoAsync(
        string name,
        string? color,
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .TestHelloVideoAsync(
                new ProtoTwitch.HelloVideoRequest { Name = name, Color = color ?? string.Empty },
                cancellationToken: cancellationToken
            );
        return response.Text;
    }

    public async Task CancelMiniGamesAsync(CancellationToken cancellationToken = default)
    {
        await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .CancelMiniGamesAsync(new Empty(), cancellationToken: cancellationToken);
    }

    public async Task<bool> TogglePuntoSwitcherAsync(CancellationToken cancellationToken = default)
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .TogglePuntoSwitcherAsync(new Empty(), cancellationToken: cancellationToken);
        return response.Success;
    }

    public async Task<string> GetEventSubSubscriptionsAsync(
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .GetEventSubSubscriptionsAsync(new Empty(), cancellationToken: cancellationToken);
        return response.Text;
    }

    public async Task<string> ResubscribeEventSubAsync(
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .ResubscribeEventSubAsync(new Empty(), cancellationToken: cancellationToken);
        return response.Text;
    }

    public async Task<bool> TimeoutUserAsync(
        string userId,
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .TimeoutUserAsync(
                new ProtoTwitch.TimeoutUserRequest { UserId = userId },
                cancellationToken: cancellationToken
            );
        return response.Success;
    }

    public async Task<bool> NotifyMissingTwitchTokenAsync(
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .NotifyMissingTwitchTokenAsync(new Empty(), cancellationToken: cancellationToken);
        return response.Success;
    }

    public async Task<bool> JoinChannelAndSendAsync(
        string channel,
        string message,
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .JoinChannelAndSendAsync(
                new ProtoTwitch.JoinChannelAndSendRequest { Channel = channel, Message = message },
                cancellationToken: cancellationToken
            );
        return response.Success;
    }

    public async Task<IReadOnlyList<string>> GetSevenTvEmotesAsync(
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var response = await clientFactory
                .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>(
                    "TwitchCore"
                )
                .GetSevenTvEmotesAsync(new Empty(), cancellationToken: cancellationToken);
            return response.Names.ToList();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            // Деградация: список эмоутов недоступен — возвращаем пустой набор.
            return Array.Empty<string>();
        }
    }

    public async Task<IReadOnlyList<EmoteCatalogItemDto>> GetEmoteCatalogAsync(
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .GetEmoteCatalogAsync(new Empty(), cancellationToken: cancellationToken);

        return response
            .Entries.Select(entry => new EmoteCatalogItemDto
            {
                Provider = entry.Provider,
                Scope = entry.Scope,
                EmoteId = entry.EmoteId,
                Name = entry.Name,
            })
            .ToList();
    }

    public async Task<UserRefundResult> RefundUserPendingRedemptionsAsync(
        string userId,
        string? reason,
        CancellationToken cancellationToken = default
    )
    {
        var response = await clientFactory
            .CreateClient<ProtoTwitch.TwitchControlService.TwitchControlServiceClient>("TwitchCore")
            .RefundUserPendingRedemptionsAsync(
                new ProtoTwitch.UserRefundRequest
                {
                    UserId = userId,
                    Reason = reason ?? string.Empty,
                },
                cancellationToken: cancellationToken
            );

        return new UserRefundResult(
            response.Success,
            response.RefundedCount,
            response.RefundedPoints
        );
    }

    private static DomainTwitch.LeaderboardEntry ToModel(ProtoTwitch.LeaderboardEntry proto) =>
        new(
            proto.TwitchId,
            string.IsNullOrWhiteSpace(proto.DisplayName) ? null : proto.DisplayName,
            proto.TotalWins,
            proto.RussianRouletteWins,
            proto.TriviaWins
        );
}
