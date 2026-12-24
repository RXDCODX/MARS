using System.Net.Sockets;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using RabbitMQ.Client;

namespace MARS.Platform.Infrastructure.Hosting.HealthChecks;

/// <summary>
/// Проверка доступности брокера RabbitMQ: подключается с теми же учётными данными,
/// что и реальные продюсеры/потребители, и открывает канал.
/// Без этого healthcheck-а compose помечал сервис healthy при недоступном брокере,
/// хотя AMQP-обмен не работал.
/// Соединение и канал переиспользуются между вызовами, чтобы дашборд не плодил
/// новые AMQP-подключения на каждый опрос <c>/health</c>.
/// </summary>
public sealed class RabbitMqHealthCheck : IHealthCheck
{
    private const string ClientProvidedName = "mars-healthcheck-rabbitmq";
    private static readonly TimeSpan TcpProbeTimeout = TimeSpan.FromSeconds(5);

    private readonly RabbitMqOptions _options;
    private readonly Func<RabbitMqOptions, CancellationToken, Task> _tcpProbe;
    private readonly Func<
        RabbitMqOptions,
        string,
        CancellationToken,
        Task<IConnection>
    > _createConnection;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private IConnection? _connection;
    private IChannel? _channel;

    public RabbitMqHealthCheck(RabbitMqOptions options)
        : this(options, TcpProbeAsync, CreateConnectionAsync) { }

    internal RabbitMqHealthCheck(
        RabbitMqOptions options,
        Func<RabbitMqOptions, CancellationToken, Task> tcpProbe,
        Func<RabbitMqOptions, string, CancellationToken, Task<IConnection>> createConnection
    )
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(tcpProbe);
        ArgumentNullException.ThrowIfNull(createConnection);

        _options = options;
        _tcpProbe = tcpProbe;
        _createConnection = createConnection;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await _tcpProbe(_options, cancellationToken);

            var isHealthy = await CheckConnectionAsync(cancellationToken);

            return isHealthy
                ? HealthCheckResult.Healthy("RabbitMQ доступен")
                : HealthCheckResult.Unhealthy("Соединение или канал RabbitMQ закрыты");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy($"RabbitMQ недоступен: {ex.Message}", ex);
        }
    }

    private async Task<bool> CheckConnectionAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var connection = _connection;
            var channel = _channel;

            if (
                connection is not null
                && channel is not null
                && !(connection.IsOpen && channel.IsOpen)
            )
            {
                _connection = null;
                _channel = null;
                try
                {
                    await connection.DisposeAsync();
                }
                catch
                {
                    // Сбой освобождения не должен ронять проверку: мёртвое соединение уже сброшено.
                }

                connection = null;
                channel = null;
            }

            if (connection is null || channel is null)
            {
                connection = await _createConnection(
                    _options,
                    ClientProvidedName,
                    cancellationToken
                );

                try
                {
                    channel = await connection.CreateChannelAsync(
                        cancellationToken: cancellationToken
                    );
                }
                catch
                {
                    await connection.DisposeAsync();
                    throw;
                }

                _connection = connection;
                _channel = channel;
            }

            return connection.IsOpen && channel.IsOpen;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static async Task TcpProbeAsync(
        RabbitMqOptions options,
        CancellationToken cancellationToken
    )
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TcpProbeTimeout);
        using var client = new TcpClient();
        await client.ConnectAsync(options.Host, options.Port, timeout.Token);
    }

    private static async Task<IConnection> CreateConnectionAsync(
        RabbitMqOptions options,
        string clientProvidedName,
        CancellationToken cancellationToken
    )
    {
        var factory = RabbitMqConnectionFactory.Create(options, clientProvidedName);
        return await factory.CreateConnectionAsync(cancellationToken);
    }
}
