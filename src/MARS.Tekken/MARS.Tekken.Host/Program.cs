using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Hosting.Extensions;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Tekken.Infrastructure.DependencyInjection;
using MARS.Tekken.Infrastructure.Postgres.Data;
using MARS.Tekken.Infrastructure.Postgres.DependencyInjection;

namespace MARS.Tekken.Host;

public class Program
{
    internal static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.AddMarsDefaults("MARS.Tekken", "TekkenDb");
        builder.Services.AddMarsDbContext<TekkenDbContext>(
            builder.Configuration,
            "tekken",
            "TekkenDb"
        );
        builder.Services.AddTekkenPersistence();
        builder.Services.AddMarsGrpcClient();
        builder.Services.AddDataProtection();
        builder.Services.AddTekkenIntegration();
        builder.Services.AddControllers();

        var app = builder.Build();

        app.UseMarsDefaults();
        app.MapControllers();
        app.MapGet("/", () => "MARS.Tekken is running");

        await app.RunMarsSchemaMigrationsAsync();

        await app.RunAsync();
    }
}
