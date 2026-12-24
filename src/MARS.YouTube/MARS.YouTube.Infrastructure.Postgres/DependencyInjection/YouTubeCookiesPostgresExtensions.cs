using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.Postgres.Data;
using MARS.YouTube.Infrastructure.Postgres.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static MARS.Shared.Constants.YouTube.YouTubeCookiesPostgresExtensionsConstants;

namespace MARS.YouTube.Infrastructure.Postgres.DependencyInjection;

public static class YouTubeCookiesPostgresExtensions
{
    public static IServiceCollection AddYouTubeCookiesPostgres(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var connectionString = MarsConnectionStringResolver.Resolve(configuration, ConnectionName);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddSingleton<IManagedCookieStore, UnconfiguredManagedCookieStore>();
            services.TryAddSingleton<ICookieProbeTargetStore, UnconfiguredCookieProbeTargetStore>();
            services.TryAddSingleton<
                ICookieUserscriptStateStore,
                UnconfiguredCookieUserscriptStateStore
            >();
            services.TryAddSingleton<ICookieProbeStateStore, UnconfiguredCookieProbeStateStore>();
            return services;
        }

        services.AddDbContextFactory<YouTubeCookiesDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", "youtube")
            )
        );
        services.TryAddSingleton<YouTubeCookiesMigrationRunner>();
        services.AddSingleton<IManagedCookieStore, PostgresManagedCookieStore>();
        services.AddSingleton<ICookieUserscriptStore, PostgresCookieUserscriptStore>();
        services.AddSingleton<ICookieEventStore, PostgresCookieEventStore>();
        services.AddSingleton<ICookieProbeTargetStore, PostgresCookieProbeTargetStore>();
        services.AddSingleton<ICookieUserscriptStateStore, PostgresCookieUserscriptStateStore>();
        services.AddSingleton<ICookieProbeStateStore, PostgresCookieProbeStateStore>();

        return services;
    }
}
