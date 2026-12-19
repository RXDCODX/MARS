using MARS.TestKit.Hosting;
using MARS.TestKit.Postgres;
using MARS.TestKit.RabbitMq;

namespace MARS.TestKit.Hosting;

/// <summary>
/// Полный набор внешних зависимостей интеграционного теста host-сервиса:
/// PostgreSQL (если у сервиса есть БД), RabbitMQ (если сервис использует
/// Wolverine) и сам процесс хоста на loopback-порту. Ничего не читает из .env.
/// </summary>
public sealed class ServiceHostScenario : IAsyncDisposable
{
    private readonly RabbitMqContainerScope? _rabbitMq;
    private readonly string? _databaseName;

    private ServiceHostScenario(
        HostProcess host,
        RabbitMqContainerScope? rabbitMq,
        string? databaseName,
        string? connectionString
    )
    {
        Host = host;
        _rabbitMq = rabbitMq;
        _databaseName = databaseName;
        ConnectionString = connectionString;
    }

    public HostProcess Host { get; }

    public Uri BaseAddress => Host.BaseAddress;

    public Uri GrpcBaseAddress => Host.GrpcBaseAddress;

    /// <summary>Строка подключения к базе сценария (если используется БД).</summary>
    public string? ConnectionString { get; }

    public static async Task<ServiceHostScenario> StartAsync(
        string relativeHostProject,
        bool usesDatabase,
        string? connectionName,
        bool usesRabbitMq,
        IReadOnlyList<string>? extraArguments = null,
        CancellationToken cancellationToken = default
    )
    {
        var arguments = new List<string>(extraArguments ?? []);
        RabbitMqContainerScope? rabbitMq = null;
        string? databaseName = null;
        string? connectionString = null;

        try
        {
            if (usesDatabase)
            {
                if (string.IsNullOrWhiteSpace(connectionName))
                {
                    throw new ArgumentException(
                        "connectionName is required when usesDatabase is true.",
                        nameof(connectionName)
                    );
                }

                databaseName =
                    "mars_test_"
                    + connectionName.ToLowerInvariant()
                    + "_"
                    + Guid.NewGuid().ToString("N");
                var createdConnectionString = await MarsPostgres.CreateDatabaseAsync(
                    databaseName,
                    cancellationToken
                );
                connectionString = createdConnectionString;
                arguments.Add($"--ConnectionStrings:{connectionName}={connectionString}");
            }

            if (usesRabbitMq)
            {
                rabbitMq = await RabbitMqContainerScope.StartAsync(cancellationToken);
                arguments.Add($"--RabbitMq:Host={rabbitMq.Host}");
                arguments.Add($"--RabbitMq:Port={rabbitMq.Port}");
                arguments.Add($"--RabbitMq:UserName={rabbitMq.UserName}");
                arguments.Add($"--RabbitMq:Password={rabbitMq.Password}");
                arguments.Add("--RabbitMq:VirtualHost=/");
            }
            else if (
                !arguments.Any(argument =>
                    argument.StartsWith("--RabbitMq:Host=", StringComparison.Ordinal)
                )
            )
            {
                arguments.Add("--RabbitMq:Host=");
            }

            var host = await HostProcess.StartAsync(
                relativeHostProject,
                arguments,
                cancellationToken
            );
            return new ServiceHostScenario(host, rabbitMq, databaseName, connectionString);
        }
        catch
        {
            if (rabbitMq is not null)
            {
                await rabbitMq.DisposeAsync();
            }

            if (databaseName is not null)
            {
                await MarsPostgres.DropDatabaseAsync(databaseName, CancellationToken.None);
            }

            throw;
        }
    }

    public Task<bool> IsReadyAsync(CancellationToken cancellationToken = default) =>
        Host.IsReadyAsync(cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await Host.DisposeAsync();

        if (_rabbitMq is not null)
        {
            await _rabbitMq.DisposeAsync();
        }

        if (_databaseName is not null)
        {
            await MarsPostgres.DropDatabaseAsync(_databaseName, CancellationToken.None);
        }
    }
}
