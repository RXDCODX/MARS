using MARS.Shared.Constants.Gateway;

namespace MARS.Shared.Constants.Gateway;

public static class SwaggerEndpointMapConstants
{
    public const string SpecPath = "/swagger/v1/swagger.json";

    /// <summary>
    /// Документ описания SignalR-хабов. Его отдают только сервисы, у которых
    /// вызван <c>AddMarsHubsSwagger</c>; у остальных запрос вернёт 404, и
    /// агрегатор просто не положит документ в кэш.
    /// </summary>
    public const string HubsSpecPath = "/swagger/hubs/swagger.json";
}
