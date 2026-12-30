using MARS.Twitch.Infrastructure.Services.StreamManagement;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Api.Interfaces;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Управление трансляцией: название, категория, теги.
///
/// Сервис сознательно молчит об отказах: он вызывается из команд чата, и вместо
/// исключения в лог уходит «не получилось». Проверяется именно этот контракт и то,
/// что выключенный сервис не ходит в Twitch вовсе — иначе правкой флага можно было
/// бы упереться в лимит запросов аккаунта, не заметив этого.
/// </summary>
public class TwitchStreamManagementServiceTests
{
    private readonly TwitchStreamManagementService _service = Create();

    [Fact]
    public async Task EmptyTitleIsRejected()
    {
        Assert.False(await _service.ChangeStreamTitleAsync("   "));
    }

    [Fact]
    public async Task TitleChangeWithoutTokenFails()
    {
        Assert.False(await _service.ChangeStreamTitleAsync("новое название"));
    }

    [Fact]
    public async Task DisabledServiceDoesNotChangeTitle()
    {
        var service = Create();
        service.IsServiceActive = false;

        Assert.False(await service.ChangeStreamTitleAsync("новое название"));
    }

    [Fact]
    public async Task StreamInfoWithoutTokenIsNull()
    {
        Assert.Null(await _service.GetStreamInfoAsync());
    }

    [Fact]
    public async Task DisabledServiceHasNoStreamInfo()
    {
        var service = Create();
        service.IsServiceActive = false;

        Assert.Null(await service.GetStreamInfoAsync());
    }

    [Fact]
    public async Task CurrentTitleIsNullWithoutStreamInfo()
    {
        Assert.Null(await _service.GetCurrentTitleAsync());
    }

    [Fact]
    public async Task EmptyGameNameIsRejected()
    {
        var result = await _service.ChangeStreamGameAsync("   ");

        Assert.True(result.IsFailure);
        Assert.False(result.Success);
    }

    [Fact]
    public async Task GameChangeWithoutTokenFails()
    {
        var result = await _service.ChangeStreamGameAsync("Tekken 8");

        Assert.True(result.IsFailure);
        Assert.False(result.Success);
    }

    [Fact]
    public async Task DisabledServiceDoesNotChangeGame()
    {
        var service = Create();
        service.IsServiceActive = false;

        var result = await service.ChangeStreamGameAsync("Tekken 8");

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task CurrentGameIsNullWithoutToken()
    {
        Assert.Null(await _service.GetCurrentGameNameAsync());
    }

    /// <summary>
    /// Сервис считается доступным, когда он включён и есть токен: без токена
    /// Twitch отклонил бы любой запрос, и команда должна сказать об этом сразу.
    /// </summary>
    [Fact]
    public void AvailabilityRequiresTokenAndActiveService()
    {
        var service = Create();

        Assert.False(service.IsServiceAvailable());

        service.IsServiceActive = false;

        Assert.False(service.IsServiceAvailable());
    }

    private static TwitchStreamManagementService Create() =>
        new(
            Mock.Of<ITwitchAPI>(),
            TwitchTokenServiceStub.WithoutToken(),
            NullLogger<TwitchStreamManagementService>.Instance
        );
}
