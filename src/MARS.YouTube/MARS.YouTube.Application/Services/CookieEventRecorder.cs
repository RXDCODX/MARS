using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using Microsoft.Extensions.Logging;

namespace MARS.YouTube.Application.Services;

/// <summary>
/// Best-effort запись событий cookies: отказ журнала не ломает основную операцию.
/// </summary>
public sealed class CookieEventRecorder(
    ICookieEventStore store,
    ILogger<CookieEventRecorder> logger
) : ICookieEventRecorder
{
    public async Task RecordAsync(CookieEventEntry entry, CancellationToken cancellationToken)
    {
        try
        {
            await store.AddAsync(entry, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Не удалось записать событие cookies {Source}/{Action}.",
                entry.Source,
                entry.Action
            );
        }
    }
}
