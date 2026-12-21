using MARS.AudioController.Api.Rest.Controllers;
using MARS.AudioController.Application.Configuration;
using MARS.AudioController.Application.Ports;
using MARS.AudioController.Infrastructure.Services.Naaudio;
using MARS.Platform.Infrastructure.Hosting.Extensions;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Shared.Constants.Platform;

namespace MARS.AudioController.Host;

public class Program
{
    internal static WebApplication CreateApplication(
        string[] args,
        Action<IServiceCollection>? configureServices = null
    )
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddMarsDefaults("MARS.AudioController");

        builder.Services.Configure<AudioControllerConfiguration>(
            builder.Configuration.GetSection(AudioControllerConfigurationConstants.SectionName)
        );

        builder.Services.AddSingleton<IAudioDeviceService, NaaudioAudioDeviceService>();
        builder.Services.AddSingleton<IAudioMixerService, NaaudioAudioMixerService>();

        builder.Services.AddControllers().AddApplicationPart(typeof(MicrophoneController).Assembly);

        configureServices?.Invoke(builder.Services);

        var app = builder.Build();

        app.UseMarsDefaults();
        app.MapControllers();
        app.MapGet("/", () => "MARS.AudioController is running");

        return app;
    }

    private static async Task Main(string[] args)
    {
        var app = CreateApplication(args);

        await app.RunMarsSchemaMigrationsAsync();

        await app.RunAsync();
    }
}
