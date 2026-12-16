using Grpc.Core;
using MARS.Steam.Api.Grpc;
using MARS.Steam.Application.Ports;
using Moq;

namespace MARS.Steam.Tests;

public sealed class SteamAuthGrpcServiceTests
{
    [Fact]
    public async Task GetAuthSessionTicket_ReturnsTicketOnSuccess()
    {
        var provider = new Mock<ISteamAuthTicketProvider>();
        provider
            .Setup(item => item.GetAuthSessionTicketAsync(1778820, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new SteamAuthTicketResult(SteamAuthTicketStatus.Ok, "76561198000000000", "AABB")
            );
        var service = new SteamAuthGrpcService(provider.Object);

        var result = await service.GetAuthSessionTicket(
            new MARS.Shared.Contracts.Steam.GetAuthSessionTicketRequest { AppId = 1778820 },
            null!
        );

        Assert.Equal("76561198000000000", result.SteamId64);
        Assert.Equal("AABB", result.TicketHex);
    }

    [Fact]
    public async Task GetAuthSessionTicket_MapsNoAccessToPermissionDenied()
    {
        var provider = new Mock<ISteamAuthTicketProvider>();
        provider
            .Setup(item =>
                item.GetAuthSessionTicketAsync(It.IsAny<uint>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                new SteamAuthTicketResult(SteamAuthTicketStatus.NoAccess, Error: "нет доступа")
            );
        var service = new SteamAuthGrpcService(provider.Object);

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            service.GetAuthSessionTicket(
                new MARS.Shared.Contracts.Steam.GetAuthSessionTicketRequest { AppId = 1778820 },
                null!
            )
        );

        Assert.Equal(StatusCode.PermissionDenied, exception.StatusCode);
    }

    [Fact]
    public async Task GetAuthSessionTicket_RejectsZeroAppId()
    {
        var service = new SteamAuthGrpcService(new Mock<ISteamAuthTicketProvider>().Object);

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            service.GetAuthSessionTicket(
                new MARS.Shared.Contracts.Steam.GetAuthSessionTicketRequest(),
                null!
            )
        );

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
    }
}
