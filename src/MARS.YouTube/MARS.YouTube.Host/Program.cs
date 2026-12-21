using System.Diagnostics.CodeAnalysis;
using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Hosting.Extensions;
using MARS.YouTube.Api.Rest.Controllers;
using MARS.YouTube.Api.Rest.RateLimiting;
using MARS.YouTube.Infrastructure.Postgres.DependencyInjection;
using MARS.YouTube.Infrastructure.YtDlp.Extensions;
using Microsoft.AspNetCore.DataProtection;

namespace MARS.YouTube.Host;

[ExcludeFromCodeCoverage]
public class Program
{
    internal static WebApplication CreateApplication(
        string[] args,
        Action<IServiceCollection>? configureServices = null
    )
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddMarsDefaults("MARS.YouTube");

        // Ключи Data Protection для шифрования managed cookies. Каталог задан
        // окружением и смонтирован отдельным persistent volume; без пути ключи
        // живут только в памяти процесса и теряются при рестарте.
        var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"];
        if (!string.IsNullOrWhiteSpace(dataProtectionKeysPath))
        {
            var dataProtectionKeysDirectory = new DirectoryInfo(dataProtectionKeysPath);
            dataProtectionKeysDirectory.Create();
            builder
                .Services.AddDataProtection()
                .SetApplicationName("MARS.YouTube")
                .PersistKeysToFileSystem(dataProtectionKeysDirectory);
        }
        else
        {
            builder.Services.AddDataProtection();
        }

        builder.Services.AddControllers().AddApplicationPart(typeof(YouTubeController).Assembly);
        builder.Services.AddMarsGrpcClient();
        builder.Services.AddYouTubeYtDlp(builder.Configuration);
        builder.Services.AddYouTubeCookiesPostgres(builder.Configuration);
        builder.Services.AddYouTubeCookieRateLimiting(builder.Configuration);
        configureServices?.Invoke(builder.Services);

        var app = builder.Build();

        app.UseRouting();
        app.UseMarsDefaults();
        app.UseRateLimiter();
        app.MapControllers();
        app.MapGet("/", () => "MARS.YouTube is running");

        return app;
    }

    private static async Task Main(string[] args)
    {
        var app = CreateApplication(args);

        await app.RunAsync();
    }
}
