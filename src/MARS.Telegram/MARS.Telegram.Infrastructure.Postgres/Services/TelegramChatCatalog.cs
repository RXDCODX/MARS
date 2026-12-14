using System.Globalization;
using MARS.Telegram.Application.Models;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Domain.Entities;
using MARS.Telegram.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.Telegram.Infrastructure.Postgres.Services;

/// <summary>
/// Реестр пиров как каталог чатов для панели: каналы и группы без пользователей.
/// </summary>
/// <remarks>
/// Идентификатор отдаётся в том виде, в котором он лежит в реестре — в форме
/// Bot API. Это же значение правило сравнивает с чатом сообщения, поэтому
/// отдельного преобразования на границе не нужно.
/// </remarks>
public sealed class TelegramChatCatalog(IDbContextFactory<ChatDbContext> dbContextFactory)
    : ITelegramChatCatalog
{
    public async Task<IReadOnlyList<TelegramLinkRuleChatOptionDto>> GetChatsAsync(
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var peers = await db
            .TelegramPeers.AsNoTracking()
            .Where(peer => peer.PeerKind != (int)TelegramPeerKind.User)
            .OrderBy(peer => peer.Title)
            .Select(peer => new { peer.Id, peer.Title })
            .ToListAsync(cancellationToken);

        return peers
            .Select(peer =>
            {
                var id = peer.Id.ToString(CultureInfo.InvariantCulture);

                return new TelegramLinkRuleChatOptionDto(
                    id,
                    string.IsNullOrWhiteSpace(peer.Title) ? id : peer.Title
                );
            })
            .ToList();
    }
}
