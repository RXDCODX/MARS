using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Constants.Platform;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MARS.Platform.Infrastructure.Hosting.HealthChecks;

public static class HealthCheckExtensions
{
    /// <summary>
    /// Health checks сервиса.
    /// </summary>
    /// <param name="configuration">Конфигурация сервиса.</param>
    /// <param name="connectionName">
    /// Имя строки подключения проверяемой базы. Сервисы без своей базы
    /// (Gateway, Commands, Discord, OBS, TTS) передают null — тогда проверка
    /// postgresql не регистрируется вовсе, иначе compose-анкер раздал бы всем
    /// DefaultConnection и readiness «зелёной» без всякой базы.
    /// </param>
    public static IServiceCollection AddMarsHealthChecks(
        this IServiceCollection services,
        IConfiguration configuration,
        string? connectionName
    )
    {
        var builder = services.AddHealthChecks();

        var connString = connectionName is null
            ? null
            : MarsConnectionStringResolver.Resolve(configuration, connectionName);

        if (!string.IsNullOrEmpty(connString))
        {
            builder.AddNpgSql(connString, name: "postgresql", tags: ["ready", "db"]);
        }

        var rabbitHost = configuration[$"{RabbitMqOptionsConstants.SectionName}:Host"];

        if (!string.IsNullOrEmpty(rabbitHost))
        {
            var rabbitOptions = RabbitMqConnectionFactory.CreateOptions(configuration);
            // Фабрика регистрации зовётся на каждый прогон проверки, поэтому
            // экземпляр один на процесс — иначе кэш AMQP-соединения терялся бы.
            var rabbitHealthCheck = new RabbitMqHealthCheck(rabbitOptions);

            builder.Add(
                new HealthCheckRegistration(
                    "rabbitmq",
                    _ => rabbitHealthCheck,
                    failureStatus: HealthStatus.Unhealthy,
                    tags: ["ready", "rabbitmq"]
                )
            );
        }

        return services;
    }
}
