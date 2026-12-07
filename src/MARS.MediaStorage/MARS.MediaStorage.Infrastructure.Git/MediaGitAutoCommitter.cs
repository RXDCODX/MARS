using MARS.MediaStorage.Application.Git;
using MARS.MediaStorage.Application.Media;
using Microsoft.Extensions.Logging;

namespace MARS.MediaStorage.Infrastructure.Git;

/// <summary>
/// Фиксирует в git изменения рабочей копии, появившиеся в обход API хранилища.
/// </summary>
/// <remarks>
/// Watchdog хранилища видит файлы, созданные фоном (кэш перекодирования
/// <c>_converted</c>) или скопированные в каталог вручную, но сам коммитить не
/// умеет. Обратный сценарий не менее важен: если коммит операции хранилища не
/// удался (сеть, недоступный remote), изменение остаётся в рабочей копии, и
/// следующий проход повторяет публикацию — без ручной синхронизации.
/// <para>
/// Служебные пути (<c>_trash</c>, dot-сегменты) не публикуются: корзина и
/// внутренние каталоги не должны попадать во внешний репозиторий.
/// </para>
/// </remarks>
public sealed class MediaGitAutoCommitter(
    IMediaGitService gitService,
    IMediaGitStatusCache statusCache,
    ILogger<MediaGitAutoCommitter> logger
)
{
    private string? _lastLoggedError;

    /// <summary>
    /// Коммитит и отправляет все видимые изменения рабочей копии.
    /// Возвращает <c>true</c>, если был создан коммит.
    /// </summary>
    public async Task<bool> CommitPendingChangesAsync(CancellationToken cancellationToken = default)
    {
        GitStatusResult status;

        try
        {
            status = await gitService.GetStatusAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogFailure(ex.Message);
            return false;
        }

        if (!status.IsRepositoryReady)
        {
            // Первая сверка после старта попадает в ещё не прогретый кэш:
            // GetStatus отдаёт заглушку «Состояние Git обновляется…», пока
            // фоновый обход не опубликовал снимок. Это не ошибка и не повод
            // писать ERROR в Telegram — дождёмся следующего тика.
            if (statusCache.IsRefreshing)
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(status.Error))
            {
                LogFailure(status.Error);
            }

            return false;
        }

        var paths = status
            .PendingPaths.Where(MediaPath.IsVisibleRelativePath)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (paths.Length == 0)
        {
            return await RetryPendingPushAsync(cancellationToken);
        }

        try
        {
            var result = await gitService.SyncAsync(
                $"Автоматическая синхронизация хранилища: {paths.Length} файл(ов)",
                cancellationToken: cancellationToken,
                paths: paths
            );

            if (!result.Attempted)
            {
                // Синхронизация выключена настройкой MediaGit:Enabled.
                return false;
            }

            if (!result.Success)
            {
                LogFailure(result.Error ?? "неизвестная ошибка git");
                return false;
            }

            _lastLoggedError = null;

            if (result.Committed)
            {
                logger.LogInformation(
                    "Изменения хранилища зафиксированы в git: {Count} файл(ов)",
                    paths.Length
                );
            }

            return result.Committed;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogFailure(ex.Message);
            return false;
        }
    }

    /// <summary>
    /// Предыдущий push мог не доехать: коммит уже в локальном HEAD, поэтому
    /// git status пуст. Повторяем отправку HEAD, иначе изменение останется
    /// только на этом хосте.
    /// </summary>
    private async Task<bool> RetryPendingPushAsync(CancellationToken cancellationToken)
    {
        if (!gitService.HasPendingPush)
        {
            _lastLoggedError = null;
            return false;
        }

        try
        {
            var result = await gitService.PushAsync(cancellationToken);

            if (!result.Attempted)
            {
                return false;
            }

            if (!result.Success)
            {
                LogFailure(result.Error ?? "неизвестная ошибка git");
                return false;
            }

            _lastLoggedError = null;
            logger.LogInformation("Отложенный push изменений хранилища выполнен");

            // Нового коммита при повторной отправке нет.
            return false;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogFailure(ex.Message);
            return false;
        }
    }

    /// <summary>
    /// Повторяющиеся ошибки (например, недоступный remote) пишутся в лог один
    /// раз за серию, иначе проход раз в минуту забивает журнал.
    /// </summary>
    private void LogFailure(string error)
    {
        if (string.Equals(_lastLoggedError, error, StringComparison.Ordinal))
        {
            return;
        }

        _lastLoggedError = error;
        logger.LogError("Не удалось зафиксировать изменения хранилища в git: {Error}", error);
    }
}
