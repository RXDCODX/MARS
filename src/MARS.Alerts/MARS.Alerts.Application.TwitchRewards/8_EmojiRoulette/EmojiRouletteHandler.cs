using System.Drawing;
using MARS.Alerts.Application.TwitchRewards.Handlers;
using MARS.Alerts.Application.TwitchRewards.Routing;
using MARS.Alerts.Application.TwitchRewards.Services;
using MARS.Alerts.Application.TwitchRewards.Services.Validation;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using MARS.Twitch.Models;
using Microsoft.Extensions.Hosting;

namespace MARS.Alerts.Application.TwitchRewards._8_EmojiRoulette;

/// <summary>
/// Обработчик награды «🎰 Эмодзи-рулетка» и команды <c>rollkappa</c>:
/// ставит активацию в очередь, а разыгрывает её <see cref="EmojiRouletteQueue"/>.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class EmojiRouletteHandler(
    ILogger<EmojiRouletteHandler> logger,
    IMarsGrpcClient grpcClient,
    EmojiRouletteQueue queue,
    IEmojiCatalogCache catalogCache,
    ITwitchEventValidationService validator,
    IHostApplicationLifetime lifetime,
    IRewardEventManager rewardEventManager
) : RewardHandlerBase
{
    private const int ActivationCost = 8;

    public override string AlertDisplayName { get; set; } = "🎰 Эмодзи-рулетка";
    public override string AlertDescription { get; set; } =
        "Крути три эмодзи: 3 одинаковых — возврат активации (8 баллов), 3 каппы — возврат всех баллов, потраченных на награды канала!";
    public override Color Color { get; set; } = Color.FromArgb(247, 0, 255);
    public override int Cost { get; init; } = ActivationCost;

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        SubscribeOnStart(
            lifetime,
            rewardEventManager,
            onRedeem: ValidatedRedeem(validator, OnRewardRedeemedAsync, Cost, Activation)
        );
        return Task.CompletedTask;
    }

    public override Type? CommandPayloadType => typeof(EmojiRouletteAlertCommandPayload);

    public override async Task<string> InvokeFromCommandAsync(
        AlertCommandPayload payload,
        CancellationToken cancellationToken = default
    )
    {
        if (payload is not EmojiRouletteAlertCommandPayload roulettePayload)
        {
            return "Неверный тип параметров для эмодзи-рулетки.";
        }

        var twitchId = (roulettePayload.TwitchId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(twitchId))
        {
            var ensured = await grpcClient.Twitch.EnsureUserByLoginAsync(
                roulettePayload.Login,
                cancellationToken
            );
            twitchId = ensured?.TwitchId ?? string.Empty;
        }

        if (string.IsNullOrWhiteSpace(twitchId))
        {
            return "Не удалось определить Twitch ID пользователя.";
        }

        var catalog = await catalogCache.GetCatalogAsync(cancellationToken);
        if (catalog.Count == 0)
        {
            return "Каталог эмодзи недоступен, рулетка не запущена.";
        }

        var login = string.IsNullOrWhiteSpace(roulettePayload.Login)
            ? twitchId
            : roulettePayload.Login.Trim().TrimStart('@');

        var restUser = await grpcClient.Twitch.GetFullUserByIdAsync(twitchId, cancellationToken);
        var user = new TwitchUserDto
        {
            TwitchId = twitchId,
            UserLogin = restUser?.UserLogin ?? login,
            DisplayName = restUser?.DisplayName ?? login,
            ProfileImageUrl = restUser?.ProfileImageUrl,
            ChatColor = roulettePayload.Color ?? restUser?.ChatColor,
            IsModerator = restUser?.IsModerator ?? false,
            IsVip = restUser?.IsVip ?? false,
        };

        queue.EnqueueCommand(user);
        logger.LogInformation(
            "EmojiRoulette: команда для {TwitchId} поставлена в очередь",
            twitchId
        );
        return $"Эмодзи-рулетка для {user.DisplayName} поставлена в очередь.";
    }

    protected override async Task OnRewardRedeemedAsync(
        RewardRedeemedEvent rewardEvent,
        CancellationToken ct
    )
    {
        var user = rewardEvent.User;
        if (user is null)
        {
            return;
        }

        if (
            queue.TryEnqueueRedemption(
                user,
                rewardEvent.RewardId,
                rewardEvent.MessageId,
                rewardEvent.Cost
            )
        )
        {
            logger.LogInformation(
                "EmojiRoulette: погашение {UserName} поставлено в очередь",
                rewardEvent.UserName
            );
            return;
        }

        logger.LogInformation(
            "EmojiRoulette: повторная активация {UserName} проигнорирована",
            rewardEvent.UserName
        );
        await grpcClient.Twitch.SendChatMessageAsync(
            new MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest
            {
                Message =
                    $"@{rewardEvent.UserName}, у тебя уже есть эмодзи-рулетка в очереди или на экране!",
            },
            ct
        );
    }
}
