using MARS.Discord.Application.Ports;
using MARS.Platform.Infrastructure.Grpc;

namespace MARS.Discord.Infrastructure.Services.LinkRules;

/// <summary>
/// Читает правила замены ссылок из MARS.Settings по gRPC и держит недолгий
/// снимок: сообщения приходят чаще, чем меняются правила, а недоступность
/// сервиса настроек не должна останавливать обработку чата.
/// </summary>
public sealed class GrpcLinkRuleProvider(
    IMarsGrpcClient client,
    TimeProvider timeProvider,
    ILogger<GrpcLinkRuleProvider> logger
) : ILinkRuleProvider
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(45);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private LinkRulesView? _cached;
    private DateTimeOffset _expiresAt;

    public async Task<LinkRulesView> GetAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var now = timeProvider.GetUtcNow();
            if (_cached is not null && now < _expiresAt)
            {
                return _cached;
            }

            _cached = await FetchAsync(cancellationToken);
            _expiresAt = timeProvider.GetUtcNow() + CacheLifetime;

            return _cached;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<LinkRulesView> FetchAsync(CancellationToken cancellationToken)
    {
        try
        {
            var snapshot = await client.Settings.GetLinkRulesAsync(cancellationToken);
            return new LinkRulesView(snapshot.MasterEnabled, snapshot.Rules);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // Последний удачный снимок лучше пустого: перебой gRPC не должен
            // выключать замену ссылок до следующего успешного ответа.
            logger.LogWarning(
                exception,
                "Не удалось получить правила замены ссылок из MARS.Settings"
            );
            return _cached ?? LinkRulesView.Empty;
        }
    }
}
