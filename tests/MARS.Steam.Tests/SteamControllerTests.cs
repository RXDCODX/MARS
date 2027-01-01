using MARS.Shared.Kernel;
using MARS.Steam.Api.Controllers;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Services;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Tests.Fakes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Steam.Tests;

/// <summary>
/// REST-эндпоинты управления: контроллер тонкий и возвращает ответы сервисов
/// в <see cref="OperationResult{T}" />.
/// </summary>
public sealed class SteamControllerTests
{
    private readonly InMemoryAccountRepository _accounts = new();
    private readonly InMemoryStreamerRepository _streamers = new();
    private readonly InMemoryTargetRepository _targets = new();
    private readonly StubProfileResolver _profiles = new();
    private readonly FakeSteamSession _session = new();
    private readonly FakeSteamLoginSession _login = new();
    private readonly StubStatusService _status = new();
    private readonly InMemoryServiceSettingsRepository _serviceSettings = new();

    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetAccountReturnsCurrentAccountOrNull()
    {
        var controller = Controller();

        var empty = ReadValue<SteamAccountDto?>(await controller.GetAccount(Token));

        Assert.True(empty.Success);
        Assert.Null(empty.Result);

        _accounts.Account = new SteamAccount
        {
            Id = 1,
            SteamId64 = "76561197960287930",
            AccountName = "mars",
        };

        var loaded = ReadValue<SteamAccountDto?>(await controller.GetAccount(Token));

        Assert.Equal("mars", loaded.Result?.AccountName);
    }

    [Fact]
    public async Task StartQrReturnsLinkAndHidesFailure()
    {
        var controller = Controller();

        var started = await controller.StartQr(Token);

        var value = ReadValue<SteamQrStartDto>(started);

        Assert.Equal("https://example.invalid/qr", value.Result?.ChallengeUrl);

        _login.StartQrFailure = new InvalidOperationException("Steam недоступен");

        var failed = ReadValue<SteamQrStartDto>(await controller.StartQr(Token));

        Assert.False(failed.Success);
        Assert.Equal("Не удалось начать вход по QR-коду.", failed.ErrorMessage);
    }

    [Fact]
    public async Task PollQrForwardsLoginStatus()
    {
        _login.Result = SteamLoginStatusDto.Succeeded("76561197960287930", "mars");
        var controller = Controller();

        var value = ReadValue<SteamLoginStatusDto>(await controller.PollQr(Token));

        Assert.Equal("succeeded", value.Result?.Status);
    }

    [Fact]
    public async Task DeleteAccountClearsSingleRow()
    {
        var controller = Controller();

        var value = ReadValue(await controller.DeleteAccount(Token));

        Assert.True(value.Success);
        Assert.Equal(1, _accounts.DeleteCalls);
    }

    [Fact]
    public async Task ResolveReturnsSteamIdOrFailure()
    {
        var controller = Controller();
        _profiles.Result = "76561197960287930";

        var ok = ReadValue<string>(
            await controller.Resolve(new SteamResolveRequest("76561197960287930"), Token)
        );

        Assert.Equal("76561197960287930", ok.Result);

        _profiles.Result = null;

        var failed = ReadValue<string>(
            await controller.Resolve(new SteamResolveRequest("unknown"), Token)
        );

        Assert.False(failed.Success);
    }

    [Fact]
    public async Task StreamersAreListedCreatedUpdatedAndDeleted()
    {
        var controller = Controller();

        var created = ReadValue<SteamStreamerDto>(
            await controller.CreateStreamer(new SteamStreamerRequest("streamer"), Token)
        );

        Assert.True(created.Success);

        var listed = ReadValue<IReadOnlyList<SteamStreamerDto>>(
            await controller.GetStreamers(Token)
        );

        Assert.Single(listed.Result!);

        var id = listed.Result![0].Id;
        var updated = ReadValue<SteamStreamerDto>(
            await controller.UpdateStreamer(
                id,
                new SteamStreamerRequest("renamed", IsEnabled: false),
                Token
            )
        );

        Assert.Equal("renamed", updated.Result?.TwitchLogin);

        var deleted = ReadValue(await controller.DeleteStreamer(id, Token));

        Assert.True(deleted.Success);
        Assert.Empty(_streamers.Items);
    }

    [Fact]
    public async Task TargetsAreCreatedUpdatedAndDeleted()
    {
        var controller = Controller();
        _streamers.Items.Add(new SteamStreamer { Id = 1, TwitchLogin = "streamer" });

        var created = ReadValue<SteamTargetDto>(
            await controller.CreateTarget(
                1,
                new SteamTargetRequest("76561197960287930", AppIds: [730]),
                Token
            )
        );

        Assert.True(created.Success);
        var targetId = created.Result!.Id;

        var updated = ReadValue<SteamTargetDto>(
            await controller.UpdateTarget(
                targetId,
                new SteamTargetRequest("76561197960287930", AppIds: [570]),
                Token
            )
        );

        Assert.Equal([570], updated.Result?.AppIds);

        var deleted = ReadValue(await controller.DeleteTarget(targetId, Token));

        Assert.True(deleted.Success);
        Assert.Empty(_targets.Items);
    }

