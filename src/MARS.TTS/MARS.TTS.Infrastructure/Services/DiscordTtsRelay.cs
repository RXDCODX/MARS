using MARS.Platform.Infrastructure.Grpc;
using MARS.TTS.Application.Ports;

namespace MARS.TTS.Infrastructure.Services;

/// <summary>
/// Доставляет озвученную фразу в MARS.Discord по gRPC.
/// </summary>
/// <remarks>
/// Discord может быть недоступен или не иметь голосового канала: тогда релей
/// только пропускает фразу. Обычное воспроизведение TTS не должно зависеть от
/// состояния голосового канала, поэтому ошибки здесь не пробрасываются.
/// </remarks>
public sealed class DiscordTtsRelay(IMarsGrpcClient grpcClient, ILogger<DiscordTtsRelay> logger)
    : ITtsDiscordRelay
{
    /// <summary>
    /// Discord подтверждает только постановку в очередь, поэтому долгий ответ
    /// означает недоступный сервис, а не длинную фразу.
    /// </summary>
    private static readonly TimeSpan DeliveryTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Проба состояния идёт только при пустом хабе, но и тогда сообщения чата
    /// могут идти потоком: короткий кеш убирает лишние gRPC-вызовы.
    /// </summary>
    private static readonly TimeSpan StateQueryTimeout = TimeSpan.FromSeconds(2);

    private const long StateCacheMilliseconds = 2000;

    private readonly Lock _stateLock = new();
    private bool _isActive;
    private long? _stateCheckedAt;

    public async Task RelayAsync(
        byte[] wav,
        string text,
        CancellationToken cancellationToken = default
    )
    {
        if (wav.Length == 0)
        {
            return;
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(DeliveryTimeout);

            await grpcClient.Discord.PlaySpeechAsync(wav, text, timeout.Token);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Озвученная фраза не доставлена в Discord");
        }
    }

    public async Task<bool> IsActiveAsync(CancellationToken cancellationToken = default)
    {
        var now = Environment.TickCount64;

        lock (_stateLock)
        {
            if (_stateCheckedAt is long checkedAt && now - checkedAt < StateCacheMilliseconds)
            {
                return _isActive;
            }
        }

        var isActive = false;

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(StateQueryTimeout);

            isActive = await grpcClient.Discord.GetSpeechRoutingEnabledAsync(timeout.Token);
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Состояние голосового релея Discord недоступно");
        }

        lock (_stateLock)
        {
            _isActive = isActive;
            _stateCheckedAt = Environment.TickCount64;
        }

        return isActive;
    }
}
