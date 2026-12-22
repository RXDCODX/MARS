using MARS.MediaStorage.Application.Git;
using MARS.MediaStorage.Application.Media;
using MARS.MediaStorage.Application.RandomMemes;
using MARS.MediaStorage.Domain.Entities;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Constants.MediaStorage;
using MARS.Shared.Contracts.TelegramAdmin;
using Microsoft.Extensions.Hosting;

namespace MARS.MediaStorage.Infrastructure.Media;

/// <summary>
/// Фоновый проход по файлам мемов: раз в три часа проверяет, что всё
/// проигрывается, и копит события перекодирования для суточного дайджеста.
/// </summary>
/// <remarks>
/// Перенос <c>TwitchMediaTranscodeWorker</c> монолита. Отчёт больше не уходит
/// сразу после прохода: он собирается из записей <see cref="MemeTranscodeConversion"/>
/// не чаще раза в сутки, поэтому рестарты контейнера и частые деплои не
/// превращаются в поток сообщений в Telegram.
/// <para>
/// Отправка идёт через gRPC MARS.Telegram; клиент gRPC может отсутствовать или
/// быть не настроен, и тогда сервис продолжает работать без Telegram, сохраняя
/// события перекодирования недоставленными.
/// </para>
/// </remarks>
public class MemeMediaTranscodeWorker(
    IRandomMemeService memeService,
    MemeMediaPreparationService preparationService,
    IMemeTranscodeDigestRepository digestRepository,
    IMarsGrpcClient? grpcClient,
    ILogger<MemeMediaTranscodeWorker> logger,
    IMediaGitService? gitService = null,
    IHostApplicationLifetime? applicationLifetime = null,
    TimeProvider? timeProvider = null
) : BackgroundService
{
    /// <summary>Интервал прохода. В монолите — три часа.</summary>
    public static readonly TimeSpan PassInterval = TimeSpan.FromHours(3);

    /// <summary>Дайджест отправляется не чаще одного раза в сутки.</summary>
    public static readonly TimeSpan DigestInterval = TimeSpan.FromHours(24);

    /// <summary>Доставленные записи хранятся как аудит и старше этого срока удаляются.</summary>
    public static readonly TimeSpan DigestRetention = TimeSpan.FromDays(30);

    private readonly SemaphoreSlim _runLock = new(1, 1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Первый проход откладывается до полного старта приложения: иначе
        // перекодирование мемов (и его логи) бежит до того, как хост начинает
        // слушать порт. В тестах lifetime не передаётся — проход идёт сразу.
        if (applicationLifetime is not null)
        {
            var started = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously
            );

            CancellationTokenRegistration registration = default;

            if (applicationLifetime.ApplicationStarted.IsCancellationRequested)
            {
                started.TrySetResult();
            }
            else
            {
                registration = applicationLifetime.ApplicationStarted.Register(() =>
                    started.TrySetResult()
                );
            }

            try
            {
                await started.Task.WaitAsync(stoppingToken);
            }
            finally
            {
                registration.Dispose();
            }
        }

        if (await _runLock.WaitAsync(0, stoppingToken))
        {
            try
            {
                await RunPassAsync(stoppingToken);
            }
            finally
            {
                _runLock.Release();
            }
        }

        using var timer = new PeriodicTimer(PassInterval, timeProvider ?? TimeProvider.System);

        while (
            !stoppingToken.IsCancellationRequested
            && await timer.WaitForNextTickAsync(stoppingToken)
        )
        {
            // Проход не накладывается на себя: перекодирование длиннее интервала,
            // и два прохода в одной службе жгли бы CPU вдвое.
            if (!await _runLock.WaitAsync(0, stoppingToken))
            {
                continue;
            }

            try
            {
                await RunPassAsync(stoppingToken);
            }
            finally
            {
                _runLock.Release();
            }
        }
    }

    /// <summary>
    /// Один проход: подготовить каждый конвертируемый файл, записать события
    /// перекодирования и отправить дайджест, если он назрел.
    /// </summary>
    public async Task RunPassAsync(CancellationToken cancellationToken)
    {
        try
        {
            var memeOrders = (await memeService.GetAllMemeOrdersAsync(cancellationToken)).ToList();

            foreach (var order in memeOrders.Where(order => !order.IsFileNotConvertable))
            {
                await ProcessOrderAsync(order, cancellationToken);
            }

            await CleanupDeliveredAsync(cancellationToken);
            await SendDigestIfDueAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("Проход перекодирования прерван остановкой сервиса");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось выполнить фоновую перекодировку медиа");
        }
    }

    private async Task ProcessOrderAsync(MemeOrder order, CancellationToken cancellationToken)
    {
        try
        {
            var result = await preparationService.PrepareAsync(
                order.FilePath,
                null,
                cancellationToken
            );

            if (!result.FileExists || result.Transcode is null)
            {
                return;
            }

            var outcome = result.Transcode;

            if (outcome.Error is not null)
            {
                logger.LogWarning(
                    "Не удалось перекодировать {FilePath}: {Error}. Файл помечен как неконвертируемый",
                    order.FilePath,
                    outcome.Error
                );

                await FlagAsNotConvertableAsync(order, cancellationToken);
                await RecordAsync(order, outcome, MemeTranscodeOrigin.Worker, cancellationToken);

                return;
            }

            if (!outcome.WasTranscoded)
            {
                return;
            }

            // Страховка от остаточной петли: если даже после перекода битрейт
            // ниже порога, следующий проход снова счёл бы файл проблемным.
            // Файл остаётся играбельным, но из обхода выводится.
            if (
                outcome.OutputBitrateKbps is not null
                && outcome.OutputBitrateKbps
                    < MemeMediaTranscodePolicyConstants.MinimumVideoBitrateKbps
            )
            {
                logger.LogWarning(
                    "После перекодирования {FilePath} битрейт остался {OutputKbps} kbps (< {Threshold}). Файл помечен как неконвертируемый",
                    order.FilePath,
                    outcome.OutputBitrateKbps,
                    MemeMediaTranscodePolicyConstants.MinimumVideoBitrateKbps
                );

                await FlagAsNotConvertableAsync(order, cancellationToken);
                await RecordAsync(
                    order,
                    outcome with
                    {
                        Error =
                            $"после перекодирования битрейт остался {outcome.OutputBitrateKbps} kbps",
                    },
                    MemeTranscodeOrigin.Worker,
                    cancellationToken
                );

                return;
            }

            logger.LogInformation(
                "Мем {FilePath} перекодирован: replaced={Replaced}, битрейт {SourceKbps} → {OutputKbps} kbps",
                order.FilePath,
                outcome.ReplacedOriginal,
                outcome.SourceProbe.BitrateKbps,
                outcome.OutputBitrateKbps
            );

            await RecordAsync(order, outcome, MemeTranscodeOrigin.Worker, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ошибка обработки файла {FilePath}", order.FilePath);
        }
    }

    private async Task FlagAsNotConvertableAsync(
        MemeOrder order,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await memeService.SetFileNotConvertableAsync(order.Id, true, cancellationToken);
            order.IsFileNotConvertable = true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Не удалось пометить файл {FilePath} как неконвертируемый",
                order.FilePath
            );
        }
    }

    private async Task RecordAsync(
        MemeOrder order,
        TranscodeOutcome outcome,
        MemeTranscodeOrigin origin,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await digestRepository.AddAsync(
                new MemeTranscodeConversion
                {
                    FilePath = order.FilePath,
                    Origin = origin,
                    Succeeded = outcome.Error is null,
                    ReplacedOriginal = outcome.ReplacedOriginal,
                    Error = outcome.Error,
                    SourceBitrateKbps = outcome.SourceProbe.BitrateKbps,
                    OutputBitrateKbps = outcome.OutputBitrateKbps,
                    OutputSizeBytes = outcome.OutputSizeBytes,
                    OccurredAtUtc = (timeProvider ?? TimeProvider.System).GetUtcNow(),
                },
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Не удалось записать событие перекодирования {FilePath}",
                order.FilePath
            );
        }
    }

    private async Task CleanupDeliveredAsync(CancellationToken cancellationToken)
    {
        try
        {
            var now = (timeProvider ?? TimeProvider.System).GetUtcNow();

            await digestRepository.DeleteDeliveredBeforeAsync(
                now - DigestRetention,
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Не удалось очистить старые записи дайджеста");
        }
    }

    private async Task SendDigestIfDueAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<MemeTranscodeConversion> pending;

        try
        {
            pending = await digestRepository.GetUndeliveredAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось прочитать неотправленные события перекодирования");

            return;
        }

        if (pending.Count == 0)
        {
            return;
        }

        var now = (timeProvider ?? TimeProvider.System).GetUtcNow();

        try
        {
            var lastDeliveredAt = await digestRepository.GetLastDeliveredAtAsync(cancellationToken);

            if (lastDeliveredAt is not null && now - lastDeliveredAt.Value < DigestInterval)
            {
                return;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось прочитать время последнего дайджеста");

            return;
        }

        var telegramApi = grpcClient?.Telegram?.Admin;

        if (telegramApi is null)
        {
            logger.LogInformation(
                "Дайджест о перекодировании не отправлен: Telegram gRPC не настроен, событий={Pending}",
                pending.Count
            );

            return;
        }

        var message = MemeMediaTranscodePolicy.BuildDigest(
            pending,
            now,
            await BuildGitNoteAsync(cancellationToken)
        );
        var parts = MemeMediaTranscodePolicy.SplitForTelegram(message);
        var allDelivered = parts.Count > 0;
        var allPartsHaveRecipientIds = true;
        var hadZeroRecipients = false;
        var hadPartialRecipients = false;
        Exception? sendError = null;
        HashSet<long>? commonRecipients = null;
        var commonRecipientCount = -1;

        foreach (var part in parts)
        {
            try
            {
                var reply = await telegramApi.SendToAdminsAsync(
                    new AdminMessageRequest { Service = "MARS.MediaStorage", Message = part },
                    cancellationToken
                );

                if (reply.Recipients <= 0)
                {
                    allDelivered = false;
                    hadZeroRecipients = true;
                    continue;
                }

                if (reply.RecipientIds.Count > 0)
                {
                    if (commonRecipients is null)
                    {
                        commonRecipients = [.. reply.RecipientIds];
                    }
                    else
                    {
                        commonRecipients.IntersectWith(reply.RecipientIds);
                    }
                }
                else
                {
                    allPartsHaveRecipientIds = false;
                }

                if (commonRecipientCount < 0)
                {
                    commonRecipientCount = reply.Recipients;
                }
                else if (commonRecipientCount != reply.Recipients)
                {
                    hadPartialRecipients = true;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                allDelivered = false;
                sendError ??= ex;
            }
        }

        // Старый контракт gRPC возвращал только число получателей. Без
        // идентификаторов нельзя доказать, что один админ получил все части,
        // поэтому при расхождении числа получателей считаем доставку неполной.
        if (allPartsHaveRecipientIds)
        {
            if (commonRecipients is null || commonRecipients.Count == 0)
            {
                allDelivered = false;
            }
        }
        else if (hadPartialRecipients)
        {
            allDelivered = false;
        }

        if (hadZeroRecipients)
        {
            logger.LogInformation(
                "Дайджест о перекодировании не доставлен: администраторов=0, событий={Pending}",
                pending.Count
            );
        }

        if (sendError is not null)
        {
            logger.LogWarning(
                sendError,
                "Не удалось отправить дайджест о перекодировании через MARS.Telegram"
            );
        }
        else if (!allDelivered && !hadZeroRecipients)
        {
            logger.LogWarning(
                "Дайджест о перекодировании не доставлен полностью: ни один администратор не получил все части, событий={Pending}",
                pending.Count
            );
        }

        if (!allDelivered)
        {
            return;
        }

        try
        {
            await digestRepository.MarkDeliveredAsync(
                pending.Select(conversion => conversion.Id).ToList(),
                now,
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось отметить дайджест доставленным");
        }
    }

    /// <summary>
    /// Состояние media-git для подвала дайджеста: замена оригиналов меняет
    /// tracked-файлы, и молчать о неудавшемся push нельзя.
    /// </summary>
    private async Task<string?> BuildGitNoteAsync(CancellationToken cancellationToken)
    {
        if (gitService is null)
        {
            return null;
        }

        try
        {
            var status = await gitService.GetStatusAsync(cancellationToken);

            if (!status.IsRepositoryReady)
            {
                return string.IsNullOrWhiteSpace(status.Error)
                    ? "Git: синхронизация выключена или ещё не готова"
                    : $"Git: {status.Error}";
            }

            if (gitService.HasPendingPush)
            {
                return "Git: изменения не отправлены — push в очереди";
            }

            if (status.PendingPaths.Count > 0)
            {
                return $"Git: изменения не отправлены — {status.PendingPaths.Count} файл(ов) ждут коммита";
            }

            return "Git: изменения закоммичены и отправлены";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Не удалось получить состояние git для дайджеста");

            return "Git: состояние недоступно";
        }
    }
}
