using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Alerts;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.ChannelRewards;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Api.Helix.Models.ChannelPoints;
using TwitchLib.Api.Interfaces;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Локальный реестр наград поверх настоящей базы в памяти.
///
/// Реестр — источник правды для панели админки: из него читают включение и
/// лимиты. Поэтому проверяется, что повторная синхронизация не плодит дубликаты,
/// а мягкое удаление прячет запись, но не стирает её историю.
/// </summary>
public class ChannelRewardsManagerTests
{
    private readonly TwitchTestDbContextFactory _factory = new();
    private readonly ChannelRewardsManager _manager;

    public ChannelRewardsManagerTests()
    {
        _manager = new ChannelRewardsManager(
            CreateRewardsService(),
            _factory,
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<ChannelRewardsManager>.Instance,
            new ServiceCollection().BuildServiceProvider()
        );
    }

    [Fact]
    public async Task NewDefinitionIsStoredLocally()
    {
        var stored = await _manager.UpsertLocalAsync(Definition("награда", 100));

        Assert.NotNull(stored);
        Assert.Equal("награда", stored!.Title);
        Assert.Equal(100, stored.Cost);
        Assert.True(stored.IsEnabled);
    }

    /// <summary>
    /// Награда опознаётся и по стоимости, и по названию: иначе после перезапуска
    /// с другим текстом в базе оказались бы две записи об одном треке.
    /// </summary>
    [Theory]
    [InlineData("другое название", 100)]
    [InlineData("награда", 200)]
    public async Task ExistingDefinitionIsUpdatedNotDuplicated(string title, int cost)
    {
        await _manager.UpsertLocalAsync(Definition("награда", 100));

        var updated = await _manager.UpsertLocalAsync(Definition(title, cost));

        Assert.NotNull(updated);
        Assert.Equal(title, updated!.Title);
        Assert.Single(await _manager.GetLocalAsync());
    }

    [Fact]
    public async Task LocalRewardsAreListedByTitle()
    {
        await _manager.UpsertLocalAsync(Definition("вторая", 200));
        await _manager.UpsertLocalAsync(Definition("первая", 100));

        var titles = (await _manager.GetLocalAsync()).Select(reward => reward.Title).ToArray();

        Assert.Equal(["вторая", "первая"], titles);
    }

    [Fact]
    public async Task LocalRewardIsFoundById()
    {
        var stored = await _manager.UpsertLocalAsync(Definition("награда", 100));

        var found = await _manager.GetLocalByIdAsync(stored!.Id);

        Assert.NotNull(found);
        Assert.Equal("награда", found!.Title);
    }

    [Fact]
    public async Task UnknownLocalRewardIsNotFound()
    {
        Assert.Null(await _manager.GetLocalByIdAsync(Guid.NewGuid()));
    }

    /// <summary>
    /// Мягкое удаление прячет запись, а не стирает: по id награды продолжают
    /// приходить события погашения, и без записи они падали бы в никуда.
    /// </summary>
    [Fact]
    public async Task SoftDeleteHidesRewardButKeepsIt()
    {
        var stored = await _manager.UpsertLocalAsync(Definition("награда", 100));

        Assert.True(await _manager.SoftDeleteLocalAsync(stored!.Id));

        var reloaded = await _manager.GetLocalByIdAsync(stored.Id);
        Assert.True(reloaded!.IsDeleted);
    }

