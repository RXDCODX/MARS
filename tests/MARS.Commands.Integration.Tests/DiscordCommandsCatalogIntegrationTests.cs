using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Constants.Platform;
using MARS.TestKit.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Commands.Integration.Tests;

/// <summary>
/// gRPC-метод <c>GetDiscordCommands</c> на настоящем host MARS.Commands по
/// loopback: каталог платформы Discord отдаётся с правами вызывающего, без
/// токенов Discord.
/// </summary>
public sealed class DiscordCommandsCatalogIntegrationTests
{
    private const string ApiKey = "integration-test-key";

    [Fact]
    public async Task GetDiscordCommandsReturnsUserAndAdminCommandsByAdminFlag()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scenario = await ServiceHostScenario.StartAsync(
            "src/MARS.Commands/MARS.Commands.Host/MARS.Commands.Host.csproj",
            usesDatabase: true,
            connectionName: "CommandsDb",
            usesRabbitMq: true,
            extraArguments: [$"--ServiceAuth:ApiKey={ApiKey}"],
            cancellationToken: cancellationToken
        );
        using var provider = BuildGrpcClientProvider(scenario.GrpcBaseAddress);
        var client = provider.GetRequiredService<IMarsGrpcClient>();

        var regular = await client.CommandsCatalog.GetDiscordCommandsAsync(
            "0",
            false,
            Array.Empty<string>(),
            cancellationToken
        );
        var admin = await client.CommandsCatalog.GetDiscordCommandsAsync(
            "0",
            true,
            Array.Empty<string>(),
            cancellationToken
        );

        Assert.Contains(regular.Commands, command => command.Name == "ffd" && !command.IsAdmin);
        Assert.DoesNotContain(regular.Commands, command => command.IsAdmin);
        Assert.DoesNotContain(regular.Commands, command => command.Name == "discord");

        Assert.Contains(admin.Commands, command => command.Name == "discord" && command.IsAdmin);
        Assert.Contains(admin.Commands, command => command.Name == "ffd" && !command.IsAdmin);
    }

    private static ServiceProvider BuildGrpcClientProvider(Uri grpcBaseAddress)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Grpc:Endpoints:Commands"] = grpcBaseAddress.ToString(),
                    ["ServiceAuth:ApiKey"] = ApiKey,
                }
            )
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.Configure<GrpcOptions>(configuration.GetSection(GrpcOptionsConstants.SectionName));
        services.Configure<ServiceAuthOptions>(
            configuration.GetSection(ServiceAuthOptionsConstants.SectionName)
        );
        services.AddSingleton<IServiceIdentity>(new ServiceIdentity("IntegrationTest"));
        services.AddMarsGrpcClient();

        return services.BuildServiceProvider();
    }
}
