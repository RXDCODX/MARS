using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Alerts.Integration.Tests;

/// <summary>
/// Настоящий Kestrel с h2c и зарегистрированным <see cref="FakeTwitchControlService"/>:
/// Alerts ходит в него своим боевым gRPC-клиентом, как в production пошёл бы в
/// MARS.Twitch.
/// </summary>
internal sealed class FakeTwitchControlHost : IAsyncDisposable
{
    private readonly WebApplication _application;

    private FakeTwitchControlHost(
        WebApplication application,
        Uri baseAddress,
        FakeTwitchControlService service
    )
    {
        _application = application;
        BaseAddress = baseAddress;
        Service = service;
    }

    /// <summary>Адрес gRPC-заглушки Twitch.</summary>
    public Uri BaseAddress { get; }

    /// <summary>Состояние заглушки: каталог, чат, возвраты.</summary>
    public FakeTwitchControlService Service { get; }

    public static async Task<FakeTwitchControlHost> StartAsync(CancellationToken cancellationToken)
    {
        var port = ReserveFreePort();
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.ConfigureKestrel(kestrel =>
            kestrel.ListenLocalhost(port, listen => listen.Protocols = HttpProtocols.Http2)
        );
        builder.Services.AddGrpc();
        builder.Services.AddSingleton<FakeTwitchControlService>();

        var application = builder.Build();
        application.MapGrpcService<FakeTwitchControlService>();
        await application.StartAsync(cancellationToken);

        return new FakeTwitchControlHost(
            application,
            new Uri($"http://127.0.0.1:{port}"),
            application.Services.GetRequiredService<FakeTwitchControlService>()
        );
    }

    public async ValueTask DisposeAsync()
    {
        await _application.StopAsync();
        await _application.DisposeAsync();
    }

    private static int ReserveFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
