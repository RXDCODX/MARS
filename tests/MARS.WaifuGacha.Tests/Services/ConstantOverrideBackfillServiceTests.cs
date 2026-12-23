using MARS.Platform.Infrastructure.Grpc.Admin;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Constants.WaifuGacha;
using MARS.WaifuGacha.Domain.Entities;
using MARS.WaifuGacha.Infrastructure.Postgres.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.WaifuGacha.Tests.Services;

/// <summary>
/// Очередь переноса WaifuGachaRootState в Admin: при ошибке записи строки
/// остаются, после успешной отправки удаляются и применяются локально.
/// </summary>
public sealed class ConstantOverrideBackfillServiceTests
{
    [Fact]
    public async Task KeepsRowsOnAdminFailureAndDeletesAfterSuccess()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = new WaifuTestDbContextFactory();

        await using (var dbContext = await factory.CreateDbContextAsync(cancellationToken))
        {
            dbContext.ConstantOverrideBackfill.RemoveRange(
                await dbContext.ConstantOverrideBackfill.ToListAsync(cancellationToken)
            );
            await dbContext.SaveChangesAsync(cancellationToken);
            dbContext.ConstantOverrideBackfill.AddRange(
                new WaifuGachaConstantOverrideBackfill
                {
                    Key = WaifuGachaConstants.WaifuRollCooldownMinutes,
                    Value = "5",
                },
                new WaifuGachaConstantOverrideBackfill
                {
                    Key = WaifuGachaConstants.FumoRollCooldownMinutes,
                    Value = "10",
                }
            );
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var failedAdmin = new Mock<IAdminConstantOverrideApi>();
        failedAdmin
            .Setup(api =>
                api.SetOverrideAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new InvalidOperationException("admin unavailable"));
        var failedApplier = new Mock<IConstantsOverrideApplier>();

        var failedService = new ConstantOverrideBackfillService(
            factory,
            failedAdmin.Object,
            NullLogger<ConstantOverrideBackfillService>.Instance,
            failedApplier.Object
        );
        await failedService.StartAsync(cancellationToken);
        await failedService.ExecuteTask!;
        failedService.Dispose();

        await using (var afterFailure = await factory.CreateDbContextAsync(cancellationToken))
        {
            Assert.Equal(
                2,
                await afterFailure.ConstantOverrideBackfill.CountAsync(cancellationToken)
            );
        }
        failedApplier.Verify(
            applier => applier.Apply(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()),
            Times.Never
        );

        List<(string Key, string Value)> calls = [];
        var admin = new Mock<IAdminConstantOverrideApi>();
        admin
            .Setup(api =>
                api.SetOverrideAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback(
                (string key, string value, string? _, CancellationToken _) =>
                    calls.Add((key, value))
            )
            .Returns(Task.CompletedTask);
        var applier = new Mock<IConstantsOverrideApplier>();

        var service = new ConstantOverrideBackfillService(
            factory,
            admin.Object,
            NullLogger<ConstantOverrideBackfillService>.Instance,
            applier.Object
        );
        await service.StartAsync(cancellationToken);
        await service.ExecuteTask!;
        service.Dispose();

        await using var final = await factory.CreateDbContextAsync(cancellationToken);
        Assert.Equal(0, await final.ConstantOverrideBackfill.CountAsync(cancellationToken));
        Assert.Equal(
            [
                (WaifuGachaConstants.FumoRollCooldownMinutes, "10"),
                (WaifuGachaConstants.WaifuRollCooldownMinutes, "5"),
            ],
            calls
        );
        applier.Verify(
            target => target.Apply(WaifuGachaConstants.WaifuRollCooldownMinutes, "5", "updated"),
            Times.Once
        );
        applier.Verify(
            target => target.Apply(WaifuGachaConstants.FumoRollCooldownMinutes, "10", "updated"),
            Times.Once
        );
    }
}
