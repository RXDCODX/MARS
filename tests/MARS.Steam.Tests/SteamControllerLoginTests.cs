using MARS.Shared.Kernel;
using MARS.Steam.Api.Controllers;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Application.Services;
using MARS.Steam.Tests.Fakes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Steam.Tests;

/// <summary>
/// Вход по паролю: ни ответ, ни журнал не должны содержать пароль Steam.
/// </summary>
/// <remarks>
/// Пользовательской аутентификации в системе нет, эндпоинт закрыт сервисным
/// ключом Gateway, поэтому единственная защита секрета в коде — не писать его
/// в ответы, исключения и журнал.
/// </remarks>
public sealed class SteamControllerLoginTests
{
    private const string Password = "s3cret-P@ss";

    [Fact]
    public async Task RejectedLoginDoesNotEchoPassword()
    {
        var login = new FakeSteamLoginSession
        {
            Result = SteamLoginStatusDto.Failed("Неверный логин или пароль Steam."),
        };

        var (controller, logger) = CreateController(login);

        var response = await controller.LogIn(
            new SteamCredentialsRequest("mars", Password, null),
            TestContext.Current.CancellationToken
        );

        var result = Assert.IsType<SteamLoginStatusDto>(ReadValue(response).Result);

        Assert.Equal("failed", result.Status);
        Assert.DoesNotContain(Password, result.Message ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain(
            Password,
            string.Join("\n", logger.Messages),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task FailedLoginReturnsGenericTextAndKeepsPasswordOutOfLogs()
    {
        var login = new FakeSteamLoginSession
        {
            Failure = new InvalidOperationException("Steam закрыл соединение."),
        };

        var (controller, logger) = CreateController(login);

        var response = await controller.LogIn(
            new SteamCredentialsRequest("mars", Password, null),
            TestContext.Current.CancellationToken
        );

        var value = ReadValue(response);

        Assert.False(value.Success);
        Assert.Equal("Вход в Steam не выполнен.", value.ErrorMessage);
        Assert.DoesNotContain(
            Password,
            string.Join("\n", logger.Messages),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task PasswordIsNotLoggedOnSuccessfulLogin()
    {
        var login = new FakeSteamLoginSession
        {
            Result = SteamLoginStatusDto.Succeeded("76561197960287930", "mars"),
        };

        var (controller, logger) = CreateController(login);

        await controller.LogIn(
            new SteamCredentialsRequest("mars", Password, null),
            TestContext.Current.CancellationToken
        );

        Assert.Empty(logger.Messages);
    }

    private static OperationResult<SteamLoginStatusDto> ReadValue(
        ActionResult<OperationResult<SteamLoginStatusDto>> response
    ) =>
        Assert.IsType<OperationResult<SteamLoginStatusDto>>(
            Assert.IsType<OkObjectResult>(response.Result).Value
        );

    private static (
        SteamController Controller,
        RecordingLogger<SteamController> Logger
    ) CreateController(FakeSteamLoginSession login)
    {
        var settings = new SteamSettingsService(
            Mock.Of<ISteamAccountRepository>(),
            Mock.Of<ISteamStreamerRepository>(),
            Mock.Of<ISteamTargetRepository>(),
            Mock.Of<ISteamProfileResolver>(),
            Mock.Of<ISteamSession>(),
            Mock.Of<ISteamServiceSettingsRepository>(),
            TimeProvider.System,
            new RecordingActivityLogger(),
            NullLogger<SteamSettingsService>.Instance
        );

        var logger = new RecordingLogger<SteamController>();

        return (
            new SteamController(settings, login, Mock.Of<ISteamStatusService>(), logger),
            logger
        );
    }
}
