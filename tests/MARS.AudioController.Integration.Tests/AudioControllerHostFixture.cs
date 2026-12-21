using System.Net;
using System.Net.Sockets;
using MARS.AudioController.Application.Ports;
using MARS.AudioController.Host;
using MARS.AudioController.Integration.Tests.Fakes;
using MARS.Platform.Infrastructure.Http;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Constants.Platform;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.AudioController.Integration.Tests;

/// <summary>
/// Настоящий host AudioController с подменёнными на границе аудио-портами:
/// контроллеры, middleware, auth и HTTP-стек работают как в production.
/// </summary>
internal sealed class AudioControllerHostFixture : IAsyncDisposable
{
    public const string ApiKey = "integration-test-key";

    private readonly WebApplication _application;

    private AudioControllerHostFixture(
        WebApplication application,
        string baseUrl,
        FakeAudioDeviceService device,
        FakeAudioMixerService mixer
    )
    {
        _application = application;
        BaseUrl = baseUrl;
        Device = device;
        Mixer = mixer;
    }

    public string BaseUrl { get; }

    public FakeAudioDeviceService Device { get; }

    public FakeAudioMixerService Mixer { get; }

    public static async Task<AudioControllerHostFixture> StartAsync(
        CancellationToken cancellationToken
    )
    {
        var port = ReserveFreePort();
        var baseUrl = $"http://127.0.0.1:{port}";
        var device = new FakeAudioDeviceService();
        var mixer = new FakeAudioMixerService();

        var application = Program.CreateApplication(
            [$"--urls={baseUrl}", "--environment=Production", $"--ServiceAuth:ApiKey={ApiKey}"],
            services =>
            {
                services.AddSingleton<IAudioDeviceService>(device);
                services.AddSingleton<IAudioMixerService>(mixer);
            }
        );

        await application.StartAsync(cancellationToken);

        return new AudioControllerHostFixture(application, baseUrl, device, mixer);
    }

    public IAudioControllerClient CreateClient()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["AudioController:BaseUrl"] = BaseUrl,
                    ["ServiceAuth:ApiKey"] = ApiKey,
                }
            )
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.Configure<ServiceAuthOptions>(
            configuration.GetSection(ServiceAuthOptionsConstants.SectionName)
        );
        services.AddMarsAudioControllerClient(configuration);

        return services.BuildServiceProvider().GetRequiredService<IAudioControllerClient>();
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
