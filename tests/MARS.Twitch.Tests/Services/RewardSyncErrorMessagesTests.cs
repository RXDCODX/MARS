using Grpc.Core;
using MARS.Twitch.Infrastructure.Services.ChannelRewards;

namespace MARS.Twitch.Tests.Services;

public class RewardSyncErrorMessagesTests
{
    [Theory]
    [InlineData(StatusCode.Unavailable, "Grpc:Endpoints:Alerts")]
    [InlineData(StatusCode.Unimplemented, "GetRewardDefinitions")]
    [InlineData(StatusCode.Unauthenticated, "ServiceAuth:ApiKey")]
    [InlineData(StatusCode.PermissionDenied, "ServiceAuth:ApiKey")]
    [InlineData(StatusCode.DeadlineExceeded, "нагрузку MARS.Alerts")]
    [InlineData(StatusCode.Internal, "логи MARS.Alerts")]
    [InlineData(StatusCode.Unknown, "логи MARS.Alerts и MARS.Twitch")]
    public void MessageExplainsStatusAndRemedy(StatusCode statusCode, string expectedRemedy)
    {
        var message = RewardSyncErrorMessages.ForRewardDefinitions(
            new RpcException(new Status(statusCode, string.Empty))
        );

        Assert.StartsWith(
            $"Не удалось получить определения наград из MARS.Alerts по gRPC: {statusCode}.",
            message
        );
        Assert.Contains(expectedRemedy, message);
        Assert.DoesNotContain("Подробности:", message);
    }

    [Fact]
    public void MessageIncludesNormalizedRemoteDetails()
    {
        var message = RewardSyncErrorMessages.ForRewardDefinitions(
            new RpcException(
                new Status(
                    StatusCode.Unavailable,
                    "  Error starting gRPC call.\nHttpRequestException:\tConnection refused  "
                )
            )
        );

        Assert.Contains(
            "Подробности: Error starting gRPC call. HttpRequestException: Connection refused",
            message
        );
        Assert.DoesNotContain("\n", message);
        Assert.DoesNotContain("\r", message);
    }

    [Fact]
    public void VeryLongRemoteDetailsAreTruncated()
    {
        var message = RewardSyncErrorMessages.ForRewardDefinitions(
            new RpcException(new Status(StatusCode.Internal, new string('x', 1200)))
        );

        Assert.EndsWith("...", message);
        Assert.True(message.Length < 800);
    }
}
