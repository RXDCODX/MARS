using MARS.Shared.Constants.Platform;

namespace MARS.Shared.Constants.Platform;

public static class DevInfrastructureTargetResolverConstants
{
    /// <summary>Имя службы postgres в compose.</summary>
    public const string PostgresService = "postgres";

    /// <summary>Имя службы брокера в compose.</summary>
    public const string RabbitMqService = "rabbitmq";

    /// <summary>Имя службы трейсов в compose.</summary>
    public const string TempoService = "tempo";
}
