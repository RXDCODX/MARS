using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace MARS.YouTube.Infrastructure.Postgres.Data.DesignTime;

public class YouTubeCookiesDbContextFactory : IDesignTimeDbContextFactory<YouTubeCookiesDbContext>
{
    public YouTubeCookiesDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var optionsBuilder = new DbContextOptionsBuilder<YouTubeCookiesDbContext>();
        var connectionString = configuration.GetConnectionString("YouTubeCookiesDb");
        optionsBuilder.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "youtube")
        );

        return new YouTubeCookiesDbContext(optionsBuilder.Options);
    }
}
