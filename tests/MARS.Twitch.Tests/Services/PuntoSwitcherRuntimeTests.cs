using System.Reflection;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Infrastructure.Services.PuntoSwitcher;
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
    public async Task ToggleFilterLogsActivity()
    {
        var activity = new Mock<IBusinessActivityLogger>();
        var service = Create(activity.Object);

        var enabled = await service.ToggleFilterAsync(TestContext.Current.CancellationToken);

        Assert.False(enabled);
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

    private PuntoSwitcherService Create(IBusinessActivityLogger? activity = null) =>
        new(Mock.Of<ITwitchClient>(), PassingValidationService.Instance, _constants, activity);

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
