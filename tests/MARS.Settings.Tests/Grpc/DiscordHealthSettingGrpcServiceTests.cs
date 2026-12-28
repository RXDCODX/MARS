using Grpc.Core;
using MARS.Settings.Api.Grpc;
using MARS.Settings.Application;
using MARS.Settings.Infrastructure.Postgres.Repositories;
using MARS.Settings.Tests;
using Moq;
using ProtoSettings = MARS.Shared.Contracts.Settings.Control;

namespace MARS.Settings.Tests.Grpc;

public sealed class DiscordHealthSettingGrpcServiceTests : IDisposable
{
    private readonly SettingsTestDbContextFactory _factory = new();
    private readonly DiscordHealthCheckSettingService _service;
    private readonly DiscordHealthSettingGrpcService _grpc;

    public DiscordHealthSettingGrpcServiceTests()
    {
        _service = new DiscordHealthCheckSettingService(
            new DiscordHealthCheckSettingRepository(_factory),
            new RecordingActivityLogger(),
            TimeProvider.System
        );
        _grpc = new DiscordHealthSettingGrpcService(_service);
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task GetReturnsUnconfiguredForSeededEmptySetting()
    {
        var response = await _grpc.GetDiscordHealthSetting(
            new ProtoSettings.GetDiscordHealthSettingRequest(),
            Mock.Of<ServerCallContext>()
        );

        Assert.False(response.Configured);
        Assert.Equal(0UL, response.ChannelId);
        Assert.NotEmpty(response.UpdatedAtUtc);
    }

    [Fact]
    public async Task SetPersistsChannelAndGetReturnsIt()
    {
        var context = Mock.Of<ServerCallContext>();

        var set = await _grpc.SetDiscordHealthSetting(
            new ProtoSettings.SetDiscordHealthSettingRequest { ChannelId = 1234567890123456789UL },
            context
        );
        var get = await _grpc.GetDiscordHealthSetting(
            new ProtoSettings.GetDiscordHealthSettingRequest(),
            context
        );

        Assert.True(set.Configured);
        Assert.Equal(1234567890123456789UL, set.ChannelId);
        Assert.True(get.Configured);
        Assert.Equal(1234567890123456789UL, get.ChannelId);
        Assert.True(DateTimeOffset.TryParse(get.UpdatedAtUtc, out _));
    }

    [Fact]
    public async Task SetWithoutChannelClears()
    {
        var context = Mock.Of<ServerCallContext>();
        await _grpc.SetDiscordHealthSetting(
            new ProtoSettings.SetDiscordHealthSettingRequest { ChannelId = 55 },
            context
        );

        var cleared = await _grpc.SetDiscordHealthSetting(
            new ProtoSettings.SetDiscordHealthSettingRequest(),
            context
        );

        Assert.False(cleared.Configured);
        Assert.Equal(0UL, cleared.ChannelId);
    }

    [Fact]
    public async Task SetZeroChannelThrowsInvalidArgument()
    {
        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            _grpc.SetDiscordHealthSetting(
                new ProtoSettings.SetDiscordHealthSettingRequest { ChannelId = 0 },
                Mock.Of<ServerCallContext>()
            )
        );

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
    }
}
