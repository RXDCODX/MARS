using MARS.Shared.Constants.Twitch;
using MARS.Shared.Kernel;
using MARS.Twitch.Api.Controllers;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Services.HelloVideos;
using MARS.Twitch.Models;
using MARS.Twitch.Tests.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Twitch.Tests.Controllers;

/// <summary>
/// Админский REST hello-video: список, CRUD и ручной тест.
/// </summary>
public class HelloVideosControllerTests
{
    private readonly TwitchTestDbContextFactory _factory = new();
    private readonly Mock<IHelloVideoNotifier> _notifier = new();

    [Fact]
    public async Task GetAll_ReturnsRowWithJoinedUser()
    {
        await SeedRowAsync("555", Guid.NewGuid());

        var body = Body(await Controller().GetAll(TestContext.Current.CancellationToken));

        Assert.True(body.Success);
        var row = Assert.Single(body.Result!, item => item.TwitchId == "555");
        Assert.Equal("Viewer", row.DisplayName);
        Assert.Equal("viewer", row.UserLogin);
    }

    [Fact]
    public async Task Create_AddsRowAndRejectsDuplicate()
    {
        var mediaId = Guid.NewGuid();
        await SeedUserAsync("777");

        var created = Body(
            await Controller()
                .Create(
                    new HelloVideoCreateRequest
                    {
                        TwitchId = "777",
                        MediaInfoId = mediaId,
                        IsEnabled = true,
                    },
                    TestContext.Current.CancellationToken
                )
        );

        Assert.True(created.Success);
        Assert.Equal(mediaId, created.Result!.MediaInfoId);

        var duplicate = Body(
            await Controller()
                .Create(
                    new HelloVideoCreateRequest { TwitchId = "777", MediaInfoId = mediaId },
                    TestContext.Current.CancellationToken
                )
        );

        Assert.False(duplicate.Success);
    }

    [Fact]
    public async Task Create_RejectsUnknownTwitchUser()
    {
        var body = Body(
            await Controller()
                .Create(
                    new HelloVideoCreateRequest
                    {
                        TwitchId = "missing",
                        MediaInfoId = Guid.NewGuid(),
                    },
                    TestContext.Current.CancellationToken
                )
        );

        Assert.False(body.Success);
    }

    [Fact]
    public async Task Update_ChangesMediaAndParticipation()
    {
        var row = await SeedRowAsync("555", Guid.NewGuid());
        var newMedia = Guid.NewGuid();

        var body = Body(
            await Controller()
                .Update(
                    row.Id,
                    new HelloVideoUpdateRequest { MediaInfoId = newMedia, IsEnabled = false },
                    TestContext.Current.CancellationToken
                )
        );

        Assert.True(body.Success);

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var stored = await db.HelloVideosUsers.SingleAsync(
            item => item.TwitchId == "555",
            TestContext.Current.CancellationToken
        );
        Assert.Equal(newMedia, stored.MediaInfoId);
        Assert.False(stored.IsEnabled);
    }

    [Fact]
    public async Task Delete_RemovesRow()
    {
        var row = await SeedRowAsync("555", Guid.NewGuid());

        var body = Body(await Controller().Delete(row.Id, TestContext.Current.CancellationToken));

        Assert.True(body.Success);

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        Assert.False(
            await db.HelloVideosUsers.AnyAsync(
                item => item.Id == row.Id,
                TestContext.Current.CancellationToken
            )
        );
    }

    [Fact]
    public async Task Test_ReturnsAttemptIdWhenAlertIsSent()
    {
        var row = await SeedRowAsync("555", Guid.NewGuid());
        SetupNotifier(sent: true);

        var body = Body(await Controller().Test(row.Id, TestContext.Current.CancellationToken));

        Assert.True(body.Success);
        Assert.NotEqual(Guid.Empty, body.Result!.AttemptId);
    }

    [Fact]
    public async Task Test_ReportsFailureWhenMediaIsMissing()
    {
        var row = await SeedRowAsync("555", Guid.NewGuid());
        SetupNotifier(sent: false);

        var body = Body(await Controller().Test(row.Id, TestContext.Current.CancellationToken));

        Assert.False(body.Success);

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var stored = await db.HelloVideosUsers.SingleAsync(
            item => item.TwitchId == "555",
            TestContext.Current.CancellationToken
        );
        Assert.Equal(HelloVideoAttemptStatus.Failed, stored.LastAttemptStatus);
        Assert.Equal("media-missing", stored.LastAttemptError);
    }

    private HelloVideosController Controller() =>
        new(_factory, _notifier.Object, NullLogger<HelloVideosController>.Instance);

    private void SetupNotifier(bool sent) =>
        _notifier
            .Setup(notifier => notifier.SendAlertAsync(It.IsAny<HelloVideoAlertDto>()))
            .ReturnsAsync(sent);

    private static OperationResult<T> Body<T>(ActionResult<OperationResult<T>> result)
    {
        var ok = Assert.IsType<OkObjectResult>(result.Result);

        return Assert.IsType<OperationResult<T>>(ok.Value);
    }

    private async Task SeedUserAsync(string twitchId)
    {
        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        db.TwitchUsers.Add(
            new TwitchUserEntity
            {
                TwitchId = twitchId,
                UserLogin = "viewer",
                DisplayName = "Viewer",
            }
        );
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<HelloVideosUsers> SeedRowAsync(string twitchId, Guid mediaInfoId)
    {
        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var row = new HelloVideosUsers
        {
            TwitchId = twitchId,
            MediaInfoId = mediaInfoId,
            LastTimeNotif = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            TwitchUser = new TwitchUserEntity
            {
                TwitchId = twitchId,
                UserLogin = "viewer",
                DisplayName = "Viewer",
            },
        };

        db.HelloVideosUsers.Add(row);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return row;
    }
}
