using Testcontainers.RabbitMq;

namespace MARS.TestKit.RabbitMq;

/// <summary>
/// Контейнер RabbitMQ для интеграционных тестов: поднимается лениво и удаляется
/// явно, чтобы тестовый прогон не зависел от уже запущенного compose-стенда.
/// </summary>
public sealed class RabbitMqContainerScope : IDisposable, IAsyncDisposable
{
    private static readonly TimeSpan DeleteTimeout = TimeSpan.FromSeconds(30);

    private readonly RabbitMqContainer _container;
    private int _disposed;

    private RabbitMqContainerScope(RabbitMqContainer container)
    {
        _container = container;
    }

    public string Host => _container.Hostname;

    public int Port => _container.GetMappedPublicPort(5672);

    public string UserName => "mars";

    public string Password => "mars";

    public static async Task<RabbitMqContainerScope> StartAsync(
        CancellationToken cancellationToken = default
    )
    {
        var container = new RabbitMqBuilder("rabbitmq:3-management")
            .WithUsername("mars")
            .WithPassword("mars")
            .Build();

        await container.StartAsync(cancellationToken);

        return new RabbitMqContainerScope(container);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            using var timeout = new CancellationTokenSource(DeleteTimeout);
            await _container.DisposeAsync().AsTask().WaitAsync(timeout.Token);
        }
    }

    public void Dispose()
    {
        DisposeAsync().AsTask().GetAwaiter().GetResult();
        GC.SuppressFinalize(this);
    }
}
