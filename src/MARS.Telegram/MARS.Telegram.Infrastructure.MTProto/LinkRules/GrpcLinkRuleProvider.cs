using MARS.Platform.Infrastructure.Grpc;
using MARS.Telegram.Application.Services;
using Microsoft.Extensions.Logging;

namespace MARS.Telegram.Infrastructure.MTProto.LinkRules;

/// <summary>
/// Читает правила замены ссылок из MARS.Settings по gRPC и держит их 45 секунд.
/// </summary>
/// <remarks>
/// Панель настроек меняет правила редко, а сообщения идут потоком: без кэша
/// каждое сообщение было бы отдельным gRPC-вызовом. Сбой чтения не должен
/// выключать замену — используется последний успешный снимок, а если его ещё не
/// было, правило не применяется (пустой снимок).
/// </remarks>
public sealed class GrpcLinkRuleProvider(
    IMarsGrpcClient grpcClient,
    TimeProvider timeProvider,
    ILogger<GrpcLinkRuleProvider> logger
) : ILinkRuleProvider
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(45);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private CachedRules? _cached;

    public async Task<LinkRulesView> GetAsync(CancellationToken cancellationToken = default)
    {
        var cached = Volatile.Read(ref _cached);
        if (cached is not null && cached.ExpiresAt > timeProvider.GetUtcNow())
        {
            return cached.View;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var now = timeProvider.GetUtcNow();
            cached = Volatile.Read(ref _cached);
            if (cached is not null && cached.ExpiresAt > now)
            {
                return cached.View;
            }

            try
            {
                var snapshot = await grpcClient.Settings.GetLinkRulesAsync(cancellationToken);
                var view = new LinkRulesView(snapshot.MasterEnabled, snapshot.Rules);
                Volatile.Write(ref _cached, new CachedRules(view, now + CacheTtl));
                return view;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "Не удалось прочитать правила замены ссылок; используется прошлый снимок"
                );

                if (cached is not null)
                {
                    // Отодвигаем повтор: иначе при упавшем Settings каждое
                    // сообщение снова ждало бы gRPC-таймаут.
                    Volatile.Write(ref _cached, cached with { ExpiresAt = now + CacheTtl });
                    return cached.View;
                }

                return new LinkRulesView(false, []);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private sealed record CachedRules(LinkRulesView View, DateTimeOffset ExpiresAt);
}
