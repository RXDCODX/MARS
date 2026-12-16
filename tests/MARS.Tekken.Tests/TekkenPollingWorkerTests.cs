using MARS.Shared.Kernel.Observability;
using MARS.Tekken.Application.Ports;
using MARS.Tekken.Application.Services;
using MARS.Tekken.Domain.Entities;
using MARS.Tekken.Infrastructure.Workers;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Tekken.Tests;

public sealed class TekkenPollingWorkerTests
{
    [Fact]
    public async Task Worker_StartsAndStopsCleanlyWithIdleTarget()
    {
        var settingsRead = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var repository = new Mock<ITekkenRepository>();
        repository
            .Setup(item => item.GetSettingsAsync(It.IsAny<CancellationToken>()))
            .Callback(() => settingsRead.TrySetResult())
            .ReturnsAsync(new TrackerSettings());
        repository
            .Setup(item => item.GetTargetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((TrackedTarget?)null);
        var service = new TekkenService(
            repository.Object,
            Mock.Of<ITekkenApiClient>(),
            Mock.Of<ISteamProfileClient>(),
            new TekkenPollSignal(),
            Mock.Of<IBusinessActivityLogger>(),
            TimeProvider.System,
            NullLogger<TekkenService>.Instance
        );
        var worker = new TekkenPollingWorker(
            service,
            repository.Object,
            new TekkenPollSignal(),
            NullLogger<TekkenPollingWorker>.Instance
        );

        await worker.StartAsync(TestContext.Current.CancellationToken);
        await settingsRead.Task.WaitAsync(
            TimeSpan.FromSeconds(30),
            TestContext.Current.CancellationToken
        );
        await worker.StopAsync(TestContext.Current.CancellationToken);

        repository.Verify(
            item => item.GetSettingsAsync(It.IsAny<CancellationToken>()),
            Times.AtLeastOnce()
        );
    }
}
