using MARS.Platform.Infrastructure.Hosting.HealthChecks;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Moq;
using RabbitMQ.Client;

namespace MARS.Shared.Tests.HealthChecks;

public sealed class RabbitMqHealthCheckTests
{
    [Fact]
    public async Task CheckHealthAsyncReturnsHealthyWhenBrokerIsAvailable()
    {
        var options = new RabbitMqOptions();
        var connection = CreateConnection(open: true);
        string? clientName = null;
        var healthCheck = new RabbitMqHealthCheck(
            options,
            (actualOptions, _) =>
            {
                Assert.Same(options, actualOptions);
                return Task.CompletedTask;
            },
            (actualOptions, actualClientName, _) =>
            {
                Assert.Same(options, actualOptions);
                clientName = actualClientName;
                return Task.FromResult(connection.Object);
            }
        );

        var result = await healthCheck.CheckHealthAsync(
            Context(healthCheck),
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.Equal("RabbitMQ доступен", result.Description);
        Assert.Null(result.Exception);
        Assert.Equal("mars-healthcheck-rabbitmq", clientName);
    }

    [Fact]
    public async Task CheckHealthAsyncReturnsUnhealthyWhenBrokerIsClosed()
    {
        var connection = CreateConnection(open: false);
        var healthCheck = new RabbitMqHealthCheck(
            new RabbitMqOptions(),
            (_, _) => Task.CompletedTask,
            (_, _, _) => Task.FromResult(connection.Object)
        );

        var result = await healthCheck.CheckHealthAsync(
            Context(healthCheck),
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.Equal("Соединение или канал RabbitMQ закрыты", result.Description);
        Assert.Null(result.Exception);
    }

    [Fact]
    public async Task CheckHealthAsyncReturnsUnhealthyWhenProbeThrows()
    {
        var exception = new InvalidOperationException("connection refused");
        var healthCheck = new RabbitMqHealthCheck(
            new RabbitMqOptions(),
            (_, _) => Task.CompletedTask,
            (_, _, _) => Task.FromException<IConnection>(exception)
        );

        var result = await healthCheck.CheckHealthAsync(
            Context(healthCheck),
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.Equal("RabbitMQ недоступен: connection refused", result.Description);
        Assert.Same(exception, result.Exception);
    }

    [Fact]
    public async Task CheckHealthAsyncReusesConnectionAcrossCalls()
    {
        var isOpen = true;
        var connection = CreateConnection(open: () => isOpen);
        var created = 0;
        var healthCheck = new RabbitMqHealthCheck(
            new RabbitMqOptions(),
            (_, _) => Task.CompletedTask,
            (_, _, _) =>
            {
                created++;
                return Task.FromResult(connection.Object);
            }
        );
        var cancellationToken = TestContext.Current.CancellationToken;

        var healthy = await healthCheck.CheckHealthAsync(Context(healthCheck), cancellationToken);
        isOpen = false;
        var closed = await healthCheck.CheckHealthAsync(Context(healthCheck), cancellationToken);

        Assert.Equal(HealthStatus.Healthy, healthy.Status);
        Assert.Equal(HealthStatus.Unhealthy, closed.Status);
        Assert.Equal("Соединение или канал RabbitMQ закрыты", closed.Description);
        Assert.Equal(1, created);
    }

    [Fact]
    public async Task DefaultProbeReportsUnavailableBroker()
    {
        var options = new RabbitMqOptions { Host = "127.0.0.1", Port = 1 };
        var healthCheck = new RabbitMqHealthCheck(options);

        var result = await healthCheck.CheckHealthAsync(
            Context(healthCheck),
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.StartsWith("RabbitMQ недоступен:", result.Description);
        Assert.NotNull(result.Exception);
    }

    private static Mock<IConnection> CreateConnection(bool open) => CreateConnection(() => open);

    private static Mock<IConnection> CreateConnection(Func<bool> open)
    {
        var channel = new Mock<IChannel>();
        channel.SetupGet(c => c.IsOpen).Returns(open);

        var connection = new Mock<IConnection>();
        connection.SetupGet(c => c.IsOpen).Returns(open);
        connection
            .Setup(c =>
                c.CreateChannelAsync(
                    It.IsAny<CreateChannelOptions?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(channel.Object);
        return connection;
    }

    private static HealthCheckContext Context(IHealthCheck healthCheck) =>
        new()
        {
            Registration = new HealthCheckRegistration(
                "rabbitmq",
                healthCheck,
                HealthStatus.Unhealthy,
                Array.Empty<string>()
            ),
        };
}
