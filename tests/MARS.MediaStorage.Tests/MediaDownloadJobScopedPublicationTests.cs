using System.Reflection;
using MARS.MediaStorage.Application.Downloads;
using MARS.MediaStorage.Infrastructure.Media.Downloads;
using MARS.Platform.Infrastructure.SoundCloud;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Contracts.Messaging;
using MARS.TestKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Wolverine;

namespace MARS.MediaStorage.Tests;

/// <summary>
/// Wolverine регистрирует <see cref="IMessageBus"/> как scoped. Процессор
/// задач скачивания — singleton, поэтому публикация обязана идти через
/// собственный scope: иначе в Development <c>ValidateScopes</c> бросает и
/// событие готовности теряется.
/// </summary>
public sealed class MediaDownloadJobScopedPublicationTests
{
    [Fact]
    public async Task PublishesCompletionFromSingletonWithValidatedScopes()
    {
        var events = new List<MediaDownloadJobCompletedEvent>();
        var bus = new Mock<IMessageBus>();
        bus.Setup(messageBus =>
                messageBus.PublishAsync(
                    It.IsAny<MediaDownloadJobCompletedEvent>(),
                    It.IsAny<DeliveryOptions>()
                )
            )
            .Callback<MediaDownloadJobCompletedEvent, DeliveryOptions?>(
                (message, _) => events.Add(message)
            );

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => bus.Object);

        await using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }
        );

        var processor = new MediaDownloadJobProcessor(
            new Mock<IMediaDownloadJobRepository>().Object,
            new Mock<IYouTubeApi>().Object,
            new Mock<ISoundCloudApi>().Object,
            new DirectHttpMediaSourceDownloader(
                new HttpClient(),
                NullLogger<DirectHttpMediaSourceDownloader>.Instance
            ),
            new TestHostEnvironment(),
            new ConfigurationBuilder().Build(),
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<MediaDownloadJobProcessor>.Instance
        );

        var job = new MediaDownloadJob
        {
            Id = Guid.NewGuid(),
            Status = MediaDownloadJobStatus.Completed,
            CompletedAtUtc = DateTimeOffset.UtcNow,
        };

        var publish = typeof(MediaDownloadJobProcessor).GetMethod(
            "PublishCompletedAsync",
            BindingFlags.Instance | BindingFlags.NonPublic
        )!;

        await (Task)publish.Invoke(processor, [job, TestContext.Current.CancellationToken])!;

        var completed = Assert.Single(events);
        Assert.Equal(job.Id, completed.JobId);
        Assert.True(completed.Succeeded);
    }
}