    [Fact]
    public async Task SoftDeleteOfUnknownRewardReportsFailure()
    {
        Assert.False(await _manager.SoftDeleteLocalAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task UpdateChangesOnlyGivenFields()
    {
        var stored = await _manager.UpsertLocalAsync(Definition("награда", 100));

        Assert.True(
            await _manager.UpdateLocalAsync(stored!.Id, new UpdateCustomRewardDto { Cost = 250 })
        );

        var updated = await _manager.GetLocalByIdAsync(stored.Id);
        Assert.Equal(100, updated!.Cost);
        Assert.Equal("награда", updated.Title);
    }

    [Fact]
    public async Task UpdateOfUnknownRewardReportsFailure()
    {
        Assert.False(
            await _manager.UpdateLocalAsync(Guid.NewGuid(), new UpdateCustomRewardDto { Cost = 1 })
        );
    }

    [Fact]
    public async Task UpdateSavesTitlePromptAndBackgroundColor()
    {
        var stored = await _manager.UpsertLocalAsync(Definition("награда", 100));

        Assert.True(
            await _manager.UpdateLocalAsync(
                stored!.Id,
                new UpdateCustomRewardDto
                {
                    Title = "  новое имя  ",
                    Prompt = "  новое описание  ",
                    BackgroundColor = "#1122aa",
                }
            )
        );

        var updated = await _manager.GetLocalByIdAsync(stored.Id);
        Assert.Equal("новое имя", updated!.Title);
        Assert.Equal("новое описание", updated.Prompt);
        Assert.Equal("#1122AA", updated.BackgroundColor);
    }

    [Fact]
    public async Task UpdateWithoutPromptKeepsExistingPrompt()
    {
        var stored = await _manager.UpsertLocalAsync(Definition("награда", 100));

        Assert.True(
            await _manager.UpdateLocalAsync(
                stored!.Id,
                new UpdateCustomRewardDto { Title = "новое имя" }
            )
        );

        var updated = await _manager.GetLocalByIdAsync(stored.Id);
        Assert.Equal("подсказка", updated!.Prompt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task UpdateClearsPromptWhenBlank(string prompt)
    {
        var stored = await _manager.UpsertLocalAsync(Definition("награда", 100));

        Assert.True(
            await _manager.UpdateLocalAsync(
                stored!.Id,
                new UpdateCustomRewardDto { Prompt = prompt }
            )
        );

        var updated = await _manager.GetLocalByIdAsync(stored.Id);
        Assert.Null(updated!.Prompt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task UpdateRejectsBlankTitle(string title)
    {
        await AssertUpdateRejected(new UpdateCustomRewardDto { Title = title });
    }

    [Fact]
    public async Task UpdateRejectsTooLongTitle()
    {
        await AssertUpdateRejected(new UpdateCustomRewardDto { Title = new string('а', 46) });
    }

    [Fact]
    public async Task UpdateRejectsTooLongPrompt()
    {
        await AssertUpdateRejected(new UpdateCustomRewardDto { Prompt = new string('а', 201) });
    }

    [Theory]
    [InlineData("9146FF")]
    [InlineData("#9146F")]
    [InlineData("#9146FFF")]
    [InlineData("#GGGGGG")]
    [InlineData("#9146FF ")]
    [InlineData("")]
    public async Task UpdateRejectsInvalidBackgroundColor(string backgroundColor)
    {
        await AssertUpdateRejected(new UpdateCustomRewardDto { BackgroundColor = backgroundColor });
    }

    [Fact]
    public async Task SyncServicesKeepsEditedMetadataOfExistingRecord()
    {
        var grpc = new Mock<IMarsGrpcClient>();
        var alerts = new Mock<IAlertsApi>();
        alerts
            .Setup(api => api.GetRewardDefinitionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new MARS.Shared.Contracts.Alerts.Control.RewardDefinitionsResponse
                {
                    Definitions =
                    {
                        new MARS.Shared.Contracts.Alerts.Control.RewardDefinitionSnapshot
                        {
                            Cost = 100,
                            Title = "награда из Alerts",
                            Prompt = "описание из Alerts",
                            BackgroundColor = "#9146FF",
                            IsActive = true,
                            RewardCode = "code-1",
                        },
                    },
                }
            );
        grpc.SetupGet(client => client.Alerts).Returns(alerts.Object);
        var manager = new ChannelRewardsManager(
            CreateRewardsService(),
            _factory,
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<ChannelRewardsManager>.Instance,
            new ServiceCollection().BuildServiceProvider(),
            grpc.Object
        );

        var stored = await manager.UpsertLocalAsync(Definition("награда", 100, "code-1"));
        Assert.True(
            await manager.UpdateLocalAsync(
                stored!.Id,
                new UpdateCustomRewardDto
                {
                    Title = "правленое имя",
                    Prompt = "правленое описание",
                    BackgroundColor = "#112233",
                }
            )
        );

        Assert.Equal(1, await manager.SyncRewardDefinitionsToLocalAsync());

        var reloaded = await manager.GetLocalByIdAsync(stored.Id);
        Assert.Equal("правленое имя", reloaded!.Title);
        Assert.Equal("правленое описание", reloaded.Prompt);
        Assert.Equal("#112233", reloaded.BackgroundColor);
    }

    private async Task AssertUpdateRejected(UpdateCustomRewardDto invalidDto)
    {
        var stored = await _manager.UpsertLocalAsync(Definition("награда", 100));
        invalidDto.IsEnabled = false;

        Assert.False(await _manager.UpdateLocalAsync(stored!.Id, invalidDto));

        var unchanged = await _manager.GetLocalByIdAsync(stored.Id);
        Assert.Equal("награда", unchanged!.Title);
        Assert.Equal("подсказка", unchanged.Prompt);
        Assert.Equal("#9146FF", unchanged.BackgroundColor);
        Assert.True(unchanged.IsEnabled);
    }

    /// <summary>
    /// Синхронизация добавляет только недостающие награды: повторный запуск не
    /// должен ни плодить строки, ни затирать правки администратора.
    private static ChannelRewardsService CreateRewardsService() =>
        new(
            Mock.Of<ITwitchAPI>(),
            TwitchTokenServiceStub.Create(new TwitchTestDbContextFactory()),
            NullLogger<ChannelRewardsService>.Instance
        );

    private static ChannelRewardDefinition Definition(
        string title,
        int cost,
        string? rewardCode = null
    ) =>
        new ProbeRewardService
        {
            Title = title,
            Cost = cost,
            Prompt = "подсказка",
            RewardCode = rewardCode,
        };

    /// <summary>
    /// Награда-заглушка: имя класса идёт в Title при синхронизации, поэтому класс
    /// назван так, чтобы из него получилось «Пробная».
    /// </summary>
    private sealed class ProbeRewardService : ChannelRewardDefinition
    {
        public const string Name = "Пробная";
    }
}
