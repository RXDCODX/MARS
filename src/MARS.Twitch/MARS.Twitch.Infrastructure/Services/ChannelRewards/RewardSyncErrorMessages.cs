using Grpc.Core;

namespace MARS.Twitch.Infrastructure.Services.ChannelRewards;

internal static class RewardSyncErrorMessages
{
    private const int MaxDetailLength = 500;

    internal static string ForRewardDefinitions(RpcException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var remedy = exception.StatusCode switch
        {
            StatusCode.Unavailable =>
                "Проверьте, что MARS.Alerts запущен и доступен по gRPC. Настройка Grpc:Endpoints:Alerts "
                    + "должна указывать на gRPC-порт (в Docker — http://alerts:8081, локально — "
                    + "http://localhost:6037), а не на HTTP-порт 8080.",
            StatusCode.Unimplemented =>
                "Обновите MARS.Alerts до версии с методом GetRewardDefinitions и перезапустите MARS.Twitch.",
            StatusCode.Unauthenticated or StatusCode.PermissionDenied =>
                "Проверьте ServiceAuth:ApiKey в MARS.Twitch и MARS.Alerts: значения должны совпадать.",
            StatusCode.DeadlineExceeded =>
                "Проверьте логи и нагрузку MARS.Alerts; после восстановления сервиса повторите синхронизацию.",
            StatusCode.Internal =>
                "Проверьте логи MARS.Alerts: метод GetRewardDefinitions завершился внутренней ошибкой.",
            _ => "Проверьте логи MARS.Alerts и MARS.Twitch, затем повторите синхронизацию.",
        };

        var message =
            $"Не удалось получить определения наград из MARS.Alerts по gRPC: {exception.StatusCode}. {remedy}";
        var detail = NormalizeDetail(exception.Status.Detail);
        return string.IsNullOrEmpty(detail) ? message : $"{message} Подробности: {detail}";
    }

    private static string NormalizeDetail(string? detail)
    {
        if (string.IsNullOrWhiteSpace(detail))
        {
            return string.Empty;
        }

        var normalized = string.Join(
            ' ',
            detail.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        );
        return normalized.Length <= MaxDetailLength
            ? normalized
            : $"{normalized[..(MaxDetailLength - 3)]}...";
    }
}
