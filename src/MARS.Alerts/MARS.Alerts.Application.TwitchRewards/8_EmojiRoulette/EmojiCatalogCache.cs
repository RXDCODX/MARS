using MARS.Platform.Infrastructure.Grpc;
using MARS.Twitch.Models;

namespace MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;

/// <summary>
/// Кэширует глобальный каталог эмодзи Twitch, который отдаёт MARS.Twitch.
/// </summary>
/// <remarks>
/// В каталоге MARS.Twitch собраны эмодзи разных провайдеров и областей, а
/// барабанам нужны только глобальные Twitch: эмодзи канала или другого
/// провайдера оверлей отрисовал бы не так.
/// </remarks>
public sealed class EmojiCatalogCache(
    IMarsGrpcClient grpcClient,
    TimeProvider timeProvider,
    ILogger<EmojiCatalogCache> logger
) : IEmojiCatalogCache
{
    private const string TwitchProvider = "twitch";
    private const string GlobalScope = "global";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

    private readonly Lock _lock = new();
    private IReadOnlyList<EmoteCatalogItemDto>? _cached;
    private DateTimeOffset _cachedAt;

    public async Task<IReadOnlyList<EmoteCatalogItemDto>> GetCatalogAsync(
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
        {
            if (_cached is not null && timeProvider.GetUtcNow() - _cachedAt < CacheDuration)
            {
                return _cached;
            }
        }

        try
        {
            var catalog = await grpcClient.Twitch.GetEmoteCatalogAsync(cancellationToken);
            IReadOnlyList<EmoteCatalogItemDto> global = catalog
                .Where(item =>
                    item.Provider.Equals(TwitchProvider, StringComparison.OrdinalIgnoreCase)
                    && item.Scope.Equals(GlobalScope, StringComparison.OrdinalIgnoreCase)
                )
                .ToList();

            lock (_lock)
            {
                // Пустой ответ не кэшируем: следующий ход должен попробовать снова.
                if (global.Count > 0)
                {
                    _cached = global;
                    _cachedAt = timeProvider.GetUtcNow();
                }
            }

            return global;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "EmojiRoulette: каталог эмодзи недоступен");
            return [];
        }
    }
}
