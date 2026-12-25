using System.Net;
using System.Net.Sockets;
using MARS.Discord.Application.Ports;
using MARS.Discord.Host;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Integration.Tests.Fakes;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Http.MediaArtifact;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Constants.Platform;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace MARS.Discord.Integration.Tests;

/// <summary>
/// Настоящий ASP.NET host MARS.Discord на loopback с реальными gRPC-эндпоинтами,
/// auth и DiscordMessageGrpcService. Подменена только внешняя граница Discord
/// API/токена: gateway, interaction-сессия и загрузка медиа-артефактов.
/// </summary>
internal sealed class DiscordInteractionHostFixture : IAsyncDisposable
{
    public const string ApiKey = "integration-test-key";

    private readonly WebApplication _application;

    private DiscordInteractionHostFixture(
        WebApplication application,
        Uri grpcBaseAddress,
        FakeDiscordGatewayService gateway,
        FakeMediaArtifactDownloader downloader,
        IDiscordInteractionRegistry registry
    )
    {
        _application = application;
        GrpcBaseAddress = grpcBaseAddress;
        Gateway = gateway;
        Downloader = downloader;
        Registry = registry;
    }

    public Uri GrpcBaseAddress { get; }

    public FakeDiscordGatewayService Gateway { get; }

    public FakeMediaArtifactDownloader Downloader { get; }

    public IDiscordInteractionRegistry Registry { get; }

    public static async Task<DiscordInteractionHostFixture> StartAsync(
        CancellationToken cancellationToken
    )
    {
        var httpPort = ReserveFreePort();
        var grpcPort = ReserveFreePort(httpPort);
        var httpBaseAddress = new Uri($"http://127.0.0.1:{httpPort}");
        var grpcBaseAddress = new Uri($"http://127.0.0.1:{grpcPort}");
        var gateway = new FakeDiscordGatewayService();
        var downloader = new FakeMediaArtifactDownloader();

        var app = Program.CreateApplication(
            [
                $"--urls={httpBaseAddress}",
                "--environment=Production",
                $"--Grpc:HttpPort={httpPort}",
                $"--Grpc:GrpcPort={grpcPort}",
                $"--ServiceAuth:ApiKey={ApiKey}",
                "--RabbitMq:Host=",
            ],
            services =>
            {
                services.RemoveAll<IHostedService>();
                services.RemoveAll<DiscordGatewayService>();
                services.RemoveAll<IDiscordGatewayService>();
                services.RemoveAll<IDiscordGatewayStatus>();
                services.AddSingleton<IDiscordGatewayService>(gateway);
                services.RemoveAll<IMediaArtifactDownloader>();
                services.AddSingleton<IMediaArtifactDownloader>(downloader);
            }
        );

        try
        {
            await app.StartAsync(cancellationToken);
            var registry = app.Services.GetRequiredService<IDiscordInteractionRegistry>();

            return new DiscordInteractionHostFixture(
                app,
                grpcBaseAddress,
                gateway,
                downloader,
                registry
            );
        }
        catch
        {
            await app.StopAsync(CancellationToken.None);
            await app.DisposeAsync();
            throw;
        }
    }

    public ServiceProvider CreateGrpcClientProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Grpc:Endpoints:Discord"] = GrpcBaseAddress.ToString(),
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

    public async ValueTask DisposeAsync()
    {
        await _application.StopAsync(CancellationToken.None);
        await _application.DisposeAsync();
    }

    private static int ReserveFreePort(int? excludedPort = null)
    {
        int port;
        do
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
        } while (port == excludedPort);

        return port;
    }
}
