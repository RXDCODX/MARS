using Grpc.Core;
using Grpc.Net.ClientFactory;
using MARS.Platform.Infrastructure.Grpc.Admin;
using Moq;
using ProtoAdmin = MARS.Shared.Contracts.Admin;

namespace MARS.Shared.Tests.Grpc;

public class AdminConstantOverrideApiTests
{
    [Fact]
    public async Task GetOverridesAsync_CallsAdminServiceAndMapsResponse()
    {
        var response = new ProtoAdmin.ConstantOverridesReply
        {
            Overrides =
            {
                new ProtoAdmin.ConstantOverride { Key = "MEDIA_GIT_ENABLED", Value = "true" },
            },
        };
        var invoker = new StubCallInvoker(response);
        var factory = new Mock<GrpcClientFactory>();
        factory
            .Setup(f =>
                f.CreateClient<ProtoAdmin.ConstantOverrideService.ConstantOverrideServiceClient>(
                    "Admin"
                )
            )
            .Returns(new ProtoAdmin.ConstantOverrideService.ConstantOverrideServiceClient(invoker));

        var values = await new AdminConstantOverrideApi(factory.Object).GetOverridesAsync(
            TestContext.Current.CancellationToken
        );

        Assert.Equal("/mars.admin.ConstantOverrideService/GetOverrides", invoker.MethodFullName);
        Assert.Equal("true", values["MEDIA_GIT_ENABLED"]);
    }

    [Fact]
    public async Task SetOverrideAsync_SendsRequestAndIgnoresReply()
    {
        var response = new ProtoAdmin.ConstantOverride
        {
            Key = "MEDIA_GIT_ENABLED",
            Value = "true",
        };
        var invoker = new StubCallInvoker(response);
        var factory = new Mock<GrpcClientFactory>();
        factory
            .Setup(f =>
                f.CreateClient<ProtoAdmin.ConstantOverrideService.ConstantOverrideServiceClient>(
                    "Admin"
                )
            )
            .Returns(new ProtoAdmin.ConstantOverrideService.ConstantOverrideServiceClient(invoker));

        await new AdminConstantOverrideApi(factory.Object).SetOverrideAsync(
            "MEDIA_GIT_ENABLED",
            "true",
            "runtime override",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("/mars.admin.ConstantOverrideService/SetOverride", invoker.MethodFullName);
        var request = Assert.IsType<ProtoAdmin.SetConstantOverrideRequest>(invoker.Request);
        Assert.Equal("MEDIA_GIT_ENABLED", request.Key);
        Assert.Equal("true", request.Value);
        Assert.Equal("runtime override", request.Description);
    }

    private sealed class StubCallInvoker(object response) : CallInvoker
    {
        public string? MethodFullName { get; private set; }

        public object? Request { get; private set; }

        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
            Method<TRequest, TResponse> method,
            string? host,
            CallOptions options,
            TRequest request
        )
        {
            MethodFullName = method.FullName;
            Request = request;

            return new AsyncUnaryCall<TResponse>(
                Task.FromResult((TResponse)response),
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
