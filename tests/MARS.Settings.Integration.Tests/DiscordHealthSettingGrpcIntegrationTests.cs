using Grpc.Core;
using Grpc.Net.Client;
using MARS.Shared.Contracts.Settings.Control;
using MARS.TestKit.Hosting;

namespace MARS.Settings.Integration.Tests;

/// <summary>
/// Настоящий host MARS.Settings с PostgreSQL Testcontainers и реальной миграцией:
/// настройка техканала читается, сохраняется и очищается по gRPC с API-ключом.
/// </summary>
public sealed class DiscordHealthSettingGrpcIntegrationTests
{
    private const string ApiKey = "settings-integration-key";

    [Fact]
    public async Task GrpcSettingRoundTripsChannelIdThroughRealDatabase()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scenario = await ServiceHostScenario.StartAsync(
            "src/MARS.Settings/MARS.Settings.Host/MARS.Settings.Host.csproj",
            usesDatabase: true,
            connectionName: "SettingsDb",
            usesRabbitMq: false,
            extraArguments: [$"--ServiceAuth:ApiKey={ApiKey}"],
            cancellationToken: cancellationToken
        );
        using var channel = GrpcChannel.ForAddress(scenario.GrpcBaseAddress);
        var client = new DiscordHealthSettingService.DiscordHealthSettingServiceClient(channel);
        var headers = new Metadata { { "x-api-key", ApiKey } };

        var initial = await client.GetDiscordHealthSettingAsync(
            new GetDiscordHealthSettingRequest(),
            headers: headers,
            cancellationToken: cancellationToken
        );
        Assert.False(initial.Configured);

        const ulong channelId = 1524029812459573348;
        var saved = await client.SetDiscordHealthSettingAsync(
            new SetDiscordHealthSettingRequest { ChannelId = channelId },
            headers: headers,
            cancellationToken: cancellationToken
        );
        Assert.True(saved.Configured);
        Assert.Equal(channelId, saved.ChannelId);

        var loaded = await client.GetDiscordHealthSettingAsync(
            new GetDiscordHealthSettingRequest(),
            headers: headers,
            cancellationToken: cancellationToken
        );
        Assert.True(loaded.Configured);
        Assert.Equal(channelId, loaded.ChannelId);

        var cleared = await client.SetDiscordHealthSettingAsync(
            new SetDiscordHealthSettingRequest(),
            headers: headers,
            cancellationToken: cancellationToken
        );
        Assert.False(cleared.Configured);

        var afterClear = await client.GetDiscordHealthSettingAsync(
            new GetDiscordHealthSettingRequest(),
            headers: headers,
            cancellationToken: cancellationToken
        );
        Assert.False(afterClear.Configured);
    }
}
