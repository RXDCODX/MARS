using System.Globalization;
using MARS.Shared.Kernel.Observability;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Application.Services;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Infrastructure.Steam;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MARS.Steam.Infrastructure.Workers;

/// <summary>
/// Держит вход в Steam и прогоняет presence целей через обработчик.
/// </summary>
/// <remarks>
/// Цикл стойкий: сетевая ошибка или отказ Steam не роняют хост, а дают паузу и
/// новую попытку. Отозванный токен не повторяется до его смены — иначе сервис
/// крутил бы логин бесконечно и ловил ограничение Steam.
/// </remarks>
public sealed class SteamPresenceWorker(
    ISteamSession session,
    ISteamAccountRepository accounts,
    ISteamTargetRepository targets,
    ISteamPresenceProcessor processor,
    ISteamInviteProcessor invites,
    ISteamTargetStateFactory states,
    ISteamStateNotifier notifier,
    SteamConnectionState connectionState,
    TimeProvider timeProvider,
    IBusinessActivityLogger activity,
    ILogger<SteamPresenceWorker> logger
) : BackgroundService
{
    /// <summary>Как часто сервис перечитывает presence целей.</summary>
    public static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    /// <summary>Пауза перед повторной попыткой, чтобы не долбить Steam и базу.</summary>
    public static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Steam выбил сессию входом с того же аккаунта в другом месте. Повторять
    /// вход нельзя: два стенда будут выбивать друг друга по кругу.
    /// </summary>
    private const string SessionReplacedMessage =
        "Сессия Steam заменена входом с того же аккаунта в другом месте. Войдите заново или остановите второй стенд.";

    private readonly Dictionary<long, SteamTargetStateDto> _publishedTargetStates = [];
    private readonly ISteamInviteProcessor _invites = invites;

    private string? _rejectedToken;
    private string? _lastAttemptToken;
    private bool _missingAccountLogged;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await RunOnceAsync(stoppingToken))
                {
                    await Task.Delay(RetryDelay, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка фонового цикла MARS.Steam");
                connectionState.ReportFailure(ex.Message);
                await Task.Delay(RetryDelay, stoppingToken);
            }
        }

        await session.DisconnectAsync();
        connectionState.ReportDisconnected();
    }

    /// <summary>Один проход: вход и опрос до обрыва либо остановки сервиса.</summary>
    /// <returns><c>false</c>, если попытка входа не удалась и нужна пауза.</returns>
    internal async Task<bool> RunOnceAsync(CancellationToken stoppingToken)
    {
        var account = await accounts.GetAsync(stoppingToken);

        if (account is null || string.IsNullOrEmpty(account.RefreshToken))
        {
            connectionState.ReportFailure("Учётная запись Steam не подключена.");

            if (!_missingAccountLogged)
            {
                _missingAccountLogged = true;
                activity.Log(
                    new BusinessActivity
                    {
                        Category = "steam-account",
                        Action = "logon-failed",
                        Outcome = BusinessActivityOutcome.Failed,
                        ActorType = "system",
                        SubjectType = "steam-account",
                        SubjectId = account?.Id.ToString(CultureInfo.InvariantCulture),
                        Summary = "Вход в Steam не выполнен: учётная запись не подключена",
                        Level = BusinessActivityLevel.Error,
                    }
                );
            }

            return false;
        }

        _missingAccountLogged = false;

        if (string.Equals(_rejectedToken, account.RefreshToken, StringComparison.Ordinal))
        {
            // Steam уже отказал в этом токене: ждём, пока его заменят из UI.
            return false;
        }

        // Поздний LoggedOffCallback: обрыв уже случился, а воркер его ещё не видел.
        // Тот же токен не пробуем, иначе стенды выбивают друг друга по кругу.
        if (
            session.IsSessionReplaced
            && string.Equals(_lastAttemptToken, account.RefreshToken, StringComparison.Ordinal)
        )
        {
            _rejectedToken = account.RefreshToken;
            await ReportFailureAsync(account, SessionReplacedMessage, stoppingToken);

            return false;
        }

        _lastAttemptToken = account.RefreshToken;

        var logon = await session.LogOnAsync(
            account.AccountName,
            account.RefreshToken,
            stoppingToken
        );

        if (!logon.Success)
        {
            _rejectedToken = logon.RequiresReLogin ? account.RefreshToken : null;

            await ReportFailureAsync(
                account,
                logon.Error ?? "Не удалось войти в Steam.",
                stoppingToken
            );

            return false;
        }

        _rejectedToken = null;
        connectionState.ReportLoggedOn();
        await ReportLoggedOnAsync(account, stoppingToken);

        try
        {
            await PollAsync(stoppingToken);
        }
        catch (SessionReplacedException)
        {
            // Парковка: тот же токен больше не пробуем. Смена токена из UI
            // (новый QR-вход) или рестарт контейнера снимут парковку.
            _rejectedToken = account.RefreshToken;
            await ReportFailureAsync(account, SessionReplacedMessage, stoppingToken);

            return false;
        }
        finally
        {
            await session.DisconnectAsync();
            connectionState.ReportDisconnected();
        }

        return true;
    }

    private async Task PollAsync(CancellationToken stoppingToken)
    {
        // Новый цикл подключения: после реконнекта публикуем актуальные статусы заново.
        _publishedTargetStates.Clear();
        using var timer = new PeriodicTimer(PollInterval);

        do
        {
            await PollTickAsync(stoppingToken);
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task PollTickAsync(CancellationToken stoppingToken)
    {
        if (!session.IsConnected)
        {
            // Обрыв соединения не виден в presence: без этой проверки цикл
            // опрашивал бы кэш и молчал, пока сервис не остановят.
            if (session.IsSessionReplaced)
            {
                throw new SessionReplacedException();
            }

            throw new InvalidOperationException("Соединение со Steam потеряно.");
        }

        var enabled = await targets.ListEnabledAsync(stoppingToken);

        if (enabled.Count == 0)
        {
            _publishedTargetStates.Clear();
            await ProcessPendingInvitesAsync(stoppingToken);

            return;
        }

        var steamIds = enabled
            .Select(target => target.SteamId64)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var presences = await session.RequestPresenceAsync(steamIds, stoppingToken);

        await processor.ProcessAsync(enabled, presences, stoppingToken);
        await ProcessPendingInvitesAsync(stoppingToken);
        await PublishTargetStatesAsync(enabled, stoppingToken);
    }

    private async Task ProcessPendingInvitesAsync(CancellationToken stoppingToken)
    {
        try
        {
            await _invites.ProcessAsync(session.TakePendingInvites(), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Сбой пересылки приглашений не должен прерывать тик, мешать
            // публикации состояний и приводить к разрыву здоровой сессии Steam.
            logger.LogError(ex, "Ошибка обработки приглашений в лобби Steam");
        }
    }

    private async Task PublishTargetStatesAsync(
        IReadOnlyList<SteamTarget> targetsToPublish,
        CancellationToken cancellationToken
    )
    {
        var active = new HashSet<long>();

        foreach (var target in targetsToPublish)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var state = states.Create(target);
            active.Add(state.TargetId);

            if (
                _publishedTargetStates.TryGetValue(state.TargetId, out var previous)
                && previous == state
            )
            {
                continue;
            }

            await notifier.TargetStateChangedAsync(state, cancellationToken);
            _publishedTargetStates[state.TargetId] = state;
        }

        foreach (
            var targetId in _publishedTargetStates.Keys.Where(id => !active.Contains(id)).ToArray()
        )
        {
            _publishedTargetStates.Remove(targetId);
        }
    }

    private async Task ReportLoggedOnAsync(
        SteamAccount account,
        CancellationToken cancellationToken
    )
    {
        account.SteamId64 = session.SteamId64 ?? account.SteamId64;
        account.AccountName = session.AccountName ?? account.AccountName;
        account.LastLogonAtUtc = timeProvider.GetUtcNow().UtcDateTime;
        account.LastError = null;

        await accounts.SaveAsync(account, cancellationToken);
        await notifier.AccountStatusChangedAsync(SteamDtoMapper.ToDto(account), cancellationToken);

        activity.Log(
            new BusinessActivity
            {
                Category = "steam-account",
                Action = "logon",
                Summary = "Вход в Steam выполнен",
                Outcome = BusinessActivityOutcome.Succeeded,
                SubjectType = "steam-account",
                SubjectId = account.SteamId64,
            }
        );
    }

    private async Task ReportFailureAsync(
        SteamAccount account,
        string error,
        CancellationToken cancellationToken
    )
    {
        connectionState.ReportFailure(error);

        if (string.Equals(account.LastError, error, StringComparison.Ordinal))
        {
            return;
        }

        account.LastError = error;
        await accounts.SaveAsync(account, cancellationToken);
        await notifier.AccountStatusChangedAsync(SteamDtoMapper.ToDto(account), cancellationToken);

        activity.Log(
            new BusinessActivity
            {
                Category = "steam-account",
                Action = "logon-failed",
                Summary = $"Вход в Steam не выполнен: {error}",
                Outcome = BusinessActivityOutcome.Failed,
                Level = BusinessActivityLevel.Error,
                SubjectType = "steam-account",
                SubjectId = account.Id.ToString(CultureInfo.InvariantCulture),
            }
        );
    }

    private sealed class SessionReplacedException : Exception;
}
