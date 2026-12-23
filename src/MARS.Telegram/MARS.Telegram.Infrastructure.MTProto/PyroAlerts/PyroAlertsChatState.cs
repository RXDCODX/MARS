using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Constants.Telegram;
using MARS.Shared.Kernel.Observability;

namespace MARS.Telegram.Infrastructure.MTProto.PyroAlerts;

/// <summary>
/// Пауза ленты PyroAlerts. Действующее значение читается из общих констант;
/// ручное переключение живёт до перезапуска, а постоянное задаётся
/// переопределением в Admin.
/// </summary>
public sealed class PyroAlertsChatState(
    IConstantsProvider constants,
    IBusinessActivityLogger businessActivity
)
{
    // shortcut: переключение живёт до перезапуска, потому что gRPC Admin только
    // читает переопределения; когда появится запись ConstantOverride из сервиса,
    // сохранять значение там.
    private bool? _sessionStopped;

    public Task<bool> IsStoppedAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(_sessionStopped ?? ReadStoppedFromConstants());

    public Task<bool> SetStoppedAsync(bool stopped, CancellationToken cancellationToken = default)
    {
        _sessionStopped = stopped;

        businessActivity.Log(
            new BusinessActivity
            {
                Category = "pyro-alerts",
                Action = stopped ? "feed-paused" : "feed-resumed",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                ActorDisplayName = "MARS.Telegram",
                Platform = "telegram",
                SubjectType = "pyro-alerts-chat",
                Summary = stopped
                    ? "приём медиа из донатного чата остановлен"
                    : "приём медиа из донатного чата возобновлён",
            }
        );

        return Task.FromResult(stopped);
    }

    private bool ReadStoppedFromConstants() =>
        bool.TryParse(constants.Get(TelegramSettingsKeys.PyroAlertsChatIsStopped), out var stopped)
        && stopped;
}