    [Fact]
    public async Task InviteFriendReturnsSessionOutcomeText()
    {
        _targets.Items.Add(
            new SteamTarget
            {
                Id = 1,
                StreamerId = 1,
                SteamId64 = "76561197960287930",
            }
        );
        _session.InviteFriendResult = SteamFriendInviteResult.Ok("Цель уже в друзьях.");
        var controller = Controller();

        var value = ReadValue<string>(await controller.InviteFriend(1, Token));

        Assert.True(value.Success);
        Assert.Equal("Цель уже в друзьях.", value.Result);
        Assert.Equal(["76561197960287930"], _session.InviteFriendCalls);
    }

    [Fact]
    public async Task InviteFriendReturnsSessionFailure()
    {
        _targets.Items.Add(
            new SteamTarget
            {
                Id = 1,
                StreamerId = 1,
                SteamId64 = "76561197960287930",
            }
        );
        _session.InviteFriendResult = SteamFriendInviteResult.Failed(
            "MARS.Steam не подключён к Steam, запрос в друзья не отправлен."
        );
        var controller = Controller();

        var value = ReadValue<string>(await controller.InviteFriend(1, Token));

        Assert.False(value.Success);
        Assert.Equal(_session.InviteFriendResult.Message, value.ErrorMessage);
        Assert.Null(value.Result);
    }

    [Fact]
    public async Task InviteFriendFailsWhenTargetIsMissing()
    {
        var controller = Controller();

        var value = ReadValue<string>(await controller.InviteFriend(42, Token));

        Assert.False(value.Success);
        Assert.Equal("Цель не найдена.", value.ErrorMessage);
        Assert.Empty(_session.InviteFriendCalls);
    }

    [Fact]
    public async Task StateReturnsTargetStates()
    {
        _status.Snapshot = new SteamSnapshotDto(
            null,
            [
                new SteamTargetStateDto(
                    1,
                    "76561197960287930",
                    "streamer",
                    null,
                    null,
                    "не в лобби",
                    DateTime.UtcNow,
                    new SteamTargetCheckDto(
                        true,
                        MARS.Shared.Constants.Steam.SteamTargetCheckConstants.OkCode,
                        MARS.Shared.Constants.Steam.SteamTargetCheckConstants.OkMessage
                    )
                ),
            ]
        );
        var controller = Controller();

        var value = ReadValue<IReadOnlyList<SteamTargetStateDto>>(await controller.GetState(Token));

        Assert.Single(value.Result!);
    }

    [Fact]
    public async Task SettingsAreReadAndUpdated()
    {
        var controller = Controller();

        var initial = ReadValue<SteamSettingsDto>(await controller.GetSettings(Token));

        Assert.True(initial.Result?.ForwardLobbyInvites);

        var updated = ReadValue<SteamSettingsDto>(
            await controller.UpdateSettings(new SteamSettingsRequest(false), Token)
        );

        Assert.False(updated.Result?.ForwardLobbyInvites);

        var loaded = ReadValue<SteamSettingsDto>(await controller.GetSettings(Token));

        Assert.False(loaded.Result?.ForwardLobbyInvites);
    }

    [Fact]
    public async Task UpdateSettingsRejectsMissingFieldAndAcceptsValidBody()
    {
        var controller = Controller();
        var options = new System.Text.Json.JsonSerializerOptions(
            System.Text.Json.JsonSerializerDefaults.Web
        );

        var empty = System.Text.Json.JsonSerializer.Deserialize<SteamSettingsRequest>(
            "{}",
            options
        )!;
        var rejected = ReadValue<SteamSettingsDto>(await controller.UpdateSettings(empty, Token));

        Assert.False(rejected.Success);
        Assert.Equal("Не указано поле forwardLobbyInvites.", rejected.ErrorMessage);
        Assert.True(_serviceSettings.Settings.ForwardLobbyInvites);

        var valid = System.Text.Json.JsonSerializer.Deserialize<SteamSettingsRequest>(
            "{\"forwardLobbyInvites\":false}",
            options
        )!;
        var updated = ReadValue<SteamSettingsDto>(await controller.UpdateSettings(valid, Token));

        Assert.True(updated.Success);
        Assert.False(updated.Result?.ForwardLobbyInvites);
        Assert.False(_serviceSettings.Settings.ForwardLobbyInvites);
    }

    private SteamController Controller() =>
        new(
            new SteamSettingsService(
                _accounts,
                _streamers,
                _targets,
                _profiles,
                _session,
                _serviceSettings,
                TimeProvider.System,
                new RecordingActivityLogger(),
                NullLogger<SteamSettingsService>.Instance
            ),
            _login,
            _status,
            new RecordingLogger<SteamController>()
        );

    private static OperationResult<T> ReadValue<T>(ActionResult<OperationResult<T>> response) =>
        Assert.IsType<OperationResult<T>>(Assert.IsType<OkObjectResult>(response.Result).Value);

    private static OperationResult ReadValue(ActionResult<OperationResult> response) =>
        Assert.IsType<OperationResult>(Assert.IsType<OkObjectResult>(response.Result).Value);
}
