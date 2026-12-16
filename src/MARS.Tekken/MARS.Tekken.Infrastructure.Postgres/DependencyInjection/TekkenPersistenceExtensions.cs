using MARS.Tekken.Application.Ports;
using MARS.Tekken.Infrastructure.Postgres.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Tekken.Infrastructure.Postgres.DependencyInjection;

public static class TekkenPersistenceExtensions
{
    public static IServiceCollection AddTekkenPersistence(this IServiceCollection services)
    {
        services.AddSingleton<ITekkenRepository, TekkenRepository>();
        return services;
    }
}
