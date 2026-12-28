using Grpc.Core;
using Grpc.Net.ClientFactory;
using MARS.Platform.Infrastructure.Grpc.Settings;
using Moq;
using ProtoSettings = MARS.Shared.Contracts.Settings.Control;

namespace MARS.Shared.Tests.Grpc;

public sealed class SettingsHealthApiTests
{
    [Fact]
    public async Task ReadAsync_MapsConfiguredChannelAndTimestamp()
    {
        var snapshot = await SettingsHealthApi.ReadAsync(() =>
            Task.FromResult(
                new ProtoSettings.DiscordHealthSettingResponse
                {
                    Configured = true,
                    ChannelId = 1524029812459573348,
                    UpdatedAtUtc = "2026-12-28T10:15:30.0000000Z",
                }
            )
        );

        Assert.True(snapshot.Configured);
        Assert.Equal(1524029812459573348UL, snapshot.ChannelId);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 28, 10, 15, 30, TimeSpan.Zero),
            snapshot.UpdatedAtUtc
        );
    }

    [Fact]
    public async Task ReadAsync_UnconfiguredChannelYieldsNullChannelAndTimestamp()
    {
        var snapshot = await SettingsHealthApi.ReadAsync(() =>
            Task.FromResult(
                new ProtoSettings.DiscordHealthSettingResponse
                {
                    Configured = false,
                    ChannelId = 0,
                    UpdatedAtUtc = "not-a-date",
                }
            )
        );

        Assert.False(snapshot.Configured);
        Assert.Null(snapshot.ChannelId);
        Assert.Null(snapshot.UpdatedAtUtc);
    }

    [Fact]
    public async Task SetDiscordHealthChannelAsync_SendsPresentChannelId()
    {
        var invoker = new RecordingInvoker();
        var api = CreateApi(invoker, response: Response(configured: true, channelId: 77));

        var snapshot = await api.SetDiscordHealthChannelAsync(
            77,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(
            "/mars.settings.DiscordHealthSettingService/SetDiscordHealthSetting",
            invoker.Method
        );
        Assert.NotNull(invoker.LastRequest);
        Assert.True(invoker.LastRequest!.HasChannelId);
        Assert.Equal(77UL, invoker.LastRequest.ChannelId);
        Assert.True(snapshot.Configured);
        Assert.Equal(77UL, snapshot.ChannelId);
    }

    [Fact]
    public async Task SetDiscordHealthChannelAsync_ClearSendsAbsentChannelId()
    {
        var invoker = new RecordingInvoker();
        var api = CreateApi(invoker, response: Response(configured: false, channelId: 0));

        var snapshot = await api.SetDiscordHealthChannelAsync(
            null,
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(invoker.LastRequest);
        Assert.False(invoker.LastRequest!.HasChannelId);
        Assert.False(snapshot.Configured);
        Assert.Null(snapshot.ChannelId);
    }

    [Fact]
    public async Task GetDiscordHealthChannelAsync_CallsGetMethodAndMapsResponse()
    {
        var invoker = new RecordingInvoker();
        var api = CreateApi(invoker, response: Response(configured: true, channelId: 55));

        var snapshot = await api.GetDiscordHealthChannelAsync(
            TestContext.Current.CancellationToken
        );

        Assert.Equal(
            "/mars.settings.DiscordHealthSettingService/GetDiscordHealthSetting",
            invoker.Method
        );
        Assert.True(snapshot.Configured);
        Assert.Equal(55UL, snapshot.ChannelId);
    }

    private static ProtoSettings.DiscordHealthSettingResponse Response(
        bool configured,
        ulong channelId
    ) =>
        new()
        {
            Configured = configured,
            ChannelId = channelId,
            UpdatedAtUtc = "2026-12-28T10:00:00.0000000Z",
        };

    private static SettingsHealthApi CreateApi(
        RecordingInvoker invoker,
        ProtoSettings.DiscordHealthSettingResponse response
    )
    {
        invoker.Response = response;
        var factory = new Mock<GrpcClientFactory>();
        factory
            .Setup(f =>
                f.CreateClient<ProtoSettings.DiscordHealthSettingService.DiscordHealthSettingServiceClient>(
                    "SettingsHealth"
                )
            )
            .Returns(
                new ProtoSettings.DiscordHealthSettingService.DiscordHealthSettingServiceClient(
                    invoker
                )
            );
        return new SettingsHealthApi(factory.Object);
    }

    private sealed class RecordingInvoker : CallInvoker
    {
        public ProtoSettings.DiscordHealthSettingResponse Response { get; set; } = new();

        public string? Method { get; private set; }

        public ProtoSettings.SetDiscordHealthSettingRequest? LastRequest { get; private set; }

        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
            Method<TRequest, TResponse> method,
            string? host,
            CallOptions options,
            TRequest request
        )
        {
            Method = method.FullName;
            if (request is ProtoSettings.SetDiscordHealthSettingRequest setRequest)
            {
                LastRequest = setRequest;
            }

            return new AsyncUnaryCall<TResponse>(
                Task.FromResult((TResponse)(object)Response),
                Task.FromResult(new Metadata()),
                () => Status.DefaultSuccess,
                () => new Metadata(),
                () => { }
            );
        }

        public override TResponse BlockingUnaryCall<TRequest, TResponse>(
            Method<TRequest, TResponse> method,
            string? host,
            CallOptions options,
            TRequest request
        ) => throw new NotSupportedException();

        public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<
            TRequest,
            TResponse
        >(
            Method<TRequest, TResponse> method,
            string? host,
            CallOptions options,
            TRequest request
        ) => throw new NotSupportedException();

        public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<
            TRequest,
            TResponse
        >(Method<TRequest, TResponse> method, string? host, CallOptions options) =>
            throw new NotSupportedException();

        public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<
            TRequest,
            TResponse
        >(Method<TRequest, TResponse> method, string? host, CallOptions options) =>
            throw new NotSupportedException();
    }
}
