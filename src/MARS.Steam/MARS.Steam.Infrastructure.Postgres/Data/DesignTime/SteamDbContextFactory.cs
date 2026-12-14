using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace MARS.Steam.Infrastructure.Postgres.Data.DesignTime;

/// <summary>
/// Фабрика контекста только для инструментов EF Core (<c>dotnet ef</c>).
/// </summary>
/// <remarks>
/// Схема <c>steam</c> объявлена в коде, поэтому собранному приложению хватает
/// строки подключения; инструментам, которые не запускают <c>Program</c>, нужен
/// отдельный вход.
/// </remarks>
public class SteamDbContextFactory : IDesignTimeDbContextFactory<SteamDbContext>
{
    public SteamDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var optionsBuilder = new DbContextOptionsBuilder<SteamDbContext>();
        var connectionString = configuration.GetConnectionString("SteamDb");

        optionsBuilder.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "steam")
        );

        return new SteamDbContext(optionsBuilder.Options);
    }
}
