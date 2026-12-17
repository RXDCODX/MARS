using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Http;
using MARS.Shared.Kernel.Concurrency;
using MARS.Shared.Kernel.Observability;
using MARS.WaifuGacha.Infrastructure.Postgres.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.WaifuGacha.Tests.Controllers;

internal static class ControllerMergeWaifuServiceFactory
{
    public static MergeWaifuService Create(WaifuTestDbContextFactory factory)
    {
        var helper = new WaifuRollEnsurenceService(
            NullLogger<WaifuRollEnsurenceService>.Instance,
            Mock.Of<IMarsGrpcClient>(),
            factory
        );
        var roll = new WaifuRollService(
            factory,
            NullLogger<WaifuRollService>.Instance,
            Mock.Of<IBusinessActivityLogger>(),
            helper,
            new KeyedAsyncLock(),
            new RollCooldownConfigurationService(
                factory,
                NullLogger<RollCooldownConfigurationService>.Instance
            )
        );

        return new MergeWaifuService(factory, roll, helper, Mock.Of<IBusinessActivityLogger>());
    }
}
