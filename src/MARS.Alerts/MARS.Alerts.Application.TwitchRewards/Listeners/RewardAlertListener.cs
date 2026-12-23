using MARS.Alerts.Application.TwitchRewards;
using MARS.Alerts.Application.TwitchRewards.Handlers;
using MARS.Alerts.Application.TwitchRewards.Routing;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;

namespace MARS.Alerts.Application.TwitchRewards.Listeners;

/// <summary>
/// Wolverine listener погашений наград. Фактическую маршрутизацию и передачу
/// события наследникам <see cref="RewardHandlerBase"/> выполняет общий менеджер.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class RewardAlertListener(IRewardEventManager eventManager)
    : MarsEventListener<RewardRedeemedEvent>
{
    protected override Task HandleCore(RewardRedeemedEvent message, CancellationToken ct) =>
        eventManager.HandleRewardRedeemedAsync(message, ct);
}
