using System.Text.Json;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Contracts.Alerts;
using MARS.TestKit.Hosting;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ProtoAlerts = MARS.Shared.Contracts.Alerts.Control;

namespace MARS.Alerts.Integration.Tests;

/// <summary>
/// Эмодзи-рулетка на настоящем Alerts host: gRPC-команда управления доходит до
/// очереди, а оверлей получает событие по SignalR.
/// </summary>
/// <remarks>
/// Подменён только MARS.Twitch на gRPC-границе (<see cref="FakeTwitchControlHost"/>):
/// живой Twitch требует OAuth-токена и действия пользователя. PostgreSQL,
/// RabbitMQ, DI, gRPC-сервер и хаб оверлея настоящие.
/// </remarks>
public sealed class EmojiRouletteCommandIntegrationTests
{
    private const string ApiKey = "integration-test-key";

    [Fact]
    public async Task CommandEnqueuesRouletteAndOverlayReceivesEvent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var twitch = await FakeTwitchControlHost.StartAsync(cancellationToken);
        await using var scenario = await ServiceHostScenario.StartAsync(
            "src/MARS.Alerts/MARS.Alerts.Api/MARS.Alerts.Api.csproj",
            usesDatabase: true,
            connectionName: "AlertsDb",
            usesRabbitMq: true,
            extraArguments:
            [
                $"--Grpc:Endpoints:TwitchCore={twitch.BaseAddress}",
                $"--ServiceAuth:ApiKey={ApiKey}",
            ],
            cancellationToken: cancellationToken
        );

        var emojiRoulette = new TaskCompletionSource<JsonElement>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        Exception? connectionError = null;
        await using var overlay = new HubConnectionBuilder()
            .WithUrl(new Uri(scenario.BaseAddress, "hubs/overlay"))
            .Build();
        overlay.On<JsonElement>("EmojiRoulette", played => emojiRoulette.TrySetResult(played));
        overlay.Closed += error =>
        {
            connectionError = error;
            return Task.CompletedTask;
        };
        await overlay.StartAsync(cancellationToken);

        using var provider = BuildGrpcClientProvider(scenario.GrpcBaseAddress);
        var grpc = provider.GetRequiredService<IMarsGrpcClient>();

        var definitions = await grpc.Alerts.GetRewardDefinitionsAsync(cancellationToken);
        var reward = Assert.Single(
            definitions.Definitions,
            definition => definition.Title.Contains("Эмодзи-рулетка", StringComparison.Ordinal)
        );
        Assert.Equal(8, reward.Cost);

        var response = await grpc.Alerts.InvokeCommandAsync(
            new ProtoAlerts.InvokeAlertCommandRequest
            {
                EmojiRoulette = new ProtoAlerts.EmojiRouletteAlertCommandPayload
                {
                    TwitchId = "42",
                    Login = "viewer",
                    Color = "#FF0000",
                },
            },
            cancellationToken
        );

        Assert.Contains("очередь", response.Result);

        JsonElement played;
        try
        {
            played = await emojiRoulette.Task.WaitAsync(
                TimeSpan.FromSeconds(30),
                cancellationToken
            );
        }
        catch (TimeoutException)
        {
            var tail = string.Join(
                Environment.NewLine,
                scenario.Host.Output.Split('\n').TakeLast(120)
            );
            Assert.Fail(
                $"Оверлей не получил EmojiRoulette за 30 с. Ошибка соединения: {connectionError}. Хвост лога хоста:{Environment.NewLine}{tail}"
            );
            return;
        }

        Assert.Equal("42", played.GetProperty("user").GetProperty("twitchId").GetString());
        Assert.Equal(3, played.GetProperty("slots").GetArrayLength());
    }

    /// <summary>
    /// Боевой клиентский стек MARS до gRPC-порта хоста: те же интерцепторы
    /// авторизации и те же клиенты, что в production.
    /// </summary>
    private static ServiceProvider BuildGrpcClientProvider(Uri grpcBaseAddress)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Grpc:Endpoints:Alerts"] = grpcBaseAddress.ToString(),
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
