using MARS.Admin.Api.Contracts;
using MARS.Admin.Api.Controllers;
using MARS.Admin.Domain.Entities;
using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.Shared.Kernel.Observability;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;

namespace MARS.Admin.Tests.Controllers;

/// <summary>
/// Отмена запроса клиентом (перезагрузка OBS-оверлея, уход со страницы) раньше
/// попадала в журнал как Error на каждой ручке RootState.
/// </summary>
public class RootStateControllerCancellationTests
{
    [Fact]
    public async Task GetKeyClientCancellationIsNotLoggedAsError()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var logger = new RecordingLogger<RootStateController>();
        var controller = new RootStateController(
            new ThrowingDbContextFactory(cts.Token),
            Mock.Of<IBusinessActivityLogger>(),
            logger
        );

        var result = await controller.GetKey("SoundRequestOverlayVariant", cts.Token);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var payload = Assert.IsType<AdminOperationResult<RootState?>>(ok.Value);
        Assert.False(payload.Success);
        Assert.DoesNotContain(logger.Entries, entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task GetAllKeysClientCancellationIsNotLoggedAsError()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var logger = new RecordingLogger<RootStateController>();
        var controller = new RootStateController(
            new ThrowingDbContextFactory(cts.Token),
            Mock.Of<IBusinessActivityLogger>(),
            logger
        );

        var result = await controller.GetAllKeys(cts.Token);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var payload = Assert.IsType<AdminOperationResult<List<RootState>>>(ok.Value);
        Assert.False(payload.Success);
        Assert.DoesNotContain(logger.Entries, entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task WriteEndpointsClientCancellationIsNotLoggedAsError()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var logger = new RecordingLogger<RootStateController>();
        var controller = new RootStateController(
            new ThrowingDbContextFactory(cts.Token),
            Mock.Of<IBusinessActivityLogger>(),
            logger
        );

        await controller.UpsertKey(new RootState { Name = "Key" }, cts.Token);
        await controller.UpdateValue("Key", new UpdateValueRequest { Value = "v" }, cts.Token);
        await controller.DeleteKey("Key", cts.Token);

        Assert.DoesNotContain(logger.Entries, entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task NonClientCancellationIsStillLoggedAsError()
    {
        var token = new CancellationTokenSource().Token;
        var logger = new RecordingLogger<RootStateController>();
        var controller = new RootStateController(
            new ThrowingDbContextFactory(token),
            Mock.Of<IBusinessActivityLogger>(),
            logger
        );

        await controller.GetKey("Key", token);

        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Error);
    }

    private sealed class ThrowingDbContextFactory(CancellationToken token)
        : IDbContextFactory<AdminDbContext>
    {
        public AdminDbContext CreateDbContext() => throw new OperationCanceledException(token);

        public ValueTask<AdminDbContext> CreateDbContextAsync(
            CancellationToken cancellationToken = default
        ) => ValueTask.FromException<AdminDbContext>(new OperationCanceledException(token));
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
