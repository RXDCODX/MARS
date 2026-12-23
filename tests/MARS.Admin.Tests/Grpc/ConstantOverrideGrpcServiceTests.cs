using Grpc.Core;
using MARS.Admin.Api.Grpc;
using MARS.Admin.Tests.Services;
using MARS.Shared.Contracts.Admin;
using Microsoft.EntityFrameworkCore;
using Moq;
using ConstantOverrideEntity = MARS.Admin.Domain.Entities.ConstantOverride;

namespace MARS.Admin.Tests.Grpc;

/// <summary>
/// Прямой вызов gRPC-сервиса: подписчик получает все действующие
/// переопределения, строки без значения не отдаются.
/// </summary>
public sealed class ConstantOverrideGrpcServiceTests : IDisposable
{
    private readonly AdminDbContextFactory _factory = new();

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

        var service = new ConstantOverrideGrpcService(_factory);
        var reply = await service.GetOverrides(
            new GetConstantOverridesRequest(),
            Mock.Of<ServerCallContext>()
        );

        Assert.Equal(["A_KEY", "B_KEY", "EMPTY_KEY"], reply.Overrides.Select(entry => entry.Key));
        Assert.Equal("first", reply.Overrides[0].Value);
        Assert.Equal(string.Empty, reply.Overrides[2].Value);
    }

    public void Dispose() => _factory.Dispose();
}
