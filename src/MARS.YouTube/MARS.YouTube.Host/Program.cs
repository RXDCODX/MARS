using System.Diagnostics.CodeAnalysis;
using MARS.Platform.Infrastructure.Hosting.Extensions;
using MARS.YouTube.Infrastructure.YtDlp.Extensions;

namespace MARS.YouTube.Host;

[ExcludeFromCodeCoverage]
public class Program
{
    private static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Сервис без своей БД и без RabbitMQ-публикаций: единственная внешняя
        // зависимость — бинарь yt-dlp и сеть до YouTube.
        builder.AddMarsDefaults("MARS.YouTube");
        builder.Services.AddControllers();
        builder.Services.AddYouTubeYtDlp(builder.Configuration);

        var app = builder.Build();

        app.UseMarsDefaults();
        app.MapControllers();
        app.MapGet("/", () => "MARS.YouTube is running");

        await app.RunAsync();
    }
}
