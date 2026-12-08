using MARS.Platform.Infrastructure.Events;
using MARS.Platform.Infrastructure.Events.Extensions;
using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Hosting.Extensions;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Contracts.Alerts;
using MARS.TTS.Api.Hub.Hubs;
using MARS.TTS.Application.Models;
using MARS.TTS.Application.Ports;
using MARS.TTS.Application.Services;
using MARS.TTS.Infrastructure.Onnx.Services;
using MARS.TTS.Infrastructure.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MARS.TTS.Host;

public class Program
{
    private static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddMarsDefaults("MARS.TTS");
        builder.AddMarsGrpcHosting();
        builder.Services.AddMarsGrpcClient();
        builder.AddMarsWolverine(
            "MARS.TTS",
            typeof(Program).Assembly,
            typeof(MARS.TTS.Infrastructure.Services.TtsChatMessageListener).Assembly
        );

        builder.Services.AddMarsEventBroadcaster<VoiceEvent>();
        builder.Services.AddMarsSignalR(enableMessagePack: true);
        builder.Services.AddControllers();
        builder
            .Services.AddRazorPages()
            .AddApplicationPart(typeof(MARS.TTS.Presentation.Player.Pages.PlayerModel).Assembly);

        // TTS asset paths (ONNX models + voice styles). Relative roots are resolved
        // against ContentRootPath; production sets Tts__AssetsRoot=/app/assets.
        builder
            .Services.AddOptions<TtsAssetsOptions>()
            .Bind(builder.Configuration.GetSection("Tts"))
            .PostConfigure(options =>
            {
                options.AssetsRoot = TtsAssetsOptions.ResolveRoot(
                    options.AssetsRoot,
                    builder.Environment.ContentRootPath
                );
            })
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<TtsAssetsOptions>, TtsAssetsValidator>();

        // TTS services
        builder.Services.AddSingleton<ITtsMessageFilterService, TtsMessageFilterService>();
        builder.Services.AddSingleton<ITtsNotifier, TtsNotifier>();
        builder.Services.AddSingleton<ISevenTvEmoteService, SevenTvEmoteService>();
        builder.Services.AddSingleton<TtsHubPresence>();
        builder.Services.AddSingleton<ITtsHubPresence>(sp =>
            sp.GetRequiredService<TtsHubPresence>()
        );
        builder.Services.AddSingleton<ITtsBroadcaster, TtsHubBroadcaster>();
        builder.Services.AddSingleton<ITtsPlaybackAvailability, TtsPlaybackAvailability>();
        builder.Services.AddSingleton<ITtsDiscordRelay, DiscordTtsRelay>();
        builder.Services.AddSingleton<ITtsQueue, TtsQueueService>();
        builder.Services.AddSingleton<ITtsSynthesizer, TtsSynthesizer>();
        builder.Services.AddSingleton<VoiceAssignmentService>();
        builder.Services.AddHostedService(sp =>
            (TtsQueueService)sp.GetRequiredService<ITtsQueue>()
        );
        builder.Services.AddHostedService(sp =>
            (SevenTvEmoteService)sp.GetRequiredService<ISevenTvEmoteService>()
        );

        var app = builder.Build();

        app.UseMarsDefaults();
        app.MapControllers();
        app.MapRazorPages();
        app.MapStaticAssets();

        app.MapGrpcService<MARS.TTS.Api.Grpc.Grpc.TtsControlGrpcService>()
            .RequireAuthorization(ServiceAuthExtensions.PolicyName);
        app.MapHub<TtsHub>("/hubs/tts");
        app.MapGet("/", () => "MARS.TTS is running");

        // Миграции применяются ДО старта хоста: иначе фоновые сервисы успевают
        // обратиться к ещё не созданным таблицам (42P01).
        await app.RunMarsSchemaMigrationsAsync();

        await app.RunAsync();
    }
}
