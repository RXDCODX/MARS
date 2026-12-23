using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Admin;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using Microsoft.Extensions.Options;
using Moq;

namespace MARS.Shared.Tests.Grpc;

/// <summary>
/// Источник переопределений из Admin не должен звонить в Admin из самого Admin
/// и без настроенного gRPC-эндпоинта: иначе каждый шаг обновления давал бы
/// гарантированную ошибку.
/// </summary>
public class GrpcConstantsOverrideSourceTests
{
    [Fact]
    public async Task ReturnsEmptyWithoutAdminEndpoint()
    {
        var client = new Mock<IMarsGrpcClient>();
        var identity = new Mock<IServiceIdentity>();
        identity.Setup(value => value.IsSelf("Admin")).Returns(false);
        var options = new GrpcOptions();
        options.Endpoints.Clear();
        var source = new GrpcConstantsOverrideSource(
            client.Object,
            Options.Create(options),
            identity.Object
        );

        var values = await source.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Empty(values);
        client.Verify(value => value.AdminConstants, Times.Never);
    }

    [Fact]
    public async Task ReadsOverridesWhenAdminEndpointConfigured()
    {
        var api = new Mock<IAdminConstantOverrideApi>();
        api.Setup(value => value.GetOverridesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["MEDIA_GIT_ENABLED"] = "true",
                }
            );
        var client = new Mock<IMarsGrpcClient>();
        client.Setup(value => value.AdminConstants).Returns(api.Object);
        var identity = new Mock<IServiceIdentity>();
        identity.Setup(value => value.IsSelf("Admin")).Returns(false);
        var options = new GrpcOptions();
        options.Endpoints["Admin"] = "http://admin:8081";
        var source = new GrpcConstantsOverrideSource(
            client.Object,
            Options.Create(options),
            identity.Object
        );

        var values = await source.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal("true", values["MEDIA_GIT_ENABLED"]);
    }

    [Fact]
    public async Task DoesNotCallAdminFromAdminItself()
    {
        var client = new Mock<IMarsGrpcClient>();
        var identity = new Mock<IServiceIdentity>();
        identity.Setup(value => value.IsSelf("Admin")).Returns(true);
        var options = new GrpcOptions();
        options.Endpoints["Admin"] = "http://admin:8081";
        var source = new GrpcConstantsOverrideSource(
            client.Object,
            Options.Create(options),
            identity.Object
        );

        var values = await source.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Empty(values);
        client.Verify(value => value.AdminConstants, Times.Never);
    }
}
