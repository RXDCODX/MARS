using MARS.MediaStorage.Application.Git;
using MARS.MediaStorage.Application.Storage;
using MARS.Shared.Kernel.Observability;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Moq;

namespace MARS.MediaStorage.Tests.Controllers;

public class MediaStorageControllerCancellationTests
{
    [Fact]
    public async Task List_RethrowsCancellationWithoutBoundaryErrorLog()
    {
        var storage = new Mock<IMediaStorageService>();
        storage
            .Setup(service => service.ListAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());
        var logger = new RecordingLogger();
        var controller = CreateController(storage.Object, logger);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            controller.List(false, cts.Token)
        );

        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task List_LogsOperationContextOnBoundaryError()
    {
        var storage = new Mock<IMediaStorageService>();
        storage
            .Setup(service => service.ListAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("storage broke"));
        var logger = new RecordingLogger();
        var controller = CreateController(storage.Object, logger);

        var action = await controller.List(false, TestContext.Current.CancellationToken);

        Assert.NotNull(action.Result);
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains("List", entry.Message, StringComparison.Ordinal);
    }

    private static MediaStorageController CreateController(
        IMediaStorageService storage,
        RecordingLogger logger
    ) =>
        new(
            storage,
            Mock.Of<IWebHostEnvironment>(),
            Mock.Of<IMediaGitService>(),
            Mock.Of<IBusinessActivityLogger>(),
            logger: logger
        );

    private sealed class RecordingLogger : ILogger<MediaStorageController>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Entries.Add((logLevel, formatter(state, exception)));
    }
}
