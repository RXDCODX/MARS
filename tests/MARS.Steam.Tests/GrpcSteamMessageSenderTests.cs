using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using Google.Protobuf;
using Grpc.Net.ClientFactory;
using MARS.Shared.Contracts.Discord.Control;
using MARS.Shared.Contracts.Twitch.Control;
using MARS.Steam.Infrastructure.Clients;
using MARS.Steam.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Steam.Tests;

/// <summary>
/// Отправка в Discord и Twitch через именованные gRPC-клиенты.
/// </summary>
/// <remarks>
/// Настоящая фабрика Grpc.Net.Client, но транспорт — <see cref="StubHttpMessageHandler" />:
/// запрос кодируется и декодируется по-настоящему, сеть не нужна.
/// </remarks>
public sealed class GrpcSteamMessageSenderTests
{
    [Fact]
    public async Task DiscordsSendMessageIsForwardedToChannel()
    {
        var stub = new GrpcStub().With("/mars.discord.DiscordMessageService/SendMessage", []);
        var sender = CreateSender(stub);

        await sender.SendDiscordAsync("channel-1", "привет", TestContext.Current.CancellationToken);

        Assert.Contains(stub.Paths, path => path.EndsWith("SendMessage", StringComparison.Ordinal));
    }

    [Fact]
    public async Task VoiceCheckReturnsSteamReply()
    {
        var stub = new GrpcStub().With(
            "/mars.discord.DiscordMessageService/IsUserInVoice",
            new DiscordUserVoiceResponse { InVoice = true, ChannelId = "voice-1" }.ToByteArray()
        );
        var sender = CreateSender(stub);

        var inVoice = await sender.IsUserInVoiceAsync(
            "guild-1",
            "user-1",
            TestContext.Current.CancellationToken
        );

        Assert.True(inVoice);
    }

    [Fact]
    public async Task UnavailableVoiceCheckReturnsNull()
    {
        var stub = new GrpcStub().Fail(
            "/mars.discord.DiscordMessageService/IsUserInVoice",
            HttpStatusCode.ServiceUnavailable
        );
        var sender = CreateSender(stub);

        var inVoice = await sender.IsUserInVoiceAsync(
            "guild-1",
            "user-1",
            TestContext.Current.CancellationToken
        );

        Assert.Null(inVoice);
    }

    [Fact]
    public async Task TwitchMessageIsSent()
    {
        var stub = new GrpcStub().With(
            "/mars.twitch.TwitchControlService/SendChatMessage",
            new BoolResult { Success = true }.ToByteArray()
        );
        var sender = CreateSender(stub);

        await sender.SendTwitchAsync("streamer", "привет", TestContext.Current.CancellationToken);

        Assert.Contains(
            stub.Paths,
            path => path.EndsWith("SendChatMessage", StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task TwitchRejectionThrows()
    {
        var stub = new GrpcStub().With(
            "/mars.twitch.TwitchControlService/SendChatMessage",
            new BoolResult { Success = false }.ToByteArray()
        );
        var sender = CreateSender(stub);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sender.SendTwitchAsync("streamer", "привет", TestContext.Current.CancellationToken)
        );

        Assert.Contains("streamer", exception.Message, StringComparison.Ordinal);
    }

    private static GrpcSteamMessageSender CreateSender(GrpcStub stub)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services
            .AddGrpcClient<DiscordMessageService.DiscordMessageServiceClient>(
                "Discord",
                options => options.Address = new Uri("http://localhost")
            )
            .ConfigurePrimaryHttpMessageHandler(() => stub.Handler);
        services
            .AddGrpcClient<TwitchControlService.TwitchControlServiceClient>(
                "TwitchCore",
                options => options.Address = new Uri("http://localhost")
            )
            .ConfigurePrimaryHttpMessageHandler(() => stub.Handler);

        var provider = services.BuildServiceProvider();

        return new GrpcSteamMessageSender(
            provider.GetRequiredService<GrpcClientFactory>(),
            NullLogger<GrpcSteamMessageSender>.Instance
        );
    }

    private sealed class GrpcStub
    {
        private readonly Dictionary<string, byte[]> _responses = new(StringComparer.Ordinal);
        private readonly HashSet<string> _failures = new(StringComparer.Ordinal);

        public List<string> Paths { get; } = [];

        public HttpMessageHandler Handler =>
            new StubHttpMessageHandler(
                (request, _) =>
                {
                    var path = request.RequestUri!.AbsolutePath;
                    Paths.Add(path);

                    if (_failures.Contains(path))
                    {
                        return Task.FromResult(
                            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                        );
                    }

                    var payload = _responses.GetValueOrDefault(path, []);
                    var frame = new byte[5 + payload.Length];
                    frame[0] = 0;
                    BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(1, 4), payload.Length);
                    payload.CopyTo(frame, 5);

                    var response = new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new ByteArrayContent(frame),
                        RequestMessage = request,
                        Version = HttpVersion.Version20,
                    };
                    response.Content.Headers.ContentType = new MediaTypeHeaderValue(
                        "application/grpc"
                    );
                    response.TrailingHeaders.Add("grpc-status", "0");

                    return Task.FromResult(response);
                }
            );

        public GrpcStub With(string path, byte[] payload)
        {
            _responses[path] = payload;

            return this;
        }

        public GrpcStub Fail(string path, HttpStatusCode status)
        {
            _failures.Add(path);

            return this;
        }
    }
}
