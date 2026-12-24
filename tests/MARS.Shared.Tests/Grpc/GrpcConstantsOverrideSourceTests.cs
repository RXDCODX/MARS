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
/// Источник переопределений из Admin: без настроенного эндпоинта и в самом
/// Admin он недоступен (<c>null</c>), а пустой ответ Admin — авторитетное
/// отсутствие переопределений.
/// </summary>
public class GrpcConstantsOverrideSourceTests
{
    [Fact]
    public async Task ReturnsNullWithoutAdminEndpoint()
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

        Assert.Null(values);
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

        Assert.NotNull(values);
        Assert.Equal("true", values["MEDIA_GIT_ENABLED"]);
    }

    [Fact]
    public async Task ReturnsEmptyDictionaryWhenAdminHasNoOverrides()
    {
        var api = new Mock<IAdminConstantOverrideApi>();
        api.Setup(value => value.GetOverridesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, string>(StringComparer.Ordinal));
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

        var values = await source.LoadAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(values);
        Assert.Empty(values);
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

        Assert.Null(values);
        client.Verify(value => value.AdminConstants, Times.Never);
    }

    [Fact]
    public void DefaultOptionsContainAdminEndpoint()
    {
        var options = new GrpcOptions();

        Assert.Equal("http://admin:8081", options.Endpoints["Admin"]);
    }
}
