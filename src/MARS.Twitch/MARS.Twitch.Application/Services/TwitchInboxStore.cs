using MARS.Twitch.Application.Models;
using static MARS.Shared.Constants.Twitch.TwitchInboxStoreConstants;

namespace MARS.Twitch.Application.Services;

/// <summary>
/// Потокобезопасный кольцевой буфер недавно полученных чат-сообщений.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class TwitchInboxStore
{
    private readonly object _lock = new();
    private readonly LinkedList<TwitchInboxEntry> _entries = new();

    public void Add(TwitchInboxEntry entry)
    {
        lock (_lock)
        {
            _entries.AddFirst(entry);

            while (_entries.Count > Capacity)
            {
                _entries.RemoveLast();
            }
        }
    }

    public IReadOnlyList<TwitchInboxEntry> Snapshot(string? channel = null)
    {
        lock (_lock)
        {
            if (string.IsNullOrWhiteSpace(channel))
            {
                return _entries.ToArray();
            }

            var normalized = channel.Trim().TrimStart('@').ToLowerInvariant();

            return _entries
                .Where(entry =>
                    string.Equals(entry.Channel, normalized, StringComparison.OrdinalIgnoreCase)
                )
                .ToArray();
        }
    }
}
