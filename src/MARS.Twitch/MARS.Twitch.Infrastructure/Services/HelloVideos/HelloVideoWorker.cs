using Grpc.Core;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Extensions;
using MARS.Twitch.Infrastructure.Services.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TwitchLib.Client.Events;
using TwitchLib.Client.Interfaces;

namespace MARS.Twitch.Infrastructure.Services.HelloVideos;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class HelloVideoWorker(
    IDbContextFactory<TwitchDbContext> dbContextFactory,
    IMarsGrpcClient grpcClient,
    ILogger<HelloVideoWorker> logger,
    IHostApplicationLifetime hostApplicationLifetime,
    IServiceScopeFactory serviceScopeFactory,
    ITwitchClient client,
    ITwitchEventValidationService validator
) : BackgroundService
{
    /// <summary>
    /// Сколько попытка считается живой, пока подтверждение не пришло. С запасом
    /// покрывает pickup + проигрывание + повтор, чтобы сообщение зрителя в это
    /// окно не запускало второй алерт.
    /// </summary>
    private static readonly TimeSpan PendingWindow = TimeSpan.FromMinutes(15);

    private readonly IMarsGrpcClient _grpcClient = grpcClient;
    private readonly CancellationToken _token = hostApplicationLifetime.ApplicationStopping;

    /// <summary>
    /// Аудит №17: неограниченный List заменён на bounded FIFO-кэш последних
    /// обработанных сообщений, чтобы список не рос бесконечно на долгоживущем
    /// канале.
    /// </summary>
    private readonly RecentMessageTracker _recentMessages = new(capacity: 5000);

    public bool IsServiceActive { get; set; } = true;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        client.OnMessageReceived += OnMessageReceived;

        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));

            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await SweepStaleAttemptsAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    logger.LogException(exception);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Остановка сервиса — ожидаемое завершение цикла.
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        client.OnMessageReceived -= OnMessageReceived;
        await base.StopAsync(cancellationToken);
    }

    public async Task OnMessageReceived(object? sender, OnMessageReceivedArgs args)
    {
        var result = await validator
            .ForMessageReceived(args)
            .RequireChannel()
            .RequireServiceActive(IsServiceActive)
            .SkipBlacklisted()
            .ValidateWithResponseAsync(args.ChatMessage.Username);

        if (result.IsInvalid)
        {
            return;
        }

        await Task.Run(
            async () =>
            {
                try
                {
                    // Два разных времени, и это не одно и то же.
                    //
                    // `nowUtc` идёт в сравнение календарных дат с LastTimeNotif,
                    // который приходит из базы с Kind=Utc. При положительном
                    // смещении в первые часы после полуночи локальное сегодня на
                    // день позже прочитанного значения, и «уже показывали сегодня»
                    // переставало быть верным: видео показывалось зрителю повторно.
                    //
                    // `localNow` определяет день недели, потому что «пятница» —
                    // правило для зрителя, а не для сервера. На UTC оно уехало бы
                    // на смещение: при UTC+3 это пятница 03:00, то есть в пятницу
                    // после полуночи видео показывали, а в субботу до трёх — нет.
                    var nowUtc = DateTime.UtcNow;
                    var localNow = DateTime.Now;
                    await using var dbContext = await dbContextFactory.CreateDbContextAsync(_token);
                    bool hasFumo;
                    try
                    {
                        hasFumo = await _grpcClient.WaifuGacha.HasFumoUserAsync(
                            args.ChatMessage.UserId,
                            _token
                        );
                    }
                    catch (OperationCanceledException) when (_token.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (RpcException ex)
                    {
                        logger.LogWarning(
                            ex,
                            "Failed to check fumo user for {UserId}",
                            args.ChatMessage.UserId
                        );
                        hasFumo = false;
                    }

                    if (localNow.DayOfWeek == DayOfWeek.Friday && hasFumo)
                    {
                        return;
                    }

                    if (_recentMessages.TryMarkSeen(args.ChatMessage.Id))
                    {
                        return;
                    }

                    var notifUser = await dbContext.HelloVideosUsers.FirstOrDefaultAsync(
                        e => e.TwitchId == args.ChatMessage.UserId,
                        _token
                    );

                    if (notifUser is null || !notifUser.IsEnabled)
                    {
                        return;
                    }

                    if (
                        HelloVideoEligibility.IsInCooldown(notifUser.CooldownUntil, nowUtc)
                        || HelloVideoEligibility.IsPending(
                            notifUser.LastAttemptStatus,
                            notifUser.LastAttemptAt,
                            nowUtc,
                            PendingWindow
                        )
                        || !HelloVideoEligibility.ShouldNotify(notifUser.LastTimeNotif, nowUtc)
                    )
                    {
                        return;
                    }

                    // LastTimeNotif двигается только после подтверждения показа.
                    // До этого попытка помечается pending, чтобы следующее
                    // сообщение не запустило второй алерт поверх первого.
                    var attemptId = Guid.NewGuid();
                    notifUser.LastAttemptAt = nowUtc;
                    notifUser.LastAttemptStatus = HelloVideoAttemptStatus.Pending;
                    notifUser.LastAttemptError = null;
                    notifUser.LastAttemptCorrelationId = attemptId;
                    await dbContext.SaveChangesAsync(_token);

                    var alert = new HelloVideoAlertDto
                    {
                        AttemptId = attemptId,
                        TwitchId = args.ChatMessage.UserId,
                        DisplayName = args.ChatMessage.DisplayName,
                        Message = args.ChatMessage.Message,
                        ChatColor = TwitchUserEntity.FromOnMessageReceivedArgs(args)?.ChatColor,
                        MediaInfoId = notifUser.MediaInfoId,
                    };

                    bool sent;
                    try
                    {
                        sent = await SendAlertAsync(alert);
                    }
                    catch (Exception exception)
                    {
                        logger.LogException(exception);
                        await MarkAttemptFailedAsync(
                            dbContext,
                            notifUser,
                            nowUtc,
                            "publish-failed",
                            _token
                        );
                        return;
                    }

                    if (!sent)
                    {
                        await MarkAttemptFailedAsync(
                            dbContext,
                            notifUser,
                            nowUtc,
                            "media-missing",
                            _token
                        );
                    }
                }
                catch (Exception ex)
                {
                    logger.LogException(ex);
                }
            },
            _token
        );
    }

    public async Task<string?> TestVideo(string name, string? color = "white")
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var normalized = name.Trim().TrimStart('@');

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(_token);
        var user = await dbContext
            .HelloVideosUsers.Include(e => e.TwitchUser)
            .FirstOrDefaultAsync(
                e =>
                    e.TwitchUser != null
                    && EF.Functions.ILike(e.TwitchUser.DisplayName, normalized),
                _token
            );

        if (user is null)
        {
            return null;
        }

        var nowUtc = DateTime.UtcNow;
        var attemptId = Guid.NewGuid();
        user.LastAttemptAt = nowUtc;
        user.LastAttemptStatus = HelloVideoAttemptStatus.Pending;
        user.LastAttemptError = null;
        user.LastAttemptCorrelationId = attemptId;
        await dbContext.SaveChangesAsync(_token);

        var alert = new HelloVideoAlertDto
        {
            AttemptId = attemptId,
            TwitchId = user.TwitchId,
            DisplayName = name.Trim(),
            Message = string.Empty,
            ChatColor = color,
            MediaInfoId = user.MediaInfoId,
        };

        var sent = await SendAlertAsync(alert);

        if (!sent)
        {
            await MarkAttemptFailedAsync(dbContext, user, nowUtc, "media-missing", _token);
            return null;
        }

        return user.TwitchUser?.DisplayName;
    }

    private async Task<bool> SendAlertAsync(HelloVideoAlertDto alert)
    {
        await using var scope = serviceScopeFactory.CreateAsyncScope();
        var notifier = scope.ServiceProvider.GetRequiredService<IHelloVideoNotifier>();

        return await notifier.SendAlertAsync(alert);
    }

    private static async Task MarkAttemptFailedAsync(
        TwitchDbContext dbContext,
        HelloVideosUsers user,
        DateTime nowUtc,
        string error,
        CancellationToken cancellationToken
    )
    {
        user.LastAttemptStatus = HelloVideoAttemptStatus.Failed;
        user.LastAttemptError = error;
        user.LastAttemptCorrelationId = null;
        user.ConsecutiveFailures++;
        user.CooldownUntil = HelloVideoEligibility.NextCooldown(nowUtc, user.ConsecutiveFailures);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Закрывает попытки, чьё подтверждение потерялось вместе с рестартом
    /// MARS.Alerts: pending-реестр там живёт в памяти.
    /// </summary>
    private async Task SweepStaleAttemptsAsync(CancellationToken cancellationToken)
    {
        var nowUtc = DateTime.UtcNow;
        var threshold = nowUtc - PendingWindow;

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var stale = await dbContext
            .HelloVideosUsers.Where(e =>
                e.LastAttemptStatus == HelloVideoAttemptStatus.Pending
                && e.LastAttemptAt != null
                && e.LastAttemptAt < threshold
            )
            .ToListAsync(cancellationToken);

        if (stale.Count == 0)
        {
            return;
        }

        foreach (var entry in stale)
        {
            entry.LastAttemptStatus = HelloVideoAttemptStatus.Failed;
            entry.LastAttemptError = "pending-timeout";
            // Корреляцию не чистим: поздний успешный итог должен уметь
            // перевести строку в played и всё-таки засчитать показ.
            entry.ConsecutiveFailures++;
            entry.CooldownUntil = HelloVideoEligibility.NextCooldown(
                nowUtc,
                entry.ConsecutiveFailures
            );
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Закрыто зависших hello-video попыток: {Count}", stale.Count);
    }
}
