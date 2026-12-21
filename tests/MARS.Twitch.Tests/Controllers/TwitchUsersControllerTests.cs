using System.Net;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Kernel;
using MARS.Twitch.Api.Controllers;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Extensions;
using MARS.Twitch.Models;
using MARS.Twitch.Tests.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Api.Interfaces;

namespace MARS.Twitch.Tests.Controllers;

public sealed class TwitchUsersControllerTests : IDisposable
{
    private readonly TwitchTestDbContextFactory _factory = new();
    private readonly Mock<ITwitchAPI> _twitchApi = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task GetStreamer_ReturnsChannelUser()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            db.Database.ExecuteSqlRaw("TRUNCATE TABLE twitch.\"TwitchUsers\" CASCADE");

            db.TwitchUsers.Add(
                new MARS.Twitch.Domain.Entities.TwitchUserEntity
                {
                    TwitchId = TwitchConstants.ChannelId,
                    UserLogin = "rxdcodx",
                    DisplayName = "Rxdcodx",
                    ProfileImageUrl = "https://example.test/streamer.png",
                    ChatColor = "#9146FF",
                    LastUpdated = DateTime.UtcNow,
                    CreatedAt = DateTime.UtcNow,
                }
            );
            db.TwitchUsers.Add(
                new MARS.Twitch.Domain.Entities.TwitchUserEntity
                {
                    TwitchId = "123456789",
                    UserLogin = "viewer",
                    DisplayName = "Viewer",
                    LastUpdated = DateTime.UtcNow,
                    CreatedAt = DateTime.UtcNow,
                }
            );

            await db.SaveChangesAsync(cancellationToken);
        }

        var controller = new TwitchUsersController(
            _factory,
            _twitchApi.Object,
            NullLogger<TwitchUsersController>.Instance
        );

        var response = await controller.GetStreamer(cancellationToken);

        var result = Assert.IsType<OkObjectResult>(response.Result);
        var payload = Assert.IsType<OperationResult<TwitchUserDto>>(result.Value);

        Assert.True(payload.Success);
        Assert.NotNull(payload.Result);
        Assert.Equal(TwitchConstants.ChannelId, payload.Result.TwitchId);
        Assert.Equal("Rxdcodx", payload.Result.DisplayName);
        Assert.Equal("https://example.test/streamer.png", payload.Result.ProfileImageUrl);
        Assert.Equal("#9146FF", payload.Result.ChatColor);
        Assert.True(payload.Result.IsBroadcaster);
        Assert.Equal(HttpStatusCode.OK, payload.StatusCode);
    }

    [Fact]
    public async Task GetStreamer_WhenMissing_ReturnsFailure()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            db.Database.ExecuteSqlRaw("TRUNCATE TABLE twitch.\"TwitchUsers\" CASCADE");
        }

        var controller = new TwitchUsersController(
            _factory,
            _twitchApi.Object,
            NullLogger<TwitchUsersController>.Instance
        );

        var response = await controller.GetStreamer(cancellationToken);

        var result = Assert.IsType<OkObjectResult>(response.Result);
        var payload = Assert.IsType<OperationResult<TwitchUserDto>>(result.Value);

        Assert.False(payload.Success);
        Assert.Null(payload.Result);
        Assert.False(string.IsNullOrWhiteSpace(payload.ErrorMessage));
        Assert.Equal(HttpStatusCode.NotFound, payload.StatusCode);
    }

    [Fact]
    public async Task GetStreamer_WhenDatabaseThrows_ReturnsFailure()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var factory = new Mock<IDbContextFactory<TwitchDbContext>>();
        factory
            .Setup(instance => instance.CreateDbContextAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("db down"));

        var controller = new TwitchUsersController(
            factory.Object,
            _twitchApi.Object,
            NullLogger<TwitchUsersController>.Instance
        );

        var response = await controller.GetStreamer(cancellationToken);

        var result = Assert.IsType<OkObjectResult>(response.Result);
        var payload = Assert.IsType<OperationResult<TwitchUserDto>>(result.Value);

        Assert.False(payload.Success);
        Assert.Null(payload.Result);
        Assert.False(string.IsNullOrWhiteSpace(payload.ErrorMessage));
        Assert.Equal(HttpStatusCode.InternalServerError, payload.StatusCode);
    }
}
