using Grpc.Core;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Telegram;
using MARS.Shared.Contracts.TelegramAdmin;
using MARS.Videos365.Application.Ports;
using MARS.Videos365.Application.Services;
using MARS.Videos365.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace MARS.Videos365.Tests;

/// <summary>
/// Уведомление администраторов о недоступности сайта-источника.
/// Сеть не используется: мессенджер подменён, поведение считается.
/// </summary>
public class SiteUnavailableNotifierTests
{
    private const long FirstAdmin = 1001;
    private const long SecondAdmin = 1002;

    private static readonly Uri Site = new("https://example.test");

    private readonly List<AdminMessageRequest> _sent = [];

    private sealed class RecordingAdminApi : ITelegramAdminApi
    {
        private readonly List<AdminMessageRequest> _sent;
        private readonly IReadOnlyCollection<long> _failing;

        public RecordingAdminApi(List<AdminMessageRequest> sent, params long[] failing)
        {
            _sent = sent;
            _failing = failing;
        }

        public Task<AdminMessageReply> SendToAdminsAsync(
            AdminMessageRequest request,
            CancellationToken cancellationToken = default
        )
        {
            // failing simulation by recipients 0
            if (_failing.Count > 0)
            {
                throw new InvalidOperationException("chat is blocked");
            }

            _sent.Add(request);
            return Task.FromResult(new AdminMessageReply { Recipients = 2 });
        }
    }

    private static SiteUnavailableNotifier Build(
        List<AdminMessageRequest> sent,
        IReadOnlyCollection<long> failing,
        params long[] admins
    ) =>
        new(
            new RecordingAdminApi(sent, [.. failing]),
            NullLogger<SiteUnavailableNotifier>.Instance
        );

    [Fact]
    public async Task NotifyAsync_SendsMessageToEveryAdmin()
    {
        var ct = TestContext.Current.CancellationToken;
        var notifier = Build(_sent, []);

        var result = await notifier.NotifyAsync(Site, new InvalidOperationException("down"), ct);

        Assert.True(result.Success);
        Assert.Equal(2, result.Result);
        Assert.Single(_sent);
    }

    [Fact]
    public async Task NotifyAsync_IncludesSiteAndErrorMessage()
    {
        var ct = TestContext.Current.CancellationToken;
        var notifier = Build(_sent, []);

        await notifier.NotifyAsync(Site, new InvalidOperationException("dns is down"), ct);

        Assert.Contains("example.test", _sent.Single().Message);
        Assert.Contains("dns is down", _sent.Single().Message);
    }

    [Fact]
    public async Task NotifyAsync_Fails_WhenEveryAdminFails()
    {
        var ct = TestContext.Current.CancellationToken;
        var notifier = Build(_sent, [FirstAdmin]);

        var result = await notifier.NotifyAsync(Site, new InvalidOperationException("down"), ct);

        Assert.False(result.Success);
    }

    [Fact]
    public async Task NotifyAsync_Fails_WhenNoAdminsConfigured()
    {
        var ct = TestContext.Current.CancellationToken;
        var api = new Mock<ITelegramAdminApi>();
        api.Setup(x =>
                x.SendToAdminsAsync(It.IsAny<AdminMessageRequest>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new AdminMessageReply { Recipients = 0 });
        var notifier = new SiteUnavailableNotifier(
            api.Object,
            NullLogger<SiteUnavailableNotifier>.Instance
        );

        var result = await notifier.NotifyAsync(Site, new InvalidOperationException("down"), ct);

        Assert.False(result.Success);
    }

    [Fact]
    public async Task NotifyAsync_Fails_WhenTelegramIsNotConfigured()
    {
        var ct = TestContext.Current.CancellationToken;
        var notifier = new SiteUnavailableNotifier(
            (ITelegramAdminApi?)null,
            NullLogger<SiteUnavailableNotifier>.Instance
        );

        var result = await notifier.NotifyAsync(Site, new InvalidOperationException("down"), ct);

        Assert.False(result.Success);
        Assert.Empty(_sent);
    }

    [Fact]
    public async Task NotifyAsync_PropagatesCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var api = new Mock<ITelegramAdminApi>();
        api.Setup(x =>
                x.SendToAdminsAsync(It.IsAny<AdminMessageRequest>(), It.IsAny<CancellationToken>())
            )
            .ThrowsAsync(new OperationCanceledException(cts.Token));
        var notifier = new SiteUnavailableNotifier(
            api.Object,
            NullLogger<SiteUnavailableNotifier>.Instance
        );

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            notifier.NotifyAsync(Site, new InvalidOperationException("down"), cts.Token)
        );
    }
}
