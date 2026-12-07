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
}
