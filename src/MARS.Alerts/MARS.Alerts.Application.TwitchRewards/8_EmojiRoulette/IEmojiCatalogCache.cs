using MARS.Twitch.Models;

namespace MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;

/// <summary>
/// Каталог глобальных эмодзи Twitch для барабанов рулетки. Каталог меняется
/// редко, поэтому читается через кэш, а не напрямую из MARS.Twitch на каждый ход.
/// </summary>
public interface IEmojiCatalogCache
{
    /// <summary>
    /// Глобальные эмодзи Twitch. Пустой список означает, что каталог
    /// недоступен: ход отменяется с возвратом баллов.
    /// </summary>
    Task<IReadOnlyList<EmoteCatalogItemDto>> GetCatalogAsync(
        CancellationToken cancellationToken = default
    );
}
