using MARS.Admin.Api.Contracts;
using MARS.Admin.Api.Controllers;
using MARS.Admin.Api.Services;
using MARS.Admin.Application.Services.Logging;
using MARS.Admin.Application.Services.ServiceManager;
using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.Shared.Constants.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

namespace MARS.Admin.Tests.Controllers;

/// <summary>
/// Отмена клиентом и таймаут Loki раньше попадали в журнал как Error, хотя
/// дашборд перезапрашивает активности каждые 30 с и штатно отменяет запросы.
/// Тесты фиксируют уровень лога и degraded-ответ для каждого случая.
/// </summary>
public class DashboardControllerActivityFailureTests
{
    [Fact]
    public async Task ClientCancellationIsNotLoggedAsError()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var logger = new RecordingLogger<DashboardController>();
        var controller = CreateController(
            new ThrowingLogQueryService(new OperationCanceledException(cts.Token)),
            logger
        );

        var result = await controller.GetActivities(cancellationToken: cts.Token);

        var payload = ReadPayload(result);
        Assert.False(payload.Success);
        Assert.Empty(payload.Data);
        Assert.DoesNotContain(logger.Entries, entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task LokiTimeoutIsLoggedAsWarningWithDegradedResult()
    {
        var logger = new RecordingLogger<DashboardController>();
        var controller = CreateController(
            new ThrowingLogQueryService(
                new LokiQueryTimeoutException(
                    "Превышено время ожидания ответа Loki.",
                    new TimeoutException()
                )
            ),
            logger
        );

        var result = await controller.GetActivities(
            cancellationToken: TestContext.Current.CancellationToken
        );

        var payload = ReadPayload(result);
        Assert.False(payload.Success);
        Assert.Empty(payload.Data);
        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.DoesNotContain(logger.Entries, entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task OtherFailureIsStillLoggedAsError()
    {
        var logger = new RecordingLogger<DashboardController>();
        var controller = CreateController(
            new ThrowingLogQueryService(new InvalidOperationException("Loki недоступен")),
            logger
        );

        var result = await controller.GetActivities(
            cancellationToken: TestContext.Current.CancellationToken
        );

        Assert.False(ReadPayload(result).Success);
        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task ActivityStatsClientCancellationIsNotLoggedAsError()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var logger = new RecordingLogger<DashboardController>();
        var controller = CreateController(
            new ThrowingLogQueryService(new OperationCanceledException(cts.Token)),
            logger
        );

        var result = await controller.GetActivityStats(cancellationToken: cts.Token);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var payload = Assert.IsType<AdminOperationResult<DashboardActivityStatsResponse>>(ok.Value);
        Assert.True(payload.Success);
        Assert.Equal(0, payload.Data.Total);
        Assert.DoesNotContain(logger.Entries, entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public void QueryTimeoutDefaultsToThirtySeconds()
    {
        Assert.Equal(TimeSpan.FromSeconds(30), new LokiOptions().ResolveQueryTimeout());
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(45, 45)]
    [InlineData(1000, 300)]
    public void QueryTimeoutIsClampedToSupportedRange(int configured, int expected)
    {
        var options = new LokiOptions { QueryTimeoutSeconds = configured };

        Assert.Equal(TimeSpan.FromSeconds(expected), options.ResolveQueryTimeout());
    }

    [Fact]
    public async Task NamedClientUsesConfiguredQueryTimeout()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["Loki:QueryTimeoutSeconds"] = "45" }
            )
            .Build();
        var services = new ServiceCollection();
        services.AddLokiLogQueryClient(configuration);
        await using var provider = services.BuildServiceProvider();

        var factory = provider.GetRequiredService<IHttpClientFactory>();
        using var client = factory.CreateClient(LokiOptionsConstants.HttpClientName);

        Assert.Equal(TimeSpan.FromSeconds(45), client.Timeout);
    }

    private static DashboardController CreateController(
        ILogQueryService logQueryService,
        ILogger<DashboardController> logger
    ) =>
        new(
            logQueryService,
            Mock.Of<IHttpClientFactory>(),
            Mock.Of<IDbContextFactory<AdminDbContext>>(),
            new ConfigurationBuilder().Build(),
            Mock.Of<IDashboardOverviewService>(),
            logger
        );

    private static AdminOperationResult<List<DashboardActivityDto>> ReadPayload(
        ActionResult<AdminOperationResult<List<DashboardActivityDto>>> result
    )
    {
        var ok = Assert.IsType<OkObjectResult>(result.Result);

        return Assert.IsType<AdminOperationResult<List<DashboardActivityDto>>>(ok.Value);
    }

    private sealed class ThrowingLogQueryService(Exception exception) : ILogQueryService
    {
        public Task<IReadOnlyList<ServiceLog>> QueryAsync(
            ServiceLogQuery query,
            CancellationToken cancellationToken = default
        ) => Task.FromException<IReadOnlyList<ServiceLog>>(exception);
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Entries.Add((logLevel, exception));
    }
}
