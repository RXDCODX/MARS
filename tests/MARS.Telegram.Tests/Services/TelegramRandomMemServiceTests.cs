using System.Reflection;
using MARS.Platform.Infrastructure.Grpc.Admin;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Constants.Telegram;
using MARS.Shared.Kernel.Observability;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Infrastructure.MTProto.PrivateChannelsResender;
using MARS.Telegram.Infrastructure.MTProto.Services;
using MARS.Telegram.Infrastructure.Postgres.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Служба случайных мемов не должна оставлять необработанный
/// <see cref="OperationCanceledException"/> в fire-and-forget инициализации при
/// остановке хоста, а пауза ленты должна сохраняться через переопределение Admin.
/// </summary>
public class TelegramRandomMemServiceTests
{
    [Fact]
    public async Task ConnectAsync_CompletesNormally_WhenCancelled()
    {
        var provider = new Mock<IWTelegramChannelClientProvider>();
        provider
            .Setup(clientProvider => clientProvider.GetClientAsync(It.IsAny<CancellationToken>()))
            .Returns(
                (CancellationToken token) =>
                    Task.FromException<IWTelegramChannelClient>(
                        new OperationCanceledException(token)
                    )
            );
        var serviceProvider = new Mock<IServiceProvider>();
        serviceProvider.Setup(sp => sp.GetService(typeof(ChatDbContext))).Returns((object?)null);
        var scope = new Mock<IServiceScope>();
        scope.SetupGet(item => item.ServiceProvider).Returns(serviceProvider.Object);
        var scopeFactory = new Mock<IServiceScopeFactory>();
        scopeFactory.Setup(factory => factory.CreateScope()).Returns(scope.Object);

        using var service = new TelegramRandomMemService(
            NullLogger<TelegramRandomMemService>.Instance,
            provider.Object,
            Options.Create(new TelegramConfiguration { RandomMemChannelIds = [123] }),
            scopeFactory.Object,
            Mock.Of<IMemoryMediaUploader>(),
            Mock.Of<IHostApplicationLifetime>(),
            Mock.Of<IConstantsProvider>(),
            Mock.Of<IBusinessActivityLogger>()
        );
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var method = typeof(TelegramRandomMemService).GetMethod(
            "ConnectAsync",
            BindingFlags.Instance | BindingFlags.NonPublic
        )!;

        var task = (Task)method.Invoke(service, [cts.Token])!;

        await task;
        provider.Verify(clientProvider => clientProvider.GetClientAsync(cts.Token), Times.Once);
    }

    /// <summary>
    /// Лента читает константу при каждом обращении, а переключение сохраняется
    /// в переопределении Admin RANDOM_MEME_ONLINE_IS_STOP и применяется локально.
    /// </summary>
    [Fact]
    public async Task EnabledStateComesFromConstantUntilSessionToggle()
    {
        var constants = new FakeConstantsProvider();
        constants.Set(TelegramSettingsKeys.RandomMemOnlineIsStop, "true");
        var admin = new Mock<IAdminConstantOverrideApi>();
        var applier = new Mock<IConstantsOverrideApplier>();
        applier
            .Setup(target =>
                target.Apply(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())
            )
            .Callback(
                (string key, string value, string _) =>
                {
                    constants.Set(key, value);
                }
            );
        using var service = CreateService(constants, admin.Object, applier.Object);
        var cancellationToken = TestContext.Current.CancellationToken;

        Assert.False(service.IsEnabled);

        Assert.True(await service.SetEnabledAsync(true, cancellationToken));
        Assert.True(service.IsEnabled);
        admin.Verify(
            api =>
                api.SetOverrideAsync(
                    TelegramSettingsKeys.RandomMemOnlineIsStop,
                    "false",
                    null,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );

        constants.Set(TelegramSettingsKeys.RandomMemOnlineIsStop, "false");
        Assert.True(service.IsEnabled);

        Assert.False(await service.SetEnabledAsync(false, cancellationToken));
        Assert.False(service.IsEnabled);
        admin.Verify(
            api =>
                api.SetOverrideAsync(
                    TelegramSettingsKeys.RandomMemOnlineIsStop,
                    "true",
                    null,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task AdminFailureFallsBackToSessionAndLogsKeyOnly()
    {
        var constants = new FakeConstantsProvider();
        constants.Set(TelegramSettingsKeys.RandomMemOnlineIsStop, "true");
        var admin = new Mock<IAdminConstantOverrideApi>();
        admin
            .Setup(api =>
                api.SetOverrideAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new InvalidOperationException("secret-value"));
        var logger = new Mock<ILogger<TelegramRandomMemService>>();
        using var service = CreateService(constants, admin.Object, logger: logger.Object);

        Assert.True(await service.SetEnabledAsync(true, TestContext.Current.CancellationToken));
        Assert.True(service.IsEnabled);
        Assert.Equal("true", constants.Get(TelegramSettingsKeys.RandomMemOnlineIsStop));
        logger.Verify(
            target =>
                target.Log(
                    LogLevel.Warning,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>(
                        (state, _) =>
                            state
                                .ToString()!
                                .Contains(
                                    TelegramSettingsKeys.RandomMemOnlineIsStop,
                                    StringComparison.Ordinal
                                )
                            && !state.ToString()!.Contains("secret-value", StringComparison.Ordinal)
                    ),
                    It.IsAny<Exception?>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()
                ),
            Times.Once
        );
    }

    private static TelegramRandomMemService CreateService(
        IConstantsProvider constants,
        IAdminConstantOverrideApi? adminOverrides = null,
        IConstantsOverrideApplier? overrideApplier = null,
        ILogger<TelegramRandomMemService>? logger = null
    ) =>
        new(
            logger ?? NullLogger<TelegramRandomMemService>.Instance,
            Mock.Of<IWTelegramChannelClientProvider>(),
            Options.Create(new TelegramConfiguration()),
            Mock.Of<IServiceScopeFactory>(),
            Mock.Of<IMemoryMediaUploader>(),
            Mock.Of<IHostApplicationLifetime>(),
            constants,
            Mock.Of<IBusinessActivityLogger>(),
            adminOverrides,
            overrideApplier
        );
}
