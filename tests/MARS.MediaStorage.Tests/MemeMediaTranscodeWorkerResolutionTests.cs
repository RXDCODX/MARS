using MARS.MediaStorage.Models;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace MARS.MediaStorage.Tests;

/// <summary>
/// Воркер перекодирования должен собираться контейнером без настроек Telegram:
/// отчёт уходит через MARS.Telegram gRPC, и отсутствие токена/клиента не должно
/// ронять хост.
/// </summary>
public class MemeMediaTranscodeWorkerResolutionTests
{
    [Fact]
    public void WorkerResolvesWithoutTelegramToken()
    {
        var memes = new Mock<IRandomMemeService>();
        var services = new ServiceCollection();

        services.AddSingleton(memes.Object);
        services.AddSingleton(Mock.Of<IMemeTranscodeDigestRepository>());
        services.AddSingleton(Mock.Of<IMediaGitService>());
        services.AddSingleton(
            new MemeMediaPreparationService(
                Mock.Of<IWebHostEnvironment>(e => e.WebRootPath == Directory.GetCurrentDirectory()),
                Mock.Of<IMediaTranscoder>(),
                NullLogger<MemeMediaPreparationService>.Instance
            )
        );
        services.AddSingleton<ILogger<MemeMediaTranscodeWorker>>(
            NullLogger<MemeMediaTranscodeWorker>.Instance
        );
        services.AddSingleton<IMarsGrpcClient>(Mock.Of<IMarsGrpcClient>());

        using var provider = services.BuildServiceProvider();

        var worker = ActivatorUtilities.CreateInstance<MemeMediaTranscodeWorker>(provider);

        Assert.NotNull(worker);
    }
}
