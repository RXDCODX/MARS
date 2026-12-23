using System.Reflection;
using MARS.Platform.Infrastructure.Grpc.Admin;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Infrastructure.Services.PuntoSwitcher;
using Microsoft.Extensions.Logging;
using Moq;
using TwitchLib.Client.Events;
using TwitchLib.Client.Interfaces;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// PuntoSwitcher на живом клиенте Twitch.
///
/// Сервис молча переписывает сообщения чата, поэтому проверяются две вещи, которые
/// не видны в тестах самого преобразования: состояние фильтра действительно
/// берётся из общих констант (и меняется без перезапуска), а отказ валидации
/// (чёрный список, другой канал) не приводит к правке сообщения.
/// </summary>
public class PuntoSwitcherRuntimeTests
{
    private readonly FakeConstantsProvider _constants = new();

    [Fact]
    public async Task ToggleFilterLogsActivityAndPersistsOverride()
    {
        var activity = new Mock<IBusinessActivityLogger>();
        var admin = new Mock<IAdminConstantOverrideApi>();
        var applier = CreateApplier();
        var service = Create(
            activity.Object,
            adminOverrides: admin.Object,
            overrideApplier: applier.Object
        );

        var enabled = await service.ToggleFilterAsync(TestContext.Current.CancellationToken);

        Assert.False(enabled);
        Assert.False(service.IsFilterEnabled);
        admin.Verify(
            api =>
                api.SetOverrideAsync(
                    TwitchSettingsKeys.PuntoSwitcherFilterEnabled,
                    "false",
                    null,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        applier.Verify(
            applierService =>
                applierService.Apply(
                    TwitchSettingsKeys.PuntoSwitcherFilterEnabled,
                    "false",
                    "updated"
                ),
            Times.Once
        );
        activity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "punto-switcher"
                        && entry.Action == "filter-toggled"
                        && entry.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
    }

    /// <summary>
    /// Выключатель живёт в общих константах, и сервис обязан его уважать:
    /// иначе отключённый фильтр снова включался бы при каждом перезапуске.
    /// </summary>
    [Fact]
    public async Task FilterFlagIsReadFromConstants()
    {
        _constants.Set(TwitchSettingsKeys.PuntoSwitcherFilterEnabled, "false");
        var service = Create();

        await ExecuteAsync(service);

        Assert.False(service.IsFilterEnabled);
    }

    /// <summary>
    /// Значение читается при каждом обращении: переопределение из Admin
    /// действует без перезапуска сервиса.
    /// </summary>
    [Fact]
    public void ChangedConstantIsVisibleWithoutRestart()
    {
        _constants.Set(TwitchSettingsKeys.PuntoSwitcherFilterEnabled, "false");
        var service = Create();

        Assert.False(service.IsFilterEnabled);

        _constants.Set(TwitchSettingsKeys.PuntoSwitcherFilterEnabled, "true");

        Assert.True(service.IsFilterEnabled);
    }

    [Fact]
    public async Task AdminFailureFallsBackToSessionAndLogsKeyOnly()
    {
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
        var logger = new Mock<ILogger<PuntoSwitcherService>>();
        var service = Create(adminOverrides: admin.Object, logger: logger.Object);

        var enabled = await service.ToggleFilterAsync(TestContext.Current.CancellationToken);

        Assert.False(enabled);
        Assert.False(service.IsFilterEnabled);
        Assert.Null(_constants.Get(TwitchSettingsKeys.PuntoSwitcherFilterEnabled));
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
                                    TwitchSettingsKeys.PuntoSwitcherFilterEnabled,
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

    /// <summary>
    /// Выключенный фильтр не трогает сообщения вовсе.
    /// </summary>
    [Fact]
    public async Task DisabledFilterKeepsMessage()
    {
        _constants.Set(TwitchSettingsKeys.PuntoSwitcherFilterEnabled, "false");
        var service = Create();
        await ExecuteAsync(service);

        var args = PassingValidationService.Message("ghbdtn");
        await OnMessageReceived(service, args);

        Assert.Equal("ghbdtn", args.ChatMessage.Message);
    }

    /// <summary>
    /// Включённый фильтр исправляет опечатку раскладки прямо в сообщении чата —
    /// именно это он и делает на стриме.
    /// </summary>
    [Fact]
    public async Task EnabledFilterRewritesMessage()
    {
        _constants.Set(TwitchSettingsKeys.PuntoSwitcherFilterEnabled, "true");
        var service = Create();
        await ExecuteAsync(service);

        var args = PassingValidationService.Message("ghbdtn");
        await OnMessageReceived(service, args);

        Assert.Equal("привет", args.ChatMessage.Message);
    }

    /// <summary>
    /// Отклонённое валидацией сообщение остаётся как есть: иначе фильтр правил бы
    /// сообщения, которые не должен трогать.
    /// </summary>
    [Fact]
    public async Task RejectedMessageIsNotRewritten()
    {
        _constants.Set(TwitchSettingsKeys.PuntoSwitcherFilterEnabled, "true");
        var service = new PuntoSwitcherService(
            Mock.Of<ITwitchClient>(),
            PassingValidationService.Rejecting("сообщение в чёрном списке"),
            _constants,
            Mock.Of<IBusinessActivityLogger>()
        );
        await ExecuteAsync(service);

        var args = PassingValidationService.Message("ghbdtn");
        await OnMessageReceived(service, args);

        Assert.Equal("ghbdtn", args.ChatMessage.Message);
    }

    private Mock<IConstantsOverrideApplier> CreateApplier()
    {
        var applier = new Mock<IConstantsOverrideApplier>();
        applier
            .Setup(target =>
                target.Apply(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())
            )
            .Callback(
                (string key, string value, string _) =>
                {
                    _constants.Set(key, value);
                }
            );
        return applier;
    }

    private PuntoSwitcherService Create(
        IBusinessActivityLogger? activity = null,
        IAdminConstantOverrideApi? adminOverrides = null,
        IConstantsOverrideApplier? overrideApplier = null,
        ILogger<PuntoSwitcherService>? logger = null
    ) =>
        new(
            Mock.Of<ITwitchClient>(),
            PassingValidationService.Instance,
            _constants,
            activity,
            adminOverrides,
            overrideApplier,
            logger
        );

    private static Task ExecuteAsync(PuntoSwitcherService service)
    {
        var method = typeof(PuntoSwitcherService).GetMethod(
            "ExecuteAsync",
            BindingFlags.Instance | BindingFlags.NonPublic
        )!;

        return (Task)method.Invoke(service, [TestContext.Current.CancellationToken])!;
    }

    private static Task OnMessageReceived(PuntoSwitcherService service, OnMessageReceivedArgs args)
    {
        var method = typeof(PuntoSwitcherService).GetMethod(
            "OnMessageReceived",
            BindingFlags.Instance | BindingFlags.NonPublic
        )!;

        return (Task)method.Invoke(service, [null, args])!;
    }
}
