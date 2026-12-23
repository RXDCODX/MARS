using MARS.Platform.Infrastructure.Grpc.Admin;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Services.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Очередь переноса TwitchRootState в Admin: при ошибке записи строки остаются,
/// после успешной отправки удаляются и применяются локально.
/// </summary>
public sealed class ConstantOverrideBackfillServiceTests
{
    [Fact]
    public async Task KeepsRowsOnAdminFailureAndDeletesAfterSuccess()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var factory = new TwitchTestDbContextFactory();

        await using (var dbContext = await factory.CreateDbContextAsync(cancellationToken))
        {
            dbContext.ConstantOverrideBackfill.RemoveRange(
                await dbContext.ConstantOverrideBackfill.ToListAsync(cancellationToken)
            );
            await dbContext.SaveChangesAsync(cancellationToken);
            dbContext.ConstantOverrideBackfill.AddRange(
                new TwitchConstantOverrideBackfill
                {
                    Key = TwitchSettingsKeys.PuntoSwitcherFilterEnabled,
                    Value = "false",
                },
                new TwitchConstantOverrideBackfill
                {
                    Key = TwitchSettingsKeys.TekkenStreamsDiscordChannelId,
                    Value = "12345",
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

        await using var verification = await factory.CreateDbContextAsync(cancellationToken);
        Assert.Equal(0, await verification.ConstantOverrideBackfill.CountAsync(cancellationToken));
        Assert.Equal(
            [
                (TwitchSettingsKeys.PuntoSwitcherFilterEnabled, "false"),
                (TwitchSettingsKeys.TekkenStreamsDiscordChannelId, "12345"),
            ],
            calls
        );
        applier.Verify(
            target =>
                target.Apply(TwitchSettingsKeys.PuntoSwitcherFilterEnabled, "false", "updated"),
            Times.Once
        );
        applier.Verify(
            target =>
                target.Apply(TwitchSettingsKeys.TekkenStreamsDiscordChannelId, "12345", "updated"),
            Times.Once
        );
    }
}
