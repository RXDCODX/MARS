using System.Diagnostics.CodeAnalysis;
using MARS.Discord.Application.Configuration;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.CommandForwarder;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Infrastructure.Services.HealthCheck;
using MARS.Discord.Infrastructure.Services.Lavalink;
using MARS.Discord.Infrastructure.Services.LinkRules;
using MARS.Discord.Infrastructure.Services.Media;
using MARS.Discord.Infrastructure.Services.PlayRequest;
using MARS.Discord.Infrastructure.Services.TtsVoiceRelay;
using MARS.Discord.Infrastructure.Services.YouTube;
using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Hosting.Extensions;
using MARS.Platform.Infrastructure.Http.MediaArtifact;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Constants.Discord;
using MARS.Shared.Constants.Platform;

namespace MARS.Discord.Host;

[ExcludeFromCodeCoverage]
public class Program
{
    internal static WebApplication CreateApplication(
        string[] args,
        Action<IServiceCollection>? configureServices = null
    )
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddMarsDefaults("MARS.Discord");
        builder.AddMarsGrpcHosting();
        builder.Services.AddMarsGrpcClient();
        builder.AddMarsWolverine("MARS.Discord", typeof(Program).Assembly);

        builder.Services.Configure<DiscordConfiguration>(
            builder.Configuration.GetSection(DiscordConfiguration.Configuration)
        );
        builder.Services.Configure<LavalinkOptions>(
            builder.Configuration.GetSection(LavalinkOptionsConstants.SectionName)
        );

        builder.Services.AddDiscordGateway();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddDiscordHealthProbe();
        builder.Services.AddSingleton<ILinkRuleProvider, GrpcLinkRuleProvider>();
        builder.Services.AddHostedService<DiscordLinkRuleReplacer>();
        builder.Services.AddSingleton<ILavalinkNodeClient, LavalinkNodeClient>();
        builder.Services.AddYtDlpYouTube();
        builder.Services.AddSingleton<IYouTubeResolver, YouTubeResolver>();
        builder.Services.AddSingleton<DiscordPlayAudioCacheService>();
        builder.Services.AddSingleton<IDiscordTtsVoiceRelayService, DiscordTtsVoiceRelayService>();
        builder.Services.AddSingleton<ITtsHubClient, SignalRTtsHubClient>();
        builder.Services.AddSingleton<ITtsAudioBuffer, TtsAudioBuffer>();

        // Сжатие вложений: ffmpeg запускается отдельным сервисом, чтобы
        // логика сжатия проверялась тестами без бинарников на машине.
        builder.Services.AddSingleton<IFfmpegRunner, FfmpegRunner>();
        builder.Services.AddSingleton<IMediaCompressor, MediaCompressor>();

        builder.Services.AddMediaArtifactDownloader();

        builder.Services.AddHostedService(sp =>
            (DiscordTtsVoiceRelayService)sp.GetRequiredService<IDiscordTtsVoiceRelayService>()
        );
        builder.Services.AddDiscordCommandServices();

        builder.Services.AddControllers();

        configureServices?.Invoke(builder.Services);

        var app = builder.Build();

        app.UseMarsDefaults();
        app.MapControllers();

        app.MapGrpcService<MARS.Discord.Api.Grpc.DiscordMessageGrpcService>()
            .RequireAuthorization(ServiceAuthExtensionsConstants.PolicyName);
        app.MapGet("/", () => "MARS.Discord is running");

        return app;
    }

    private static async Task Main(string[] args)
    {
        var app = CreateApplication(args);

        // Миграции применяются ДО старта хоста: иначе фоновые сервисы успевают
        // обратиться к ещё не созданным таблицам (42P01).
        await app.RunMarsSchemaMigrationsAsync();

        await app.RunAsync();
    }
}
