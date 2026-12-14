using MARS.Steam.Application.Models;
using MARS.Steam.Application.Services;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Tests.Fakes;

namespace MARS.Steam.Tests;

/// <summary>Маппинг доменных сущностей в плоские ответы UI.</summary>
public sealed class SteamDtoMapperTests
{
    [Fact]
    public void AccountDtoNeverExposesRefreshToken()
    {
        var dto = SteamDtoMapper.ToDto(
            new SteamAccount
            {
                Id = 3,
                SteamId64 = "76561197960287930",
                AccountName = "mars",
                RefreshToken = "secret",
                CreatedAtUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                LastLogonAtUtc = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc),
                LastError = "ошибка",
            }
        );

        Assert.Equal(3, dto.Id);
        Assert.Equal("76561197960287930", dto.SteamId64);
        Assert.Equal("mars", dto.AccountName);
        Assert.True(dto.HasRefreshToken);
        Assert.Equal("ошибка", dto.LastError);
    }

    [Fact]
    public void AccountWithoutTokenIsReportedAsMissing()
    {
        var dto = SteamDtoMapper.ToDto(new SteamAccount { SteamId64 = null });

        Assert.False(dto.HasRefreshToken);
        Assert.Null(dto.SteamId64);
    }

    [Fact]
    public void StreamerDtoCarriesNestedTargets()
    {
        var streamer = new SteamStreamer
        {
            Id = 7,
            TwitchLogin = "streamer",
            IsEnabled = true,
            Targets =
            [
                new SteamTarget
                {
                    Id = 11,
                    StreamerId = 7,
                    SteamId64 = "76561197960287930",
                    AppIds = [730],
                },
            ],
        };

        var dto = SteamDtoMapper.ToDto(streamer);

        Assert.Equal("streamer", dto.TwitchLogin);
        Assert.Single(dto.Targets);
        Assert.Equal(11, dto.Targets[0].Id);
    }

    [Fact]
    public void TargetDtoMapsStateFields()
    {
        var dto = SteamDtoMapper.ToDto(
            new SteamTarget
            {
                Id = 5,
                StreamerId = 1,
                SteamId64 = "76561197960287930",
                DiscordUserId = "user",
                AppIds = [730, 570],
                MessageTemplate = "{game}",
                LastAppId = 730,
                LastLobbyId = "55",
                LastDestination = "twitch:streamer",
            }
        );

        Assert.Equal([730, 570], dto.AppIds);
        Assert.Equal("{game}", dto.MessageTemplate);
        Assert.Equal(730, dto.LastAppId);
        Assert.Equal("55", dto.LastLobbyId);
        Assert.Equal("twitch:streamer", dto.LastDestination);
        Assert.True(dto.SendNonJoinableLobbies);
    }

    [Fact]
    public async Task SnapshotDtoIsBuiltFromStatusService()
    {
        var accounts = new InMemoryAccountRepository
        {
            Account = new SteamAccount
            {
                Id = 1,
                SteamId64 = "76561197960287930",
                AccountName = "mars",
            },
        };
        var targets = new InMemoryTargetRepository();
        var service = new SteamStatusService(
            accounts,
            targets,
            new SteamTargetStateFactory(new FakeSteamSession())
        );

        var snapshot = await service.GetSnapshotAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(snapshot.Account);
        Assert.Empty(snapshot.Targets);
    }
}
