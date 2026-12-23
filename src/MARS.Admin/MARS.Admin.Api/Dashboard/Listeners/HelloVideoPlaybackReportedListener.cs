using MARS.Admin.Api.Dashboard;
using MARS.Admin.Api.Hubs;
using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Messaging;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MARS.Admin.Api.Dashboard.Listeners;

/// <summary>
/// Пишет итог проигрывания hello-video в журнал активности дашборда.
/// </summary>
/// <remarks>
/// hello-video больше не публикует общий <c>RewardRedeemedEvent</c>, поэтому
/// без этого листенера показы пропали бы из журнала Admin.
/// </remarks>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class HelloVideoPlaybackReportedListener(
    IDbContextFactory<AdminDbContext> dbFactory,
    IHubContext<DashboardHub, IDashboardHubClient> hub,
    ILogger<HelloVideoPlaybackReportedListener> logger
) : MarsEventListener<OverlayPlaybackReportedEvent>
{
    protected override async Task HandleCore(
        OverlayPlaybackReportedEvent message,
        CancellationToken ct
    )
    {
        await EventLogWriter.WriteAsync(
            dbFactory,
            hub,
            nameof(OverlayPlaybackReportedEvent),
            "alerts",
            null,
            message,
            logger,
            ct
        );
    }
}
