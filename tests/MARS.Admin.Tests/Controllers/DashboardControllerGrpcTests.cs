using System.Reflection;
using MARS.Admin.Api.Contracts;
using MARS.Admin.Api.Services;
using MARS.Admin.Application.Services.ServiceManager;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Twitch;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Admin.Tests.Controllers;

public class DashboardControllerGrpcTests
{
    [Fact]
    public async Task PopulateConnectionsUsesTwitchGrpcState()
    {
        var twitch = new Mock<ITwitchApi>();
        twitch
            .Setup(api => api.GetConnectionStateAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TwitchConnectionState(true, false));
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(client => client.Twitch).Returns(twitch.Object);
        var service = CreateService(grpc.Object);
        var response = new DashboardOverviewResponse();

        await PopulateConnectionsAsync(service, response);

        Assert.True(response.Connections["eventSub"]);
        Assert.False(response.Connections["twitchChat"]);
        twitch.Verify(
            api => api.GetConnectionStateAsync(TestContext.Current.CancellationToken),
            Times.Once
        );
    }

    private static DashboardOverviewService CreateService(IMarsGrpcClient grpcClient) =>
        new(
            Mock.Of<IServiceManager>(),
            Mock.Of<IHttpClientFactory>(),
            new ConfigurationBuilder().Build(),
            grpcClient,
            new RabbitMqOptions(),
            NullLogger<DashboardOverviewService>.Instance
        );

    private static async Task PopulateConnectionsAsync(
        DashboardOverviewService service,
        DashboardOverviewResponse response
    )
    {
        var method = typeof(DashboardOverviewService).GetMethod(
            "PopulateConnectionsAsync",
            BindingFlags.Instance | BindingFlags.NonPublic
        );
        Assert.NotNull(method);

        var task = Assert.IsAssignableFrom<Task>(
            method.Invoke(service, [response, TestContext.Current.CancellationToken])
        );
        await task;
    }
}
