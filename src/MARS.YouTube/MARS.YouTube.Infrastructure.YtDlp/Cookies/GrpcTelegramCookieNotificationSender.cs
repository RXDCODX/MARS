using MARS.Platform.Infrastructure.Grpc;
using MARS.YouTube.Application.Ports;

namespace MARS.YouTube.Infrastructure.YtDlp.Cookies;

/// <summary>
/// Отправка уведомлений о cookies в Telegram через типизированный gRPC MARS.Telegram.
/// </summary>
public sealed class GrpcTelegramCookieNotificationSender(IMarsGrpcClient grpc)
    : ICookieNotificationSender
{
    public async Task<bool> SendAsync(
        IReadOnlyList<long> chatIds,
        string text,
        CancellationToken cancellationToken
    )
    {
        if (chatIds.Count == 0)
        {
            return false;
        }

        var delivered = true;

        foreach (var chatId in chatIds)
        {
            var sent = await grpc.Telegram.Messages.SendAsync(chatId, text, cancellationToken);
            delivered &= sent;
        }

        return delivered;
    }
}
