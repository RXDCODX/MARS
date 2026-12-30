using MARS.Alerts.Application.TwitchRewards;
using MARS.Alerts.Application.TwitchRewards._1580_MikuBeam;
using MARS.Alerts.Application.TwitchRewards.Routing;
using MARS.Alerts.Application.TwitchRewards.Services;
using MARS.Alerts.Application.TwitchRewards.Services.Validation;
using MARS.Shared.Contracts;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Contracts.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Alerts.Tests.Services;

/// <summary>
/// Награда MIKU MIKU BEAM.
///
/// Проверяются окно наблюдения и пауза между активациями. Обе вещи видны зрителю:
/// без паузы награда срабатывала бы на каждый клик и заслоняла экран, а с лишними
/// участниками в луче вругались бы люди, которых в чате уже не было.
/// </summary>
public class MikuMikuBeamHandlerTests
{
    private readonly List<MikuMikuBeamEvent> _beams = [];
    private readonly MikuMikuBeamHandler _handler;
    private readonly RewardEventManager _manager;

    public MikuMikuBeamHandlerTests()
    {
        var broadcaster = new TestOverlayHub();
        _manager = new RewardEventManager();
        broadcaster
            .ClientsMock.Setup(client => client.MikuMikuBeam(It.IsAny<MikuMikuBeamEvent>()))
            .Callback<MikuMikuBeamEvent>(_beams.Add)
            .Returns(Task.CompletedTask);

        _handler = new MikuMikuBeamHandler(
            NullLogger<MikuMikuBeamHandler>.Instance,
            new RickRollerService(
                new Microsoft.Extensions.Configuration.ConfigurationBuilder()
                    .AddInMemoryCollection([
                        new KeyValuePair<string, string?>("AppSettings:RickRoll:Chance", "0"),
                    ])
                    .Build(),
                broadcaster
            ),
            broadcaster,
            new Mock<ITwitchEventValidationService>().Object,
            new TestApplicationLifetime(),
            _manager
        );

        _handler.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    /// <summary>
    /// В луч попадают только уникальные участники окна: повторное сообщение от
    /// одного человека не должно занимать место другого.
    /// </summary>
    [Fact]
    public async Task OnlyUniqueChatUsersAreCollected()
    {
        Track("1");
        Track("1");
        Track("2");

        await ActivateAsync();

        Assert.Contains("Participants: 2", await _handler.ManualActivateAsync());
        Assert.Equal(2, _beams.Count);
        Assert.Equal(["1", "2"], _beams[^1].Users.Select(user => user.TwitchId));
    }

    /// <summary>
    /// Повторная активация в пределах паузы игнорируется: иначе каждый клик по
    /// награде перезапускал бы луч.
    /// </summary>
    [Fact]
    public async Task SecondActivationWaitsForCooldown()
    {
        Track("1");

        await ActivateAsync();
        await ActivateAsync();

        var beam = Assert.Single(_beams);
        Assert.Equal("1", Assert.Single(beam.Users).TwitchId);
    }

    /// <summary>
    /// Ручная активация паузу не спрашивает: это команда оператора, и она должна
    /// сработать.
    /// </summary>
    [Fact]
    public async Task ManualActivationIgnoresCooldown()
    {
        Track("1");
        await ActivateAsync();

        var message = await _handler.ManualActivateAsync();

        Assert.Contains("Participants: 1", message);
        Assert.Equal(2, _beams.Count);
    }

    /// <summary>
    /// Окно ограничено: самые ранние участники вытесняются, иначе память росла бы
    /// весь стрим.
    /// </summary>
    [Fact]
    public async Task OldestUsersAreDroppedWhenWindowIsFull()
    {
        for (var index = 1; index <= 101; index++)
        {
            Track(index.ToString());
        }

        await ActivateAsync();

        Assert.Contains("Participants: 100", await _handler.ManualActivateAsync());
        var beam = _beams[^1];
        Assert.Equal(100, beam.Users.Count);
        Assert.DoesNotContain(beam.Users, user => user.TwitchId == "1");
        Assert.Equal("2", beam.Users[0].TwitchId);
    }

    /// <summary>
    /// Окно наблюдения остаётся между активациями: награда не должна забывать
    /// участников только потому, что луч уже показывали.
    /// </summary>
    [Fact]
    public async Task WindowSurvivesCooldown()
    {
        Track("1");
        await ActivateAsync();

        Track("2");
        await ActivateAsync();
        Assert.Single(_beams);

        Assert.Contains("Participants: 2", await _handler.ManualActivateAsync());
        Assert.Equal(2, _beams.Count);
        Assert.Equal(["1", "2"], _beams[^1].Users.Select(user => user.TwitchId));

        var message = await _handler.ManualActivateAsync();

        Assert.Contains("Participants: 2", message);
        Assert.Equal(3, _beams.Count);
    }

    [Fact]
    public async Task ChatMessagesAreTrackedThroughRewardEventManager()
    {
        var manager = _manager;

        await manager.HandleTwitchChatMessageAsync(
            new ChatEventMessageEvent
            {
                UserId = "42",
                UserName = "viewer",
                Message = "hello",
            },
            TestContext.Current.CancellationToken
        );

        var result = await _handler.ManualActivateAsync();

        Assert.Contains("Participants: 1", result);
        var user = Assert.Single(Assert.Single(_beams).Users);
        Assert.Equal("42", user.TwitchId);
        Assert.Equal("42", user.DisplayName);
    }

    [Fact]
    public async Task RewardSendsBeamWithTrackedUsersPayload()
    {
        Track("1", "#FF0000");
        Track("2", "#00FF00");

        await ActivateAsync();

        var beam = Assert.Single(_beams);
        Assert.Equal(2, beam.Users.Count);

        var first = Assert.Single(beam.Users, user => user.TwitchId == "1");
        Assert.Equal("1", first.DisplayName);
        Assert.Equal("#FF0000", first.ChatColor);

        var second = Assert.Single(beam.Users, user => user.TwitchId == "2");
        Assert.Equal("2", second.DisplayName);
        Assert.Equal("#00FF00", second.ChatColor);
    }

    [Fact]
    public async Task CommandActivationSendsBeamEvent()
    {
        Track("1", "#FF0000");

        var result = await _handler.InvokeFromCommandAsync(
            new MikubeamAlertCommandPayload(),
            TestContext.Current.CancellationToken
        );

        Assert.Contains("Participants: 1", result);
        var user = Assert.Single(Assert.Single(_beams).Users);
        Assert.Equal("1", user.TwitchId);
        Assert.Equal("1", user.DisplayName);
        Assert.Equal("#FF0000", user.ChatColor);
    }

    [Fact]
    public async Task RewardWithNoParticipantsStillSendsBeamEvent()
    {
        await ActivateAsync();

        Assert.Empty(Assert.Single(_beams).Users);
    }

    [Fact]
    public async Task CommandWithNoParticipantsStillSendsBeamEvent()
    {
        var result = await _handler.InvokeFromCommandAsync(
            new MikubeamAlertCommandPayload(),
            TestContext.Current.CancellationToken
        );

        Assert.Contains("Participants: 0", result);
        Assert.Empty(Assert.Single(_beams).Users);
    }

    private Task ActivateAsync() =>
        _handler.HandleAsync(Redeemed(), TestContext.Current.CancellationToken);

    private void Track(string userId, string? chatColor = null) =>
        _handler.TrackChatUser(
            new ChatEventMessageEvent
            {
                UserId = userId,
                UserName = $"user-{userId}",
                ChatColor = chatColor,
                IsModerator = false,
            }
        );

    /// <summary>
    /// Событие без пользователя идёт в обход RickRoller: подменять его в тесте
    /// незачем, ветка без него и есть проверяемая.
    /// </summary>
    private static RewardRedeemedEvent Redeemed() =>
        new()
        {
            UserId = "123456789",
            UserName = "Pyro",
            RewardTitle = "MIKU MIKU BEAM",
            Cost = 1580,
        };
}
