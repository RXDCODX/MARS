using System.Collections.Concurrent;
using MARS.Discord.Application.Ports;
using static MARS.Shared.Constants.Discord.DiscordInteractionConstants;

namespace MARS.Discord.Infrastructure.Services.Interaction;

/// <summary>
/// Хранит отложенные interaction Discord в памяти процесса по случайному
/// correlation id. Записи старше времени жизни interaction удаляются при
/// обращении, чтобы токены не жили дольше, чем их принимает Discord.
/// </summary>
public sealed class DiscordInteractionRegistry(TimeProvider timeProvider)
    : IDiscordInteractionRegistry
{
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    public string Register(IDiscordInteractionSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        CleanupExpired();

        var correlationId = Guid.NewGuid().ToString("N");
        _entries[correlationId] = new Entry(session, timeProvider.GetUtcNow());

        return correlationId;
    }

    public bool TryGet(string correlationId, out IDiscordInteractionSession? session)
    {
        session = null;

        if (string.IsNullOrWhiteSpace(correlationId))
        {
            return false;
        }

        if (_entries.TryGetValue(correlationId, out var entry))
        {
            if (timeProvider.GetUtcNow() - entry.CreatedAtUtc >= CorrelationLifetime)
            {
                _entries.TryRemove(correlationId, out _);

                return false;
            }

            session = entry.Session;

            return true;
        }

        return false;
    }

    public bool Remove(string correlationId) =>
        !string.IsNullOrWhiteSpace(correlationId) && _entries.TryRemove(correlationId, out _);

    private void CleanupExpired()
    {
        var now = timeProvider.GetUtcNow();

        foreach (var pair in _entries)
        {
            if (now - pair.Value.CreatedAtUtc >= CorrelationLifetime)
            {
                _entries.TryRemove(pair.Key, out _);
            }
        }
    }

    private sealed record Entry(IDiscordInteractionSession Session, DateTimeOffset CreatedAtUtc);
}
