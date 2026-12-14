using MARS.Telegram.Application.Models;

namespace MARS.Telegram.Application.Services;

/// <summary>
/// Каталог чатов, известных боту: каналы и группы, которые панель предлагает
/// привязать к правилу замены ссылок.
/// </summary>
public interface ITelegramChatCatalog
{
    /// <summary>
    /// Чаты без пользователей, по названию. Идентификатор — в форме Bot API:
    /// именно с ним правило сравнивает чат сообщения.
    /// </summary>
    Task<IReadOnlyList<TelegramLinkRuleChatOptionDto>> GetChatsAsync(
        CancellationToken cancellationToken = default
    );
}
