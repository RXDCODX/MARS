using Google.Protobuf;
using Grpc.Core;
using MARS.Discord.Api.Grpc;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Infrastructure.Services.TtsVoiceRelay;
using MARS.Platform.Infrastructure.Http.MediaArtifact;
using MARS.Shared.Contracts.Discord.Control;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// gRPC-вход для озвученного TTS.
///
/// TTS присылает WAV как есть, поэтому граница обязана проверить вход, привести
/// его к формату голосового канала и только потом отдать релею. Ошибки входа —
/// <c>InvalidArgument</c>, а не тихое проглатывание: иначе TTS не узнает, что
/// фраза потерялась.
/// </summary>
public class DiscordMessageGrpcServiceTests
{
    private const int MaxSpeechBytes = 50 * 1024 * 1024;

    private readonly Mock<IDiscordTtsVoiceRelayService> _relay = new();
    private readonly DiscordMessageGrpcService _service;

    public DiscordMessageGrpcServiceTests()
    {
        _service = new DiscordMessageGrpcService(
            Mock.Of<IDiscordGatewayService>(),
            _relay.Object,
            new WavToPcmConverter(),
            Mock.Of<IMediaArtifactDownloader>(),
            NullLogger<DiscordMessageGrpcService>.Instance
        );
    }

    [Fact]
    public async Task ValidWavReachesRelayAsTargetFormat()
    {
        var wav = TestAudio.SineWave(22050, 1, 200);

        _relay.SetupGet(relay => relay.IsVoiceRoutingEnabled).Returns(true);
        _relay
            .Setup(relay =>
                relay.HandleRelayedAudioAsync(
                    It.IsAny<byte[]>(),
                    WavToPcmConverter.TargetSampleRate,
                    WavToPcmConverter.TargetChannels,
                    "привет",
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(Task.CompletedTask);

        await _service.PlaySpeech(
            new DiscordPlaySpeechRequest { Wav = ByteString.CopyFrom(wav), Text = "привет" },
            Mock.Of<ServerCallContext>()
        );

        _relay.Verify(
            relay =>
                relay.HandleRelayedAudioAsync(
                    It.Is<byte[]>(pcm => pcm.Length > 0),
                    WavToPcmConverter.TargetSampleRate,
                    WavToPcmConverter.TargetChannels,
                    "привет",
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task EmptyWavIsRejected()
    {
        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            _service.PlaySpeech(
                new DiscordPlaySpeechRequest { Wav = ByteString.Empty },
                Mock.Of<ServerCallContext>()
            )
        );

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        _relay.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RoutingDisabledAcksWithoutConversion()
    {
        _relay.SetupGet(relay => relay.IsVoiceRoutingEnabled).Returns(false);

        await _service.PlaySpeech(
            new DiscordPlaySpeechRequest
            {
                Wav = ByteString.CopyFrom(TestAudio.SineWave(22050, 1, 50)),
                Text = "в пустой канал",
            },
            Mock.Of<ServerCallContext>()
        );

        _relay.Verify(
            relay =>
                relay.HandleRelayedAudioAsync(
                    It.IsAny<byte[]>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task OversizedWavIsRejected()
    {
        var request = new DiscordPlaySpeechRequest
        {
            Wav = ByteString.CopyFrom(new byte[MaxSpeechBytes + 1]),
        };

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            _service.PlaySpeech(request, Mock.Of<ServerCallContext>())
        );

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        _relay.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task MalformedWavIsRejected()
    {
        _relay.SetupGet(relay => relay.IsVoiceRoutingEnabled).Returns(true);
        var request = new DiscordPlaySpeechRequest
        {
            Wav = ByteString.CopyFrom(new byte[] { 1, 2, 3, 4, 5, 6 }),
        };

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            _service.PlaySpeech(request, Mock.Of<ServerCallContext>())
        );

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        _relay.Verify(
            relay =>
                relay.HandleRelayedAudioAsync(
                    It.IsAny<byte[]>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task RoutingStateReflectsRelay()
    {
        _relay.SetupGet(relay => relay.IsVoiceRoutingEnabled).Returns(true);

        var state = await _service.GetSpeechRoutingState(
            new Google.Protobuf.WellKnownTypes.Empty(),
            Mock.Of<ServerCallContext>()
        );

        Assert.True(state.Enabled);
    }

    [Fact]
    public async Task RoutingStateReflectsInactiveRelay()
    {
        _relay.SetupGet(relay => relay.IsVoiceRoutingEnabled).Returns(false);

        var state = await _service.GetSpeechRoutingState(
            new Google.Protobuf.WellKnownTypes.Empty(),
            Mock.Of<ServerCallContext>()
        );

        Assert.False(state.Enabled);
    }
}
