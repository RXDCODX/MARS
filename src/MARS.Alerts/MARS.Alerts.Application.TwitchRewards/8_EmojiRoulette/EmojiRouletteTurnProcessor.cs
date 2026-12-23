using Grpc.Core;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Twitch.Control;
using MARS.Twitch.Models;
using Microsoft.AspNetCore.SignalR;

namespace MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;

/// <summary>
/// Разыгрывает ход Эмодзи-рулетки и сообщает результат оверлею.
/// </summary>
/// <remarks>
/// Итог, барабаны и возвраты считаются в начале хода, когда активация дошла до
/// головы очереди: к этому моменту известны и кулдаун, и каталог эмодзи.
/// </remarks>
public sealed class EmojiRouletteTurnProcessor(
    IMarsGrpcClient grpcClient,
    IHubContext<AlertsHub, IAlertsHub> hubContext,
    IEmojiCatalogCache catalogCache,
    EmojiRouletteOutcomePicker outcomePicker,
    ILogger<EmojiRouletteTurnProcessor> logger,
    Random random
) : IEmojiRouletteTurnProcessor
{
    public async Task<bool> ProcessAsync(
        EmojiRouletteActivation activation,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(activation);

        var catalog = await catalogCache.GetCatalogAsync(cancellationToken);
        if (catalog.Count == 0)
        {
            await HandleUnavailableCatalogAsync(activation, cancellationToken);
            return false;
        }

        var outcome = outcomePicker.PickOutcome(random.Next(100));
        if (
            outcome == EmojiRouletteOutcome.Jackpot
            && !catalog.Any(item => outcomePicker.IsKappaFamily(item.Name))
        )
        {
            // Каталог без Kappa: барабаны показали бы промах, значит и итог промах.
            outcome = EmojiRouletteOutcome.Miss;
        }

        var slots = outcomePicker.PickSlots(outcome, catalog, random);
        var refundedPoints = 0;
        var refundedRedemptions = 0;

        switch (outcome)
        {
            case EmojiRouletteOutcome.SameEmoji:
                refundedPoints = await RefundActivationAsync(activation, cancellationToken);
                if (refundedPoints == 0 && !activation.IsCommand)
                {
                    await SendChatAsync(
                        $"@{DisplayName(activation)}, не удалось вернуть баллы за рулетку — Twitch не ответил.",
                        cancellationToken
                    );
                }

                break;
            case EmojiRouletteOutcome.Jackpot:
                (refundedPoints, refundedRedemptions) = await RefundUserAsync(
                    activation,
                    cancellationToken
                );
                break;
        }

        await hubContext.Clients.All.EmojiRoulette(
            new EmojiRouletteEvent
            {
                User = activation.User,
                Slots = slots,
                Outcome = outcome,
                RefundedPoints = refundedPoints,
                RefundedRedemptions = refundedRedemptions,
            }
        );

        logger.LogInformation(
            "EmojiRoulette: {UserId} прокрутил {Outcome}, возвращено {Points} баллов",
            activation.User.TwitchId,
            outcome,
            refundedPoints
        );

        return true;
    }

    public async Task RefundDroppedAsync(
        EmojiRouletteActivation activation,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(activation);

        if (activation.IsCommand)
        {
            return;
        }

        var refunded = await RefundActivationAsync(activation, cancellationToken);
        logger.LogWarning(
            "EmojiRoulette: снятая с очереди активация {UserId} обработана, возвращено {Points} баллов",
            activation.User.TwitchId,
            refunded
        );
    }

    private async Task HandleUnavailableCatalogAsync(
        EmojiRouletteActivation activation,
        CancellationToken cancellationToken
    )
    {
        if (activation.IsCommand)
        {
            logger.LogWarning(
                "EmojiRoulette: команда для {UserId} отменена, каталог эмодзи пуст",
                activation.User.TwitchId
            );
            return;
        }

        var refunded = await RefundActivationAsync(activation, cancellationToken);
        await SendChatAsync(
            refunded > 0
                ? $"@{DisplayName(activation)}, каталог эмодзи недоступен — баллы за рулетку возвращены."
                : $"@{DisplayName(activation)}, каталог эмодзи недоступен, и вернуть баллы не удалось.",
            cancellationToken
        );
    }

    /// <summary>
    /// Возврат текущего погашения. Возвращает фактически возвращённые баллы:
    /// у команды погашения нет, поэтому возвращать нечего.
    /// </summary>
    private async Task<int> RefundActivationAsync(
        EmojiRouletteActivation activation,
        CancellationToken cancellationToken
    )
    {
        var refunded = 0;

        if (
            !activation.IsCommand
            && !string.IsNullOrWhiteSpace(activation.RewardId)
            && !string.IsNullOrWhiteSpace(activation.MessageId)
        )
        {
            refunded = await RefundRewardWithRetryAsync(activation, cancellationToken)
                ? activation.Cost
                : 0;
        }

        return refunded;
    }

    private async Task<bool> RefundRewardWithRetryAsync(
        EmojiRouletteActivation activation,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                if (
                    await grpcClient.Twitch.RefundRewardAsync(
                        activation.RewardId!,
                        [activation.MessageId!],
                        "EmojiRoulette",
                        cancellationToken
                    )
                )
                {
                    return true;
                }
            }
            catch (RpcException ex)
            {
                logger.LogWarning(
                    ex,
                    "EmojiRoulette: возврат награды не удался, попытка {Attempt}",
                    attempt
                );
            }
        }

        logger.LogError(
            "EmojiRoulette: возврат награды {MessageId} не удался после повтора",
            activation.MessageId
        );
        return false;
    }

    /// <summary>
    /// Возврат всех ожидающих погашений зрителя. Попытки накапливаются: если
    /// первая вернула часть баллов, а вторая упала, оверлею и в чат уходит
    /// фактический частичный итог, а не ноль.
    /// </summary>
    private async Task<(int Points, int Redemptions)> RefundUserAsync(
        EmojiRouletteActivation activation,
        CancellationToken cancellationToken
    )
    {
        long points = 0;
        var redemptions = 0;
        var succeeded = false;

        for (var attempt = 1; attempt <= 2 && !succeeded; attempt++)
        {
            try
            {
                var response = await grpcClient.Twitch.RefundUserPendingRedemptionsAsync(
                    activation.User.TwitchId,
                    "EmojiRoulette jackpot",
                    cancellationToken
                );
                points += response.RefundedPoints;
                redemptions += response.RefundedCount;
                succeeded = response.Success;
            }
            catch (RpcException ex)
            {
                logger.LogWarning(
                    ex,
                    "EmojiRoulette: возврат погашений {UserId} не удался, попытка {Attempt}",
                    activation.User.TwitchId,
                    attempt
                );
            }
        }

        if (succeeded || points > 0 || redemptions > 0)
        {
            await SendChatAsync(
                $"@{DisplayName(activation)}, ДЖЕКПОТ! Эмодзи-рулетка вернула {points} баллов за {redemptions} погашений!",
                cancellationToken
            );
            return ((int)points, redemptions);
        }

        logger.LogError(
            "EmojiRoulette: возврат погашений {UserId} не удался после повтора",
            activation.User.TwitchId
        );
        await SendChatAsync(
            $"@{DisplayName(activation)}, джекпот есть, но вернуть баллы не удалось — Twitch не ответил.",
            cancellationToken
        );
        return (0, 0);
    }

    private async Task SendChatAsync(string message, CancellationToken cancellationToken)
    {
        try
        {
            await grpcClient.Twitch.SendChatMessageAsync(
                new TwitchChatSendRequest { Message = message },
                cancellationToken
            );
        }
        catch (RpcException ex)
        {
            logger.LogWarning(ex, "EmojiRoulette: сообщение в чат не отправлено");
        }
    }

    private static string DisplayName(EmojiRouletteActivation activation) =>
        string.IsNullOrWhiteSpace(activation.User.DisplayName)
            ? activation.User.UserLogin
            : activation.User.DisplayName;
}
