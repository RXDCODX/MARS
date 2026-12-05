using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using TwitchLib.Client.Events;
using TwitchLib.Client.Models;
using TwitchLib.EventSub.Core.EventArgs.Channel;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Заглушка сервиса «обеспечить пользователя», которая действительно пишет в базу.
///
/// Настоящая нужна не для логики: фоловер ссылается на пользователя внешним
/// ключом, и без записи пользователя EF не отдаёт строку фоловера даже с
/// Include. То есть пустая заглушка делала бы тесты проверкой несуществующей
/// схемы.
/// </summary>
internal sealed class FakeUserEnsureService(IDbContextFactory<TwitchDbContext> factory)
    : ITwitchUserEnsureService
{
    public Task<MARS.Twitch.Domain.Entities.TwitchUserEntity> EnsureUserExistsAsync(
        ChatMessage chatMessage,
        CancellationToken cancellationToken = default
    ) =>
        EnsureAsync(
            MARS.Twitch.Domain.Entities.TwitchUserEntity.FromChatMessage(chatMessage),
            cancellationToken
        );

    public Task<MARS.Twitch.Domain.Entities.TwitchUserEntity> EnsureUserExistsAsync(
        OnMessageReceivedArgs args,
        CancellationToken cancellationToken = default
    ) =>
        EnsureAsync(
            MARS.Twitch.Domain.Entities.TwitchUserEntity.FromOnMessageReceivedArgs(args),
            cancellationToken
        );

    public Task<MARS.Twitch.Domain.Entities.TwitchUserEntity> EnsureUserExistsAsync(
        ChannelPointsCustomRewardRedemptionArgs args,
        CancellationToken cancellationToken = default
    ) =>
        EnsureAsync(
            MARS.Twitch.Domain.Entities.TwitchUserEntity.FromChannelPointsCustomRewardRedemptionArgs(
                args
            ),
            cancellationToken
        );

    public Task<MARS.Twitch.Domain.Entities.TwitchUserEntity> EnsureUserExistsAsync(
        string twitchId,
        CancellationToken cancellationToken = default
    ) => EnsureAsync(User(twitchId), cancellationToken);

    public Task<MARS.Twitch.Domain.Entities.TwitchUserEntity> EnsureUserExistsAsync(
        MARS.Twitch.Domain.Entities.TwitchUserEntity? TwitchUserEntity,
        CancellationToken cancellationToken = default
    ) => EnsureAsync(TwitchUserEntity, cancellationToken);

    public Task<MARS.Twitch.Domain.Entities.TwitchUserEntity?> EnsureUserExistsByLoginAsync(
        string login,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException("В этом тесте поиск по логину не используется");

    private async Task<MARS.Twitch.Domain.Entities.TwitchUserEntity> EnsureAsync(
        MARS.Twitch.Domain.Entities.TwitchUserEntity? TwitchUserEntity,
        CancellationToken cancellationToken
    )
    {
        if (TwitchUserEntity is null || string.IsNullOrWhiteSpace(TwitchUserEntity.TwitchId))
        {
            throw new ArgumentException("Пользователь не задан", nameof(TwitchUserEntity));
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var existing = await db.TwitchUsers.FirstOrDefaultAsync(
            user => user.TwitchId == TwitchUserEntity.TwitchId,
            cancellationToken
        );

        if (existing is not null)
        {
            return existing;
        }

        var created = new MARS.Twitch.Domain.Entities.TwitchUserEntity
        {
            TwitchId = TwitchUserEntity.TwitchId,
            UserLogin = TwitchUserEntity.UserLogin,
            DisplayName = TwitchUserEntity.DisplayName,
            ProfileImageUrl = TwitchUserEntity.ProfileImageUrl,
            ChatColor = TwitchUserEntity.ChatColor,
            IsModerator = TwitchUserEntity.IsModerator,
            IsVip = TwitchUserEntity.IsVip,
        };
        db.TwitchUsers.Add(created);
        await db.SaveChangesAsync(cancellationToken);

        return created;
    }

    private static MARS.Twitch.Domain.Entities.TwitchUserEntity User(string twitchId) =>
        new()
        {
            TwitchId = twitchId,
            UserLogin = "login",
            DisplayName = "Pyro",
        };
}
