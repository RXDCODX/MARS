using System.Reflection;
using MARS.Shared.Kernel.Observability;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Infrastructure.MTProto.PrivateChannelsResender;
using MARS.Telegram.Infrastructure.MTProto.Services;
using MARS.Telegram.Infrastructure.Postgres.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace MARS.Telegram.Tests.Services;

/// <summary>
/// Служба случайных мемов не должна оставлять необработанный
/// <see cref="OperationCanceledException"/> в fire-and-forget инициализации при
/// остановке хоста.
/// </summary>
public class TelegramRandomMemServiceTests
{
    [Fact]
    public async Task ConnectAsync_CompletesNormally_WhenCancelled()
    {
        var provider = new Mock<IWTelegramChannelClientProvider>();
        provider
            .Setup(clientProvider => clientProvider.GetClientAsync(It.IsAny<CancellationToken>()))
            .Returns(
                (CancellationToken token) =>
                    Task.FromException<IWTelegramChannelClient>(
                        new OperationCanceledException(token)
                    )
            );
        var serviceProvider = new Mock<IServiceProvider>();
        serviceProvider.Setup(sp => sp.GetService(typeof(ChatDbContext))).Returns((object?)null);
        var scope = new Mock<IServiceScope>();
        scope.SetupGet(item => item.ServiceProvider).Returns(serviceProvider.Object);
        var scopeFactory = new Mock<IServiceScopeFactory>();
        scopeFactory.Setup(factory => factory.CreateScope()).Returns(scope.Object);

        using var service = new TelegramRandomMemService(
            NullLogger<TelegramRandomMemService>.Instance,
            provider.Object,
            Options.Create(new TelegramConfiguration { RandomMemChannelIds = [123] }),
            scopeFactory.Object,
            Mock.Of<IMemoryMediaUploader>(),
            Mock.Of<IHostApplicationLifetime>(),
            Mock.Of<IBusinessActivityLogger>()
        );
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var method = typeof(TelegramRandomMemService).GetMethod(
            "ConnectAsync",
            BindingFlags.Instance | BindingFlags.NonPublic
        )!;

        var task = (Task)method.Invoke(service, [cts.Token])!;

        await task;
        provider.Verify(clientProvider => clientProvider.GetClientAsync(cts.Token), Times.Once);
    }
}
