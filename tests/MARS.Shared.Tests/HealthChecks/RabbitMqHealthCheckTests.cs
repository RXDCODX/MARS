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
    public async Task CheckHealthAsyncReturnsUnhealthyWhenConnectionCreationThrows()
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
    public async Task CheckHealthAsyncReturnsUnhealthyWhenTcpProbeThrows()
    {
        var exception = new InvalidOperationException("connection refused");
        var connectionCreated = false;
        var healthCheck = new RabbitMqHealthCheck(
            new RabbitMqOptions(),
            (_, _) => Task.FromException(exception),
            (_, _, _) =>
            {
                connectionCreated = true;
                return Task.FromResult(CreateConnection(open: true).Object);
            }
        );

        var result = await healthCheck.CheckHealthAsync(
            Context(healthCheck),
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.Equal("RabbitMQ недоступен: connection refused", result.Description);
        Assert.Same(exception, result.Exception);
        Assert.False(connectionCreated);
    }

    [Fact]
    public async Task CheckHealthAsyncDisposesConnectionWhenChannelCreationFails()
    {
        var exception = new InvalidOperationException("channel failed");
        var connection = CreateConnection(open: true);
        connection
            .Setup(c =>
                c.CreateChannelAsync(
                    It.IsAny<CreateChannelOptions?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(exception);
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
        Assert.Equal("RabbitMQ недоступен: channel failed", result.Description);
        Assert.Same(exception, result.Exception);
        connection.Verify(c => c.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task CheckHealthAsyncRecreatesClosedConnection()
    {
        var firstOpen = true;
        var secondOpen = false;
        var first = CreateConnection(() => firstOpen);
        // Сбой освобождения не должен мешать пересозданию.
        first
            .Setup(c => c.DisposeAsync())
            .Returns(() =>
                ValueTask.FromException(new InvalidOperationException("dispose failed"))
            );
        var second = CreateConnection(() => secondOpen);
        var created = 0;
        var healthCheck = new RabbitMqHealthCheck(
            new RabbitMqOptions(),
            (_, _) => Task.CompletedTask,
            (_, _, _) =>
            {
                created++;
                return Task.FromResult(created == 1 ? first.Object : second.Object);
            }
        );
        var cancellationToken = TestContext.Current.CancellationToken;

        var initial = await healthCheck.CheckHealthAsync(Context(healthCheck), cancellationToken);
        firstOpen = false;
        var recreatedClosed = await healthCheck.CheckHealthAsync(
            Context(healthCheck),
            cancellationToken
        );
        secondOpen = true;
        var recreatedOpen = await healthCheck.CheckHealthAsync(
            Context(healthCheck),
            cancellationToken
        );

        Assert.Equal(HealthStatus.Healthy, initial.Status);
        Assert.Equal(HealthStatus.Unhealthy, recreatedClosed.Status);
        Assert.Equal("Соединение или канал RabbitMQ закрыты", recreatedClosed.Description);
        Assert.Equal(HealthStatus.Healthy, recreatedOpen.Status);
        Assert.Equal(2, created);
        first.Verify(c => c.DisposeAsync(), Times.Once);
    }

    [Fact]
    public async Task CheckHealthAsyncRecreatesConnectionWhenOnlyChannelIsClosed()
    {
        var channelOpen = true;
        var secondOpen = false;
        var first = CreateConnection(() => true, () => channelOpen);
        var second = CreateConnection(() => secondOpen);
        var created = 0;
        var healthCheck = new RabbitMqHealthCheck(
            new RabbitMqOptions(),
            (_, _) => Task.CompletedTask,
            (_, _, _) =>
            {
                created++;
                return Task.FromResult(created == 1 ? first.Object : second.Object);
            }
        );
        var cancellationToken = TestContext.Current.CancellationToken;

        var initial = await healthCheck.CheckHealthAsync(Context(healthCheck), cancellationToken);
        channelOpen = false;
        var recreatedClosed = await healthCheck.CheckHealthAsync(
            Context(healthCheck),
            cancellationToken
        );
        secondOpen = true;
        var recreatedOpen = await healthCheck.CheckHealthAsync(
            Context(healthCheck),
            cancellationToken
        );

        Assert.Equal(HealthStatus.Healthy, initial.Status);
        Assert.Equal(HealthStatus.Unhealthy, recreatedClosed.Status);
        Assert.Equal("Соединение или канал RabbitMQ закрыты", recreatedClosed.Description);
        Assert.Equal(HealthStatus.Healthy, recreatedOpen.Status);
        Assert.Equal(2, created);
        first.Verify(c => c.DisposeAsync(), Times.Once);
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

    private static Mock<IConnection> CreateConnection(Func<bool> open) =>
        CreateConnection(open, open);

    private static Mock<IConnection> CreateConnection(
        Func<bool> connectionOpen,
        Func<bool> channelOpen
    )
    {
        var channel = new Mock<IChannel>();
        channel.SetupGet(c => c.IsOpen).Returns(channelOpen);

        var connection = new Mock<IConnection>();
        connection.SetupGet(c => c.IsOpen).Returns(connectionOpen);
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
