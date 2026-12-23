using MARS.Admin.Api.Contracts;
using MARS.Admin.Api.Dashboard;
using MARS.Admin.Api.Hubs;
using MARS.Admin.Domain.Entities;
using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts;
using MARS.Shared.Contracts.Messaging;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MARS.Admin.Api.Dashboard.Listeners;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class RewardInputChatEventListener(
    IDbContextFactory<AdminDbContext> dbFactory,
    IHubContext<DashboardHub, IDashboardHubClient> hub,
    ILogger<RewardInputChatEventListener> logger
) : MarsEventListener<RewardInputChatMessageEvent>
{
    protected override async Task HandleCore(
        RewardInputChatMessageEvent message,
        CancellationToken ct
    )
    {
        await EventLogWriter.WriteAsync(
            dbFactory,
            hub,
            nameof(RewardInputChatMessageEvent),
            "twitch-core",
            message.Message.UserName,
            message,
            logger,
            ct
        );
    }
}
