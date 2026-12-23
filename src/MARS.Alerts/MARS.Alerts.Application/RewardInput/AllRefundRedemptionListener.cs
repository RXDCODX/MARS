using Grpc.Core;
using MARS.Alerts.Application;
using MARS.Alerts.Application.RewardInput;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;
using Microsoft.Extensions.Logging;

namespace MARS.Alerts.Application.RewardInput;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class AllRefundRedemptionListener(
    AllRefundState state,
    IMarsGrpcClient grpcClient,
    ILogger<AllRefundRedemptionListener> logger
) : MarsEventListener<RewardRedeemedEvent>
{
    protected override async Task HandleCore(RewardRedeemedEvent message, CancellationToken ct)
    {
        if (message is null || !state.IsActive)
        {
            return;
        }

        if (message.RewardCode == "AllRefundHandler")
        {
            return;
        }

        if (
            string.IsNullOrWhiteSpace(message.RewardId)
            || string.IsNullOrWhiteSpace(message.MessageId)
        )
        {
            return;
        }

        try
        {
            await grpcClient.Twitch.RefundRewardAsync(
                message.RewardId,
                [message.MessageId],
                "AllRefund active window"
            );
        }
        catch (RpcException ex)
        {
            // Сервис недоступен — сохраняем поведение REST-клиента: false.
            logger.LogWarning(
                ex,
                "AllRefund: не удалось вернуть баллы за {RewardCode} ({MessageId})",
                message.RewardCode,
                message.MessageId
            );
        }

        logger.LogInformation(
            "AllRefund: queued refund for {RewardCode} redemption {MessageId}",
            message.RewardCode,
            message.MessageId
        );
    }
}
