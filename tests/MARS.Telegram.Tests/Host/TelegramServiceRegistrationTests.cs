using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Kernel.Observability;
using MARS.Telegram.Api.Rest.Grpc;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Host;
using MARS.Telegram.Infrastructure.MTProto.PrivateChannelsResender;
using MARS.Telegram.Infrastructure.MTProto.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;

namespace MARS.Telegram.Tests.Host;

/// <summary>
/// Контейнер прод-регистраций messaging-адаптеров Telegram.
/// </summary>
/// <remarks>
/// Собирается тем же extension, что вызывает <c>Program.cs</c>: копия регистраций
/// в тесте осталась бы зелёной и после того, как прод разучился разрешать
/// зависимость. Именно так пропал <see cref="IRandomMemService"/>: служба была
/// зарегистрирована только как hosted, а фабрика gRPC-адаптера требовала
/// интерфейс. Сборка контейнера в Production этого не проверяет
/// (<c>ValidateOnBuild</c> выключен), и первый же вызов любого метода
/// <see cref="TelegramMessageGrpcService"/> отдавал клиенту
/// <c>Unknown / "Exception was thrown by handler."</c>.
/// </remarks>
public class TelegramServiceRegistrationTests
{
    [Fact]
    public void MessagingAdaptersResolveFromTheirOwnRegistrations()
    {
        using var provider = BuildProvider();

        // Адаптеры живут в request-scope: TelegramMessageGrpcService тянет
        // scoped IGooglePhotosAuthService, и ValidateScopes это подтверждает.
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<TelegramMessageGrpcService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<TelegramAdminGrpcService>());
    }

    [Fact]
    public void RandomMemHostedServiceAndGrpcAdapterShareOneInstance()
    {
        using var provider = BuildProvider();

        var randomMem = provider.GetRequiredService<IRandomMemService>();
        var hosted = provider
            .GetServices<IHostedService>()
            .OfType<TelegramRandomMemService>()
            .Single();

        // Два экземпляра означали бы, что gRPC переключает флаг у объекта, чей
        // фоновый цикл никто не запускал, а работающий цикл о переключении не знает.
        Assert.Same(randomMem, hosted);
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.Configure<TelegramConfiguration>(_ => { });

        // Внешние границы сервиса: сеть, MTProto и MediaStorage. Тесту они не
        // нужны ни в каком виде, кроме разрешения конструктора.
        services.AddSingleton(Mock.Of<IWTelegramChannelClientProvider>());
        services.AddSingleton(Mock.Of<ITelegramMessageSender>());
        services.AddSingleton(Mock.Of<ITelegramMediaSender>());
        services.AddScoped(_ => Mock.Of<IGooglePhotosAuthService>());
        services.AddSingleton(Mock.Of<IWTelegramClientService>());
        services.AddSingleton(Mock.Of<ITelegramWhitelistService>());
        services.AddSingleton(Mock.Of<IMemoryMediaUploader>());
        services.AddSingleton(Mock.Of<IHostApplicationLifetime>());
        services.AddSingleton(Mock.Of<IConstantsProvider>());
        services.AddSingleton(Mock.Of<IBusinessActivityLogger>());

        services.AddTelegramMessagingServices();

        return services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }
        );
    }
}
