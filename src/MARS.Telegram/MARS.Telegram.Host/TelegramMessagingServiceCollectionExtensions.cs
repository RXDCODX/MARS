using MARS.Telegram.Api.Rest.Grpc;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.Logging;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Infrastructure.MTProto.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.Telegram.Host;

/// <summary>
/// Messaging-часть MARS.Telegram: gRPC-приёмники admin/log/message и служба
/// случайных мемов, которой они пользуются.
/// </summary>
/// <remarks>
/// Регистрации вынесены из <see cref="Program"/> в extension, чтобы тест собирал
/// контейнер этим же кодом, а не копией регистраций: копия в тесте осталась бы
/// зелёной и после того, как прод-контейнер разучится разрешать зависимость.
/// Внешние зависимости (отправители, клиент WTelegram, загрузчик в MediaStorage)
/// регистрирует хост — здесь они только объявлены точками подключения.
/// </remarks>
public static class TelegramMessagingServiceCollectionExtensions
{
    /// <summary>Регистрирует gRPC-адаптеры Telegram и <see cref="IRandomMemService"/>.</summary>
    public static IServiceCollection AddTelegramMessagingServices(this IServiceCollection services)
    {
        services.AddSingleton<TelegramLogRateLimiter>(sp => new TelegramLogRateLimiter(
            sp.GetRequiredService<IOptions<TelegramConfiguration>>().Value.LogRateLimitPerMinute
        ));

        // Служба случайных мемов — одновременно фоновая служба и IRandomMemService
        // для gRPC-адаптера (включение и выключение через SetRandomMemEnabled).
        // Регистрации обязаны смотреть на один экземпляр: две независимые копии
        // означали бы, что gRPC переключает флаг у объекта, чей цикл никто не
        // запускал, а работающий цикл о переключении не узнает.
        services.AddSingleton<TelegramRandomMemService>();
        services.AddSingleton<IRandomMemService>(sp =>
            sp.GetRequiredService<TelegramRandomMemService>()
        );
        services.AddHostedService(sp => sp.GetRequiredService<TelegramRandomMemService>());

        // Адаптеры транспарентны: собственных зависимостей сверх Application-портов
        // у них нет. Для TelegramMessageGrpcService фабрика нужна явно — у него
        // несколько публичных конструкторов с одинаковым числом параметров, и
        // выбор контейнера по самому длинному не гарантирует нужный порядок.
        services.AddTransient<TelegramAdminGrpcService>();
        services.AddTransient<TelegramLogGrpcService>();
        services.AddTransient<TelegramMessageGrpcService>(sp => new TelegramMessageGrpcService(
            sp.GetRequiredService<ITelegramMessageSender>(),
            sp.GetRequiredService<ITelegramMediaSender>(),
            sp.GetRequiredService<IGooglePhotosAuthService>(),
            sp.GetRequiredService<IRandomMemService>(),
            sp.GetRequiredService<IWTelegramClientService>(),
            sp.GetRequiredService<ITelegramWhitelistService>(),
            sp.GetRequiredService<IOptions<TelegramConfiguration>>(),
            sp.GetRequiredService<ILogger<TelegramMessageGrpcService>>()
        ));

        return services;
    }
}
