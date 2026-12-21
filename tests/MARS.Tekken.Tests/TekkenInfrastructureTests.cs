using System.Net;
using Grpc.Core;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Steam;
using MARS.Shared.Constants.Tekken;
using MARS.Tekken.Application.Ports;
using MARS.Tekken.Infrastructure.Security;
using MARS.Tekken.Infrastructure.Steam;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Tekken.Tests;

public sealed class TekkenInfrastructureTests
{
    [Fact]
    public void DataProtectionSessionProtector_RoundTripsAndIgnoresInvalidValue()
    {
        var protector = new DataProtectionSessionProtector(
            new EphemeralDataProtectionProvider(),
            NullLogger<DataProtectionSessionProtector>.Instance
        );

        var protectedValue = protector.Protect("session-token");

        Assert.NotEqual("session-token", protectedValue);
        Assert.Equal("session-token", protector.Unprotect(protectedValue));
        Assert.Null(protector.Unprotect("not-a-protected-value"));
    }

    [Fact]
    public async Task SteamPublicProfileClient_ParsesNicknameAndAvatar()
    {
        var handler = new XmlHandler(
            "<profile><steamID>SteamNick</steamID><avatarFull>https://img/a.jpg</avatarFull></profile>"
        );
        var client = new SteamPublicProfileClient(
            new SingleClientFactory(handler),
            NullLogger<SteamPublicProfileClient>.Instance
        );

        var profile = await client.GetPublicProfileAsync(
            "76561198000000000",
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(profile);
        Assert.Equal("SteamNick", profile!.Nickname);
        Assert.Equal("https://img/a.jpg", profile.AvatarUrl);
    }

    [Fact]
    public async Task GrpcSteamAuthTicketProvider_ReturnsTicketFromFacade()
    {
        var api = new Mock<ISteamAuthApi>();
        api.Setup(item =>
                item.GetAuthSessionTicketAsync(
                    GrpcSteamAuthTicketProviderConstants.TekkenAppId,
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new MARS.Shared.Contracts.Steam.GetAuthSessionTicketResponse
                {
                    SteamId64 = "76561198000000000",
                    TicketHex = "AABB",
                }
            );
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(item => item.SteamAuth).Returns(api.Object);
        var provider = new GrpcSteamAuthTicketProvider(
            grpc.Object,
            NullLogger<GrpcSteamAuthTicketProvider>.Instance
        );

        var ticket = await provider.GetTicketAsync(TestContext.Current.CancellationToken);

        Assert.Equal("76561198000000000", ticket.SteamId64);
        Assert.Equal("AABB", ticket.TicketHex);
    }

    [Fact]
    public async Task GrpcSteamAuthTicketProvider_MapsDeniedToReadableError()
    {
        var api = new Mock<ISteamAuthApi>();
        api.Setup(item =>
                item.GetAuthSessionTicketAsync(It.IsAny<uint>(), It.IsAny<CancellationToken>())
            )
            .ThrowsAsync(new RpcException(new Status(StatusCode.PermissionDenied, "denied")));
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(item => item.SteamAuth).Returns(api.Object);
        var provider = new GrpcSteamAuthTicketProvider(
            grpc.Object,
            NullLogger<GrpcSteamAuthTicketProvider>.Instance
        );

        var exception = await Assert.ThrowsAsync<TekkenSteamException>(() =>
            provider.GetTicketAsync(TestContext.Current.CancellationToken)
        );

        Assert.Contains("Tekken 8", exception.Message, StringComparison.Ordinal);
    }

    private sealed class XmlHandler(string xml) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(xml) }
            );
    }

    private sealed class SingleClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(handler, disposeHandler: false)
            {
                BaseAddress = new Uri("https://steamcommunity.com/"),
            };
    }
}
