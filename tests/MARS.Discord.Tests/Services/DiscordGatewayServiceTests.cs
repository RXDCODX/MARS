using System.Reflection;
using DSharpPlus;
using DSharpPlus.EventArgs;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Host;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using DiscordConfig = MARS.Discord.Application.Configuration.DiscordConfiguration;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Подключение к Discord и рассылка событий зарегистрированным обработчикам.
///
/// Подключение к самому Discord не проверяется: оно уходит в сеть, и тест
/// проходил бы или падал в зависимости от доступности внешнего API. Проверяется
/// то, что от него не зависит: отказ без токена, безопасная остановка без
/// подключения и главное — один упавший обработчик не роняет остальные, иначе
/// сломанная фича глушила бы все события бота.
/// </summary>
public class DiscordGatewayServiceTests
{
    private readonly List<string> _calls = [];
    private readonly Mock<IBusinessActivityLogger> _activities = new();
    private readonly DiscordGatewayService _service;

    public DiscordGatewayServiceTests() => _service = Create(string.Empty, _activities.Object);

    [Fact]
    public async Task InvalidVoiceJoinIsLoggedAsRejected()
    {
        var result = await _service.JoinVoiceChannelAsync(
            0,
            10,
            TestContext.Current.CancellationToken
        );

        Assert.Null(result);
        _activities.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "discord-voice"
                        && entry.Action == "join-failed"
                        && entry.Outcome == BusinessActivityOutcome.Rejected
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task MissingTokenDisablesIntegration()
    {
        await _service.StartAsync(TestContext.Current.CancellationToken);

        Assert.False(_service.IsConnected);
        Assert.Null(_service.Client);

        var status = _service.GetGatewayStatus();
        Assert.Equal(DiscordGatewayConnectionState.Faulted, status.State);
        Assert.Equal("token-missing", status.LastDisconnectReason);
        Assert.NotNull(status.LastError);
        _activities.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "discord-bot"
                        && entry.Action == "token-invalid"
                        && entry.Outcome == BusinessActivityOutcome.Failed
                    )
                ),
            Times.Once
        );
        Assert.Null(await _service.EnsureConnectedAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StopWithoutConnectionIsSafe()
    {
        await _service.StopAsync(TestContext.Current.CancellationToken);

        Assert.False(_service.IsConnected);
    }

    /// <summary>
    /// Новые запросы голосового состояния не должны падать без клиента: сервис
    /// живёт и до подключения, а выход из канала вызывается из обработчиков.
    /// </summary>
    [Fact]
    public async Task VoiceStateQueriesAreSafeWithoutClient()
    {
        Assert.Null(_service.GetUserVoiceChannelId(42));
        Assert.Null(_service.GetGuildIdWithChannel(99));

        await _service.SendVoiceLeaveAsync(1, TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Без канала или текста сообщение не отправляется: в Discord есть канал 0
    /// (системный), и отправка туда ушла бы в пустоту.
    /// </summary>
    [Theory]
    [InlineData(0UL, "текст")]
    [InlineData(123UL, "")]
    public async Task InvalidParametersAreRejected(ulong channelId, string message)
    {
        var result = await _service.SendMessageAsync(
            channelId,
            message,
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
    }

    /// <summary>
    /// Статус, API и фоновое подключение должны обслуживать один экземпляр:
    /// две регистрации создавали второй, никогда не подключённый клиент, и
    /// эндпоинт каналов отвечал пустым списком при работающем боте.
    /// </summary>
    [Fact]
    public void GatewayInterfacesResolveToSingleInstance()
    {
        var services = new ServiceCollection();
        services.AddOptions();
        services.AddLogging();
        services.AddSingleton(Mock.Of<IBusinessActivityLogger>());
        services.AddDiscordGateway();

        using var provider = services.BuildServiceProvider();
        var gateway = provider.GetRequiredService<DiscordGatewayService>();

        Assert.Same(gateway, provider.GetRequiredService<IDiscordGatewayService>());
        Assert.Same(gateway, provider.GetRequiredService<IDiscordGatewayStatus>());
        Assert.Same(
            gateway,
            provider
                .GetServices<IHostedService>()
                .Single(service => service is DiscordGatewayService)
        );
    }

    /// <summary>
    /// Без подключения список каналов пуст, а не падает: эндпоинт вызывается
    /// и до старта бота.
    /// </summary>
    [Fact]
    public async Task GuildChannelsAreEmptyWithoutClient()
    {
        Assert.Empty(
            await _service.ListGuildTextChannelsAsync(TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task MessageHandlersAreInvoked()
    {
        _service.RegisterMessageCreatedHandler(
            (_, _) =>
            {
                _calls.Add("message");
                return Task.CompletedTask;
            }
        );

        await InvokeAsync("HandleMessageCreatedAsync");

        Assert.Equal(["message"], _calls);
    }

    [Fact]
    public async Task VoiceStateHandlersAreInvoked()
    {
        _service.RegisterVoiceStateUpdatedHandler(
            (_, _) =>
            {
                _calls.Add("voice");
                return Task.CompletedTask;
            }
        );

        await InvokeAsync("HandleVoiceStateUpdatedAsync");

        Assert.Equal(["voice"], _calls);
    }

    [Fact]
    public async Task InteractionHandlersAreInvoked()
    {
        _service.RegisterInteractionCreatedHandler(
            (_, _) =>
            {
                _calls.Add("interaction");
                return Task.CompletedTask;
            }
        );

        await InvokeAsync("HandleInteractionCreatedAsync");

        Assert.Equal(["interaction"], _calls);
    }

    [Fact]
    public async Task ComponentInteractionHandlersAreInvoked()
    {
        _service.RegisterComponentInteractionCreatedHandler(
            (_, _) =>
            {
                _calls.Add("component");
                return Task.CompletedTask;
            }
        );

        await InvokeAsync("HandleComponentInteractionCreatedAsync");

        Assert.Equal(["component"], _calls);
    }

    /// <summary>
    /// Упавший обработчик не должен глушить следующий: иначе одна сломанная
    /// команда отключала бы все остальные команды бота.
    /// </summary>
    [Fact]
    public async Task FailingHandlerDoesNotStopOthers()
    {
        _service.RegisterMessageCreatedHandler(
            (_, _) => throw new InvalidOperationException("сломано")
        );
        _service.RegisterMessageCreatedHandler(
            (_, _) =>
            {
                _calls.Add("второй");
                return Task.CompletedTask;
            }
        );

        await InvokeAsync("HandleMessageCreatedAsync");

        Assert.Equal(["второй"], _calls);
    }

    [Fact]
    public async Task EventWithoutHandlersDoesNotThrow()
    {
        await InvokeAsync("HandleMessageCreatedAsync");
        await InvokeAsync("HandleVoiceStateUpdatedAsync");
        await InvokeAsync("HandleInteractionCreatedAsync");
        await InvokeAsync("HandleComponentInteractionCreatedAsync");
    }

    /// <summary>
    /// Обработчики рассылаются копией списка: добавление нового во время рассылки
    /// не должно ломать перебор уже зарегистрированных.
    /// </summary>
    [Fact]
    public async Task HandlerRegisteredDuringDispatchDoesNotBreakTheLoop()
    {
        _service.RegisterMessageCreatedHandler(
            (_, _) =>
            {
                _calls.Add("первый");
                _service.RegisterMessageCreatedHandler(
                    (_, _) =>
                    {
                        _calls.Add("добавленный");
                        return Task.CompletedTask;
                    }
                );

                return Task.CompletedTask;
            }
        );

        await InvokeAsync("HandleMessageCreatedAsync");

        Assert.Equal(["первый"], _calls);
    }

    /// <summary>
    /// «Бот уже ответил» определяется ссылкой на сообщение от самого бота:
    /// именно так ответ приходит из истории Discord.
    /// </summary>
    [Fact]
    public void OwnReplyIsDetectedByReference()
    {
        Assert.True(DiscordGatewayService.IsOwnReply([History(2, reference: 1)], 1));
    }

    /// <summary>
    /// Одинаковый текст без ссылки на исходное сообщение ответом не считается:
    /// ту же ссылку в канале публикуют и заново, не отвечая на старое.
    /// </summary>
    [Fact]
    public void SameTextWithoutReferenceIsNotOwnReply()
    {
        Assert.False(DiscordGatewayService.IsOwnReply([History(2, reference: null)], 1));
    }

    /// <summary>
    /// Ответ того же бота на другое сообщение и ответ другого участника
    /// (пусть и бота) не закрывают догон исходного сообщения.
    /// </summary>
    [Fact]
    public void ReplyToAnotherMessageOrFromAnotherAuthorIsNotOwnReply()
    {
        Assert.False(DiscordGatewayService.IsOwnReply([History(2, reference: 3)], 1));
        Assert.False(DiscordGatewayService.IsOwnReply([History(2, reference: 1, own: false)], 1));
    }

    private static DiscordHistoryMessage History(ulong id, ulong? reference, bool own = true) =>
        new(
            id,
            1,
            10,
            "general",
            1000,
            "testoviibot",
            "Testovii",
            true,
            reference,
            "https://fixupx.com/i/status/1",
            new DateTimeOffset(2026, 12, 14, 3, 10, 0, TimeSpan.Zero),
            false,
            own
        );

    /// <summary>
    /// Обработчики событий приватные и вызываются Discord: в тесте они
    /// вызываются напрямую. Клиент и аргументы передаются нулевыми — зарегистрированные
    /// обработчики их не читают, а настоящие типы Discord требуют живого клиента.
    /// </summary>
    private Task InvokeAsync(string method) =>
        (Task)
            typeof(DiscordGatewayService)
                .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(_service, [null, null])!;

    private static DiscordGatewayService Create(
        string token,
        IBusinessActivityLogger? activity = null
    ) =>
        new(
            Options.Create(new DiscordConfig { Token = token }),
            activity ?? Mock.Of<IBusinessActivityLogger>(),
            NullLogger<DiscordGatewayService>.Instance
        );
}
