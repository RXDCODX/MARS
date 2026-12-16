using System.Diagnostics.CodeAnalysis;
using MARS.Commands.Application.Services;
using MARS.Commands.Application.Services.TekkenFrameData;
using MARS.Commands.Infrastructure.Postgres.Data;
using MARS.Commands.Infrastructure.Postgres.Repositories;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.Commands.Infrastructure.Postgres;

[ExcludeFromCodeCoverage]
public static class CommandsPersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddCommandsPersistence(this IServiceCollection services)
    {
        services.AddScoped<ICommandExecutionRepository, CommandExecutionRepository>();
        services.AddScoped<ICommandOutboxRepository, CommandOutboxRepository>();
        services.AddScoped<ITekkenFrameDataRepository, TekkenFrameDataRepository>();
        return services;
    }
}
