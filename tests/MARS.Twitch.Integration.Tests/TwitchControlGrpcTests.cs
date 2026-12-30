using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Constants.Platform;
using MARS.TestKit.Hosting;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Twitch.Integration.Tests;

/// <summary>
/// gRPC-поверхность MARS.Twitch на настоящем host по loopback: каталог эмодзи
/// отдаётся из PostgreSQL, когда Redis пуст, без токена Twitch. Возврат
/// ожидающих погашений за проверкой токена упирается в реальный OAuth Twitch
/// и здесь не проверяется.
/// </summary>
public sealed class TwitchControlGrpcTests
{
    private const string ApiKey = "integration-test-key";

    [Fact]
    public async Task GetEmoteCatalogFallsBackToDatabaseWhenCacheIsCold()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var scenario = await ServiceHostScenario.StartAsync(
            "src/MARS.Twitch/MARS.Twitch.Host/MARS.Twitch.Host.csproj",
            usesDatabase: true,
            connectionName: "TwitchDb",
            usesRabbitMq: true,
            extraArguments: [$"--ServiceAuth:ApiKey={ApiKey}"],
            cancellationToken: cancellationToken
        );

        await SeedEmoteAsync(scenario.ConnectionString!, cancellationToken);

        using var provider = BuildGrpcClientProvider(scenario.GrpcBaseAddress);
        var client = provider.GetRequiredService<IMarsGrpcClient>();

        var catalog = await client.Twitch.GetEmoteCatalogAsync(cancellationToken);

        var entry = Assert.Single(catalog, item => item.EmoteId == "integration-emote");
        Assert.Equal("integration-provider", entry.Provider);
        Assert.Equal("global", entry.Scope);
        Assert.Equal("IntegrationSmile", entry.Name);
    }

    [Fact]
    public async Task StreamGameWithoutTokenReturnsEmptyCategoryAndRejectsChange()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var scenario = await ServiceHostScenario.StartAsync(
            "src/MARS.Twitch/MARS.Twitch.Host/MARS.Twitch.Host.csproj",
            usesDatabase: true,
            connectionName: "TwitchDb",
            usesRabbitMq: true,
            extraArguments: [$"--ServiceAuth:ApiKey={ApiKey}"],
            cancellationToken: cancellationToken
        );

        using var provider = BuildGrpcClientProvider(scenario.GrpcBaseAddress);
        var client = provider.GetRequiredService<IMarsGrpcClient>();

        var currentGame = await client.Twitch.GetStreamGameAsync(cancellationToken);
        var changeResult = await client.Twitch.ChangeStreamGameAsync("Tekken 8", cancellationToken);

        Assert.Null(currentGame);
        Assert.False(changeResult.Success);
        Assert.True(changeResult.IsFailure);
    }

    private static async Task SeedEmoteAsync(
        string connectionString,
        CancellationToken cancellationToken
    )
    {
        var options = new DbContextOptionsBuilder<TwitchDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        await using var db = new TwitchDbContext(options);
        db.Emotes.Add(
            new ChatEmote
            {
                Provider = "integration-provider",
                Scope = "global",
                EmoteId = "integration-emote",
                Name = "IntegrationSmile",
                ContentType = "image/png",
                ImageBytes = [1, 2, 3],
            }
        );
        await db.SaveChangesAsync(cancellationToken);
    }

    private static ServiceProvider BuildGrpcClientProvider(Uri grpcBaseAddress)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Grpc:Endpoints:TwitchCore"] = grpcBaseAddress.ToString(),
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
