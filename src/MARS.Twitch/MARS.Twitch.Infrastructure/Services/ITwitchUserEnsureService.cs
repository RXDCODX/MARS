using MARS.Twitch.Domain.Entities;
using TwitchLib.Client.Events;
using TwitchLib.Client.Models;
using TwitchLib.EventSub.Core.EventArgs.Channel;

namespace MARS.Twitch.Infrastructure.Services;

public interface ITwitchUserEnsureService
{
    Task<TwitchUserEntity> EnsureUserExistsAsync(
        ChatMessage chatMessage,
        CancellationToken cancellationToken = default
    );

    Task<TwitchUserEntity> EnsureUserExistsAsync(
        OnMessageReceivedArgs args,
        CancellationToken cancellationToken = default
    );

    Task<TwitchUserEntity> EnsureUserExistsAsync(
        ChannelPointsCustomRewardRedemptionArgs args,
        CancellationToken cancellationToken = default
    );

    Task<TwitchUserEntity> EnsureUserExistsAsync(
        string twitchId,
        CancellationToken cancellationToken = default
    );

    Task<TwitchUserEntity> EnsureUserExistsAsync(
        TwitchUserEntity? twitchUser,
        CancellationToken cancellationToken = default
    );

    Task<TwitchUserEntity?> EnsureUserExistsByLoginAsync(
        string login,
        CancellationToken cancellationToken = default
    );
}
