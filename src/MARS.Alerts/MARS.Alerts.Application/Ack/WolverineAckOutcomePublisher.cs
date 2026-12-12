using MARS.Alerts.Models.Overlay.Ack;
using MARS.Shared.Contracts.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace MARS.Alerts.Application.Ack;

/// <summary>
/// Публикует итог проигрывания через Wolverine.
/// </summary>
/// <remarks>
/// <see cref="IMessageBus"/> у Wolverine зарегистрирован как scoped, поэтому
/// синглтон-публикатор открывает собственный scope на каждую публикацию.
/// </remarks>
public sealed class WolverineAckOutcomePublisher(IServiceScopeFactory scopeFactory)
    : IAckOutcomePublisher
{
    public async Task PublishAsync(
        OverlayPlaybackReportedEvent outcome,
        CancellationToken cancellationToken = default
    )
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        await bus.PublishAsync(outcome);
    }
}
