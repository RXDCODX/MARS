using System.Drawing;
using Grpc.Core;
using MARS.Alerts.Application.TwitchRewards.Handlers;
using MARS.Alerts.Application.TwitchRewards.Routing;
using MARS.Alerts.Application.TwitchRewards.Services;
using MARS.Alerts.Application.TwitchRewards.Services.Validation;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Contracts;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MARS.Alerts.Application.TwitchRewards._6_RussianRoulette;

/// <summary>
/// Обработчик reward-события <c>RewardRussianRoulette</c>.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class RussianRouletteHandler(
    ILogger<RussianRouletteHandler> logger,
    IMarsGrpcClient grpcClient,
    ITwitchEventValidationService validator,
    IHostApplicationLifetime lifetime,
    IRewardEventManager rewardEventManager
) : RewardHandlerBase
{
    private readonly Lock _stateLock = new();
    private bool _isGameRunning;
    private readonly List<string> _players = [];
    private readonly Dictionary<string, string> _playerNames = [];

    public override int RewardCost { get; } = 6;
    public override string AlertDisplayName { get; set; } = "🔫 Русская рулетка";
    public override string AlertDescription { get; set; } =
        "🎰 Есть вариант игр на 1 игрока, на 2 игров и на множество до 8";
    public override Color Color { get; set; } = Color.FromArgb(247, 0, 255);
    public override int Cost { get; init; } = 6;

    private Task HandleChatAsync(ChatEventMessageEvent message, CancellationToken ct)
    {
        lock (_stateLock)
        {
            if (!_isGameRunning)
            {
                return Task.CompletedTask;
            }

            if (
                message.Message.Trim().Equals("участвовать", StringComparison.OrdinalIgnoreCase)
                || message.Message.Trim().Equals("join", StringComparison.OrdinalIgnoreCase)
            )
            {
                if (!_players.Contains(message.UserId))
                {
                    _players.Add(message.UserId);
                    _playerNames[message.UserId] = message.DisplayName ?? message.UserName;
                }
            }
        }

        return Task.CompletedTask;
    }

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        SubscribeOnStart(
            lifetime,
            rewardEventManager,
            onRedeem: ValidatedRedeem(validator, OnRewardRedeemedAsync, Cost, Activation),
            onChat: HandleChatAsync
        );
        return Task.CompletedTask;
    }

    protected override async Task OnRewardRedeemedAsync(
        RewardRedeemedEvent rewardEvent,
        CancellationToken ct
    )
    {
        lock (_stateLock)
        {
            if (_isGameRunning)
            {
                return;
            }

            _isGameRunning = true;
            _players.Clear();
            _playerNames.Clear();
        }

        await grpcClient.Twitch.SendChatMessageAsync(
            new MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest
            {
                Message = "🔫 Русская рулетка запущена! Пишите «участвовать» в течение 30 секунд.",
            },
            ct
        );

        await Task.Delay(TimeSpan.FromSeconds(30), ct);

        List<string> players;
        lock (_stateLock)
        {
            players = [.. _players];
        }

        if (players.Count == 0)
        {
            lock (_stateLock)
            {
                _isGameRunning = false;
            }
            await grpcClient.Twitch.SendChatMessageAsync(
                new MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest
                {
                    Message = "Никто не вступил. Игра отменена.",
                },
                ct
            );
            return;
        }

        if (players.Count == 1)
        {
            var solo = players[0];
            await grpcClient.Twitch.SendChatMessageAsync(
                new MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest
                {
                    Message =
                        $"Только один игрок: {_playerNames[solo]}. Обратный отсчёт: 3... 2... 1...",
                },
                ct
            );
            await Task.Delay(TimeSpan.FromSeconds(3), ct);
            await grpcClient.Twitch.SendChatMessageAsync(
                new MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest
                {
                    Message = $"💥 {_playerNames[solo]} выбыл! (таймаут 1 мин)",
                },
                ct
            );
            await grpcClient.Twitch.TimeoutUserAsync(solo, ct);

            lock (_stateLock)
            {
                _isGameRunning = false;
            }
            return;
        }

        var alive = new List<string>(players);
        while (alive.Count > 1)
        {
            await Task.Delay(TimeSpan.FromSeconds(2), ct);
            var loserIndex = Random.Shared.Next(alive.Count);
            var loser = alive[loserIndex];

            string? waifuName = null;
            try
            {
                waifuName = await grpcClient.WaifuGacha.GetWaifuNameForUserAsync(loser, ct);
            }
            catch (RpcException ex)
            {
                logger.LogDebug(
                    ex,
                    "RussianRoulette: не удалось получить супруга для {UserId}",
                    loser
                );
                waifuName = null;
            }
            if (waifuName is not null && Random.Shared.NextDouble() < 0.4)
            {
                await grpcClient.Twitch.SendChatMessageAsync(
                    new MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest
                    {
                        Message = $"💖 {_playerNames[loser]}, твой супруг {waifuName} спас тебя!",
                    },
                    ct
                );
                continue;
            }

            alive.RemoveAt(loserIndex);
            await grpcClient.Twitch.SendChatMessageAsync(
                new MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest
                {
                    Message = $"💥 {_playerNames[loser]} выбыл!",
                },
                ct
            );
        }

        var winner = alive[0];
        await grpcClient.Twitch.SendChatMessageAsync(
            new MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest
            {
                Message = $"🏆 Победитель: {_playerNames[winner]}!",
            },
            ct
        );

        try
        {
            await grpcClient.Twitch.RecordMiniGameResultAsync(
                "russian_roulette",
                winner,
                _playerNames[winner],
                false,
                ct
            );
        }
        catch (RpcException ex)
        {
            // Запись результата не критична для завершения мини-игры.
            logger.LogWarning(
                ex,
                "RussianRoulette: не удалось записать результат для {Winner}",
                winner
            );
        }

        lock (_stateLock)
        {
            _isGameRunning = false;
        }

        logger.LogInformation("RussianRoulette finished, winner {Winner}", winner);
    }
}
