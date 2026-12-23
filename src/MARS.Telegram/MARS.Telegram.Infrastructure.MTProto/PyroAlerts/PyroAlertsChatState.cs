using MARS.Platform.Infrastructure.Grpc.Admin;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Constants.Telegram;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Logging;

namespace MARS.Telegram.Infrastructure.MTProto.PyroAlerts;

/// <summary>
/// Пауза ленты PyroAlerts. Действующее значение читается из общих констант;
/// ручное переключение пишется в переопределения Admin и применяется локально,
/// а поле сессии используется только если запись в Admin не удалась.
/// </summary>
public sealed class PyroAlertsChatState(
    IConstantsProvider constants,
    IBusinessActivityLogger businessActivity,
    IAdminConstantOverrideApi? adminOverrides = null,
    IConstantsOverrideApplier? overrideApplier = null,
    ILogger<PyroAlertsChatState>? logger = null
)
{
    private const string UpdatedChangeKind = "updated";

    private bool? _sessionStopped;

    public Task<bool> IsStoppedAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(_sessionStopped ?? ReadStoppedFromConstants());

    public async Task<bool> SetStoppedAsync(
        bool stopped,
        CancellationToken cancellationToken = default
    )
    {
        var stoppedValue = stopped ? "true" : "false";

        try
        {
            if (adminOverrides is null)
            {
                throw new InvalidOperationException(
                    "IAdminConstantOverrideApi не зарегистрирован."
                );
            }

            await adminOverrides.SetOverrideAsync(
                TelegramSettingsKeys.PyroAlertsChatIsStopped,
                stoppedValue,
                null,
                cancellationToken
            );
            overrideApplier?.Apply(
                TelegramSettingsKeys.PyroAlertsChatIsStopped,
                stoppedValue,
                UpdatedChangeKind
            );
            _sessionStopped = null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _sessionStopped = stopped;
            logger?.LogWarning(
                "Не удалось сохранить переопределение константы {Key} ({ExceptionType}); переключение действует до перезапуска.",
                TelegramSettingsKeys.PyroAlertsChatIsStopped,
                exception.GetType().Name
            );
        }

        var active = await IsStoppedAsync(cancellationToken);
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "pyro-alerts",
                Action = active ? "feed-paused" : "feed-resumed",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                ActorDisplayName = "MARS.Telegram",
                Platform = "telegram",
                SubjectType = "pyro-alerts-chat",
                Summary = active
                    ? "приём медиа из донатного чата остановлен"
                    : "приём медиа из донатного чата возобновлён",
            }
        );

        return active;
    }

    private bool ReadStoppedFromConstants() =>
        bool.TryParse(constants.Get(TelegramSettingsKeys.PyroAlertsChatIsStopped), out var stopped)
        && stopped;
}
