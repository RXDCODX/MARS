using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Commands.Application.Services.TekkenFrameData;
using MARS.Commands.Domain.Entities;
using Moq;
using Entitys = MARS.Commands.Application.Services.Entitys;

namespace MARS.Commands.Tests.Commands;

public sealed class TekkenFrameDataCommandTests
{
    private static TekkenCharacter Character() => new() { Slug = "devil-jin", Name = "devil jin" };

    private static TekkenMove Move() =>
        new()
        {
            CharacterSlug = "devil-jin",
            Command = "2+3",
            Name = "Heat Burst",
            HitLevel = "m",
            Damage = "12",
            StartUpFrame = "i16",
            BlockFrame = "+1",
            HitFrame = "+2c",
            CounterHitFrame = "+5",
            Recovery = "r30",
            VideoUrl = "https://okizeme.gg/database/devil-jin#2%2B3",
            Notes = ["heat burst", "power crush 7~16"],
            StanceCode = "mcr",
            StanceName = "Mourning crow",
            HeatBurst = true,
            PowerCrush = true,
        };

    [Fact]
    public async Task FdFormatsShortLineAndReassemblesMultiWordCharacter()
    {
        var ct = TestContext.Current.CancellationToken;
        var service = new Mock<ITekkenFrameDataService>();
        service
            .Setup(item => item.FindMoveAsync("devil jin 2+3", It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new TekkenFrameDataLookupResult
                {
                    Status = TekkenFrameDataLookupStatus.Found,
                    Character = Character(),
                    Move = Move(),
                }
            );
        var command = new FdCommand(service.Object);

        var result = await command.ExecuteAsync(
            new Dictionary<string, object> { ["character"] = "devil", ["move"] = "jin 2+3" },
            Entitys.Platform.Twitch,
            ct
        );

        Assert.True(result.Success);
        Assert.Contains("✅ devil jin > 2+3 ✅", result.Text);
        Assert.Contains("Старт: i16", result.Text);
        Assert.Contains("Блок: +1", result.Text);
        Assert.Contains("Хит: +2c", result.Text);
        Assert.Contains("CH: +5", result.Text);
        Assert.Contains("Уровень: m", result.Text);
        Assert.Contains("Урон: 12", result.Text);
        Assert.Contains("Стойка: Mourning crow (mcr)", result.Text);
        Assert.Contains("Теги: Power Crush, Heat Burst", result.Text);
        Assert.DoesNotContain("power crush 7~16", result.Text);
    }

    [Fact]
    public async Task FfdFormatsExtendedBlockWithNameRecoveryNotesAndLink()
    {
        var ct = TestContext.Current.CancellationToken;
        var service = new Mock<ITekkenFrameDataService>();
        service
            .Setup(item => item.FindMoveAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new TekkenFrameDataLookupResult
                {
                    Status = TekkenFrameDataLookupStatus.Found,
                    Character = Character(),
                    Move = Move(),
                }
            );
        var command = new FfdCommand(service.Object);

        var result = await command.ExecuteAsync(
            new Dictionary<string, object> { ["character"] = "devil jin", ["move"] = "2+3" },
            Entitys.Platform.Api,
            ct
        );

        Assert.True(result.Success);
        Assert.Contains("🎭 Character 🎭", result.Text);
        Assert.Contains("2+3", result.Text);
        Assert.Contains("Heat Burst", result.Text);
        Assert.Contains("⏪ Recovery ⏪", result.Text);
        Assert.Contains("r30", result.Text);
        Assert.Contains("Mourning crow (mcr)", result.Text);
        Assert.Contains("Power Crush, Heat Burst", result.Text);
        Assert.Contains("power crush 7~16", result.Text);
        Assert.Contains("https://okizeme.gg/database/devil-jin#2%2B3", result.Text);
    }

    [Fact]
    public async Task MissingArgumentsReturnBadArgumentsWithUsage()
    {
        var ct = TestContext.Current.CancellationToken;
        var service = new Mock<ITekkenFrameDataService>();
        var command = new FfdCommand(service.Object);

        var result = await command.ExecuteAsync(
            new Dictionary<string, object> { ["character"] = "jin" },
            Entitys.Platform.Twitch,
            ct
        );

        Assert.False(result.Success);
        Assert.Equal(CommandErrorCode.BadArguments, result.ErrorCode);
        Assert.Contains("!ffd", result.Text);
        service.Verify(
            item => item.FindMoveAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Theory]
    [InlineData(TekkenFrameDataLookupStatus.CharacterNotFound, CommandErrorCode.BadArguments)]
    [InlineData(TekkenFrameDataLookupStatus.MoveNotFound, CommandErrorCode.BadArguments)]
    [InlineData(TekkenFrameDataLookupStatus.SourceUnavailable, CommandErrorCode.TargetUnreachable)]
    public async Task LookupFailuresAreReportedAsBusinessErrors(
        TekkenFrameDataLookupStatus status,
        CommandErrorCode expectedCode
    )
    {
        var ct = TestContext.Current.CancellationToken;
        var service = new Mock<ITekkenFrameDataService>();
        service
            .Setup(item => item.FindMoveAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new TekkenFrameDataLookupResult
                {
                    Status = status,
                    Character =
                        status == TekkenFrameDataLookupStatus.MoveNotFound ? Character() : null,
                }
            );
        var command = new FdCommand(service.Object);

        var result = await command.ExecuteAsync(
            new Dictionary<string, object> { ["character"] = "devil jin", ["move"] = "9" },
            Entitys.Platform.Twitch,
            ct
        );

        Assert.False(result.Success);
        Assert.Equal(expectedCode, result.ErrorCode);
    }

    [Fact]
    public void CommandsAreAvailableOnSupportedPlatforms()
    {
        var command = new FdCommand(Mock.Of<ITekkenFrameDataService>());
        var full = new FfdCommand(Mock.Of<ITekkenFrameDataService>());

        foreach (
            var platform in new[]
            {
                Entitys.Platform.Twitch,
                Entitys.Platform.Telegram,
                Entitys.Platform.Discord,
                Entitys.Platform.Api,
            }
        )
        {
            Assert.True(command.IsAvailableOnPlatform(platform));
            Assert.True(full.IsAvailableOnPlatform(platform));
        }

        Assert.Equal("fd", command.CommandName);
        Assert.Equal("ffd", full.CommandName);
        Assert.False(command.IsAdminCommand);
        Assert.False(full.IsAdminCommand);
        Assert.Equal(["character", "move"], command.Parameters.Select(p => p.Name));
    }
}
