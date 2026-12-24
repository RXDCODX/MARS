using Grpc.Core;
using MARS.Admin.Api.Grpc;
using MARS.Admin.Api.Services;
using MARS.Admin.Tests.Services;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Contracts.Admin;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Wolverine;
using ConstantOverrideEntity = MARS.Admin.Domain.Entities.ConstantOverride;

namespace MARS.Admin.Tests.Grpc;

/// <summary>
/// Прямой вызов gRPC-сервиса: подписчик получает все действующие
/// переопределения, строки без значения не отдаются; SetOverride пишет в базу,
/// валидирует вход и публикует событие изменения.
/// </summary>
public sealed class ConstantOverrideGrpcServiceTests : IDisposable
{
    private readonly AdminDbContextFactory _factory = new();
    private readonly string _constantsPath;
    private readonly List<ConstantOverrideChangedEvent> _published = [];

    public ConstantOverrideGrpcServiceTests()
    {
        _constantsPath = Path.Combine(
            Path.GetTempPath(),
            $"mars-constants-{Guid.NewGuid():N}.constants"
        );
        File.WriteAllLines(_constantsPath, ["TEST_KEY=default-value"]);
    }

    [Fact]
    public async Task GetOverridesReturnsEveryStoredValue()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await using (var dbContext = await _factory.CreateDbContextAsync(cancellationToken))
        {
            // База клонируется из шаблона с уже применёнными миграциями, а
            // миграция ConstantOverrides копирует сид RootState — чистим,
            // чтобы проверка не зависела от сида.
            await dbContext.ConstantOverrides.ExecuteDeleteAsync(cancellationToken);
            await dbContext.ConstantOverrides.AddRangeAsync(
                new ConstantOverrideEntity
                {
                    Key = "B_KEY",
                    Value = "second",
                    UpdatedAt = DateTime.UtcNow,
                },
                new ConstantOverrideEntity
                {
                    Key = "A_KEY",
                    Value = "first",
                    UpdatedAt = DateTime.UtcNow,
                },
                new ConstantOverrideEntity
                {
                    Key = "EMPTY_KEY",
                    Value = string.Empty,
                    UpdatedAt = DateTime.UtcNow,
                },
                new ConstantOverrideEntity
                {
                    Key = "NULL_KEY",
                    Value = null,
                    UpdatedAt = DateTime.UtcNow,
                }
            );
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var service = CreateService();
        var reply = await service.GetOverrides(
            new GetConstantOverridesRequest(),
            Mock.Of<ServerCallContext>()
        );

        Assert.Equal(["A_KEY", "B_KEY", "EMPTY_KEY"], reply.Overrides.Select(entry => entry.Key));
        Assert.Equal("first", reply.Overrides[0].Value);
        Assert.Equal(string.Empty, reply.Overrides[2].Value);
    }

    [Fact]
    public async Task SetOverrideUpsertsAndPublishesEvent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var bus = CreateBus();
        var activity = new Mock<IBusinessActivityLogger>();
        var service = CreateService(bus.Object, activity.Object);
        await ClearOverridesAsync(cancellationToken);

        var created = await service.SetOverride(
            new SetConstantOverrideRequest
            {
                Key = "TEST_KEY",
                Value = "v1",
                Description = "первое",
            },
            Mock.Of<ServerCallContext>()
        );
        var updated = await service.SetOverride(
            new SetConstantOverrideRequest
            {
                Key = "TEST_KEY",
                Value = "v2",
                Description = "второе",
            },
            Mock.Of<ServerCallContext>()
        );

        Assert.Equal("TEST_KEY", created.Key);
        Assert.Equal("v1", created.Value);
        Assert.Equal("TEST_KEY", updated.Key);
        Assert.Equal("v2", updated.Value);
        Assert.Equal(2, _published.Count);
        Assert.All(_published, change => Assert.Equal("updated", change.ChangeKind));
        Assert.Equal(["v1", "v2"], _published.Select(change => change.Value));

        await using (var dbContext = await _factory.CreateDbContextAsync(cancellationToken))
        {
            var stored = await dbContext.ConstantOverrides.SingleAsync(
                row => row.Key == "TEST_KEY",
                cancellationToken
            );
            Assert.Equal("v2", stored.Value);
            Assert.Equal("второе", stored.Description);
        }

        activity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "admin-constant-override"
                        && entry.Action == "upserted"
                        && entry.SubjectId == "TEST_KEY"
                    )
                ),
            Times.Exactly(2)
        );
    }

    [Theory]
    [InlineData("", "value")]
    [InlineData("   ", "value")]
    [InlineData("TEST_KEY", "")]
    [InlineData("TEST_KEY", "   ")]
    [InlineData("UNKNOWN_KEY", "value")]
    public async Task SetOverrideRejectsInvalidInputWithoutPublishing(string key, string value)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var bus = CreateBus();
        var service = CreateService(bus.Object);
        await ClearOverridesAsync(cancellationToken);

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            service.SetOverride(
                new SetConstantOverrideRequest { Key = key, Value = value },
                Mock.Of<ServerCallContext>()
            )
        );

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        Assert.Empty(_published);

        await using var dbContext = await _factory.CreateDbContextAsync(cancellationToken);
        Assert.Empty(await dbContext.ConstantOverrides.ToListAsync(cancellationToken));
    }

    public void Dispose()
    {
        _factory.Dispose();

        if (File.Exists(_constantsPath))
        {
            File.Delete(_constantsPath);
        }
    }

    private ConstantOverrideGrpcService CreateService(
        IMessageBus? bus = null,
        IBusinessActivityLogger? activity = null
    ) =>
        new(
            _factory,
            new ConstantOverrideAdminService(
                _factory,
                activity ?? Mock.Of<IBusinessActivityLogger>(),
                Options.Create(new ConstantsOptions { FileName = _constantsPath }),
                NullLogger<ConstantOverrideAdminService>.Instance,
                bus
            )
        );

    private Mock<IMessageBus> CreateBus()
    {
        var bus = new Mock<IMessageBus>();
        bus.Setup(instance =>
                instance.PublishAsync(It.IsAny<object>(), It.IsAny<DeliveryOptions>())
            )
            .Returns(ValueTask.CompletedTask)
            .Callback(
                (object message, DeliveryOptions? _) =>
                {
                    if (message is ConstantOverrideChangedEvent change)
                    {
                        _published.Add(change);
                    }
                }
            );
        return bus;
    }

    private async Task ClearOverridesAsync(CancellationToken cancellationToken)
    {
        await using var dbContext = await _factory.CreateDbContextAsync(cancellationToken);
        await dbContext.ConstantOverrides.ExecuteDeleteAsync(cancellationToken);
    }
}
