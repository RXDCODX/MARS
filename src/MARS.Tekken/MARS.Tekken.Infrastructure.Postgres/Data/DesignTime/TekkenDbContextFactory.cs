using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace MARS.Tekken.Infrastructure.Postgres.Data.DesignTime;

public class TekkenDbContextFactory : IDesignTimeDbContextFactory<TekkenDbContext>
{
    public TekkenDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var optionsBuilder = new DbContextOptionsBuilder<TekkenDbContext>();
        var connectionString = configuration.GetConnectionString("TekkenDb");

        optionsBuilder.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "tekken")
        );

        return new TekkenDbContext(optionsBuilder.Options);
    }
}
