namespace MARS.Telegram.Application.Services;

public interface ITelegramWhitelistService
{
    /// <summary>
    /// Пользователи с доступом к PyroAlerts: ручная выдача, текущее членство в
    /// донатном чате или оба источника.
    /// </summary>
    Task<IReadOnlyList<PyroAlertsWhitelistEntry>> GetPyroAlertsUsersAsync(
        CancellationToken cancellationToken = default
    );
}
