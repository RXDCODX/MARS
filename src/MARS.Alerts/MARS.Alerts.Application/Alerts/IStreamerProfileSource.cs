using System.Threading;
using System.Threading.Tasks;
using MARS.Twitch.Models;

namespace MARS.Alerts.Application.Alerts;

/// <summary>
/// Профиль стримера из БД MARS.Twitch для подстановок в шаблон алерта.
/// </summary>
public interface IStreamerProfileSource
{
    Task<TwitchUserDto?> GetStreamerAsync(CancellationToken cancellationToken = default);
}
