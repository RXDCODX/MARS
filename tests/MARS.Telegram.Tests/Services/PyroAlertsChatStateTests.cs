using MARS.Platform.Infrastructure.Grpc.Admin;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Constants.Telegram;
using MARS.Shared.Kernel.Observability;
using MARS.Telegram.Infrastructure.MTProto.PyroAlerts;
using Microsoft.Extensions.Logging;
using Moq;

namespace MARS.Telegram.Tests.Services;

public class PyroAlertsChatStateTests
{
    [Fact]
    public async Task SetStoppedPersistsThroughAdminAndAppliesLocally()
    {
        var constants = new FakeConstantsProvider();
        var admin = new Mock<IAdminConstantOverrideApi>();
        var applier = CreateApplier(constants);
        var state = new PyroAlertsChatState(
            constants,
            Mock.Of<IBusinessActivityLogger>(),
            admin.Object,
            applier.Object
        );
        var cancellationToken = TestContext.Current.CancellationToken;

        Assert.True(await state.SetStoppedAsync(true, cancellationToken));
        Assert.True(await state.IsStoppedAsync(cancellationToken));
        Assert.Equal("true", constants.Get(TelegramSettingsKeys.PyroAlertsChatIsStopped));
        admin.Verify(
            api =>
                api.SetOverrideAsync(
                    TelegramSettingsKeys.PyroAlertsChatIsStopped,
                    "true",
                    null,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );

        Assert.False(await state.SetStoppedAsync(false, cancellationToken));
        Assert.Equal("false", constants.Get(TelegramSettingsKeys.PyroAlertsChatIsStopped));
    }

    [Fact]
    public async Task AdminFailureFallsBackToSessionAndLogsKeyOnly()
    {
        var constants = new FakeConstantsProvider();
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
            .ThrowsAsync(new InvalidOperationException("secret-value"));
        var logger = new Mock<ILogger<PyroAlertsChatState>>();
        var state = new PyroAlertsChatState(
            constants,
            Mock.Of<IBusinessActivityLogger>(),
            admin.Object,
            logger: logger.Object
        );

        Assert.True(await state.SetStoppedAsync(true, TestContext.Current.CancellationToken));
        Assert.True(await state.IsStoppedAsync(TestContext.Current.CancellationToken));
        Assert.Null(constants.Get(TelegramSettingsKeys.PyroAlertsChatIsStopped));
        logger.Verify(
            target =>
                target.Log(
                    LogLevel.Warning,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>(
                        (value, _) =>
                            value
                                .ToString()!
                                .Contains(
                                    TelegramSettingsKeys.PyroAlertsChatIsStopped,
                                    StringComparison.Ordinal
                                )
                            && !value.ToString()!.Contains("secret-value", StringComparison.Ordinal)
                    ),
                    It.IsAny<Exception?>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()
                ),
            Times.Once
        );
    }

    private static Mock<IConstantsOverrideApplier> CreateApplier(FakeConstantsProvider constants)
    {
        var applier = new Mock<IConstantsOverrideApplier>();
        applier
            .Setup(target =>
                target.Apply(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())
            )
            .Callback(
                (string key, string value, string _) =>
                {
                    constants.Set(key, value);
                }
            );
        return applier;
    }
}
