using System.Diagnostics.CodeAnalysis;
using MARS.Shared.Contracts.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace MARS.Telegram.Infrastructure.MTProto.PyroAlerts;

/// <summary>Публикует <see cref="PyroAlertRequested"/> в типизированную шину.</summary>
/// <remarks>
/// Шина резолвится при публикации, а не в конструкторе: без
/// <c>RabbitMq:Host</c> Wolverine не регистрируется вовсе, и сервис должен
/// подниматься без неё, а не падать на сборке контейнера.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class PyroAlertPublisher(
    IServiceProvider serviceProvider,
    ILogger<PyroAlertPublisher> logger
) : IPyroAlertPublisher
{
    public async Task PublishAsync(
        PyroAlertRequested alert,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var messageBus = serviceProvider.GetService<IMessageBus>();
        if (messageBus is null)
        {
            logger.LogWarning("PyroAlerts: шина сообщений не настроена, алерт не отправлен");
            return;
        }

        await messageBus.PublishAsync(alert);
    }
}
