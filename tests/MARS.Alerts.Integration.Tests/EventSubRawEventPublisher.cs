using System.Globalization;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace MARS.Alerts.Integration.Tests;

/// <summary>
/// Издатель сырого EventSub-кадра для сквозных тестов. Публикует событие тем же
/// Wolverine-конвейером, что и <c>MARS.Twitch</c>, поэтому формат конверта
/// RabbitMQ и имя exchange не дублируются руками.
/// </summary>
internal sealed class EventSubRawEventPublisher : IAsyncDisposable
{
    private readonly WebApplication _application;

    private EventSubRawEventPublisher(WebApplication application)
    {
        _application = application;
    }

    public static async Task<EventSubRawEventPublisher> StartAsync(
        string host,
        int port,
        string userName,
        string password,
        CancellationToken cancellationToken
    )
    {
        var builder = WebApplication.CreateBuilder();
        // Тестовому издателю не нужен внешний порт: иначе launch-профиль или
        // занятый порт среды роняет старт до публикации.
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["RabbitMq:Host"] = host,
                ["RabbitMq:Port"] = port.ToString(CultureInfo.InvariantCulture),
                ["RabbitMq:UserName"] = userName,
                ["RabbitMq:Password"] = password,
                ["RabbitMq:VirtualHost"] = "/",
            }
        );

        // Контракты — только для обнаружения exchange'ей, слушателей в процессе нет.
        builder.AddMarsWolverine("e2e-eventsub-trigger", typeof(EventSubRawEvent).Assembly);

        var application = builder.Build();
        await application.StartAsync(cancellationToken);
        return new EventSubRawEventPublisher(application);
    }

    public async Task PublishAsync(EventSubRawEvent message, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var bus = _application.Services.GetRequiredService<IMessageBus>();
        await bus.PublishAsync(message);
    }

    public async ValueTask DisposeAsync()
    {
        await _application.StopAsync();
        await _application.DisposeAsync();
    }
}
