using MARS.Alerts.Infrastructure.Audio;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.SoundRequest;
using MARS.Platform.Infrastructure.Grpc.Tts;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Alerts.Integration.Tests;

public sealed class AudioControllerMuteTests
{
    [Fact]
    public async Task SoundMuteCoordinatorMutesAndUnmutesRealAudioController()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AudioControllerHostFixture.StartAsync(cancellationToken);
        var soundRequest = new Mock<ISoundRequestApi>();
        soundRequest
            .Setup(client => client.MuteAllAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        soundRequest
            .Setup(client => client.UnmuteAllAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var tts = new Mock<ITtsApi>();
        tts.Setup(client =>
                client.SetMuteStateAsync(
                    It.IsAny<bool>(),
                    It.IsAny<double>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(Task.CompletedTask);
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(client => client.SoundRequest).Returns(soundRequest.Object);
        grpc.SetupGet(client => client.Tts).Returns(tts.Object);

        var coordinator = new SoundMuteCoordinator(
            host.CreateClient(),
            grpc.Object,
            NullLogger<SoundMuteCoordinator>.Instance
        );

        await coordinator.MuteAsync(["obs64"]);
        Assert.Equal(["obs64"], host.Mixer.LastExcludedProcessNames);

        await coordinator.UnmuteAsync();
        soundRequest.Verify(
            client => client.UnmuteAllAsync(It.IsAny<CancellationToken>()),
            Times.Once
        );
        tts.Verify(
            client => client.SetMuteStateAsync(true, 0.0, It.IsAny<CancellationToken>()),
            Times.Once
        );
    }
}
