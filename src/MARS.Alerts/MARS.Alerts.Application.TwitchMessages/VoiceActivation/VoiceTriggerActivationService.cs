using System.Collections.Concurrent;
using MARS.Alerts.Application.TwitchMessages.TriggerWords;
using MARS.Alerts.Application.VoiceActivation;
using MARS.MediaStorage.Models;

namespace MARS.Alerts.Application.TwitchMessages.VoiceActivation;

/// <summary>
/// Скользящее окно распознанной речи, защита от повторов и кулдауны показа.
/// </summary>
/// <remarks>
/// Состояние живёт в памяти процесса: окно последних слов, совпавшие на
/// предыдущем коммите алерты, время последнего показа каждого алерта и общий
/// кулдаун. Подавленные совпадения не ставятся в очередь — они просто теряются.
/// </remarks>
public sealed class VoiceTriggerActivationService(TimeProvider timeProvider)
{
    private static readonly TimeSpan StaleSessionTimeout = TimeSpan.FromMinutes(30);

    private readonly ConcurrentDictionary<string, SessionState> _sessions = new(
        StringComparer.Ordinal
    );
    private readonly Lock _cooldownGate = new();
    private readonly Dictionary<Guid, DateTimeOffset> _lastShown = [];
    private DateTimeOffset? _lastGlobalShown;

    /// <summary>
    /// Возвращает алерт, который нужно показать на этом коммите, либо null.
    /// </summary>
    public MediaInfo? SelectAlert(
        string sessionId,
        string text,
        IReadOnlyList<MediaInfo> alerts,
        VoiceActivationSettingsDto settings
    )
    {
        MediaInfo? result = null;

        if (
            string.IsNullOrWhiteSpace(sessionId)
            || string.IsNullOrWhiteSpace(text)
            || alerts is null
            || alerts.Count == 0
        )
        {
            return result;
        }

        var now = timeProvider.GetUtcNow();
        PurgeStaleSessions(now);

        var session = _sessions.GetOrAdd(sessionId, _ => new SessionState(now.UtcDateTime.Ticks));

        lock (session.Gate)
        {
            Volatile.Write(ref session.LastActivityUtcTicks, now.UtcDateTime.Ticks);

            AppendWords(session, text, settings.TranscriptWindowWords);

            var windowText = string.Join(' ', session.Words);

            var voiceAlerts = alerts
                .Where(alert =>
                    alert.MetaInfo.IsEnabled
                    && alert.MetaInfo.IsVoiceActivationEnabled
                    && !string.IsNullOrWhiteSpace(alert.TextInfo.TriggerWord)
                )
                .ToArray();

            var matched = TriggerWordMatcher.Match(voiceAlerts, windowText);
            var matchedIds = matched.Select(alert => alert.Id).ToHashSet();
            var eligible = matched
                .Where(alert => !session.PreviousMatched.Contains(alert.Id))
                .ToArray();

            session.PreviousMatched = matchedIds;

            lock (_cooldownGate)
            {
                if (!IsGlobalCooldownActive(settings, now))
                {
                    eligible = eligible
                        .Where(alert => !IsPerAlertCooldownActive(alert.Id, settings, now))
                        .ToArray();

                    if (eligible.Length > 0)
                    {
                        Random.Shared.Shuffle(eligible);
                        result = eligible[0];
                        _lastShown[result.Id] = now;
                        _lastGlobalShown = now;
                    }
                }
            }
        }

        return result;
    }

    private static void AppendWords(SessionState session, string text, int transcriptWindowWords)
    {
        foreach (var word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            session.Words.AddLast(word);
        }

        while (session.Words.Count > transcriptWindowWords)
        {
            session.Words.RemoveFirst();
        }
    }

    private bool IsGlobalCooldownActive(VoiceActivationSettingsDto settings, DateTimeOffset now) =>
        settings.GlobalCooldownSeconds > 0
        && _lastGlobalShown is { } last
        && now - last < TimeSpan.FromSeconds(settings.GlobalCooldownSeconds);

    private bool IsPerAlertCooldownActive(
        Guid alertId,
        VoiceActivationSettingsDto settings,
        DateTimeOffset now
    ) =>
        settings.PerAlertCooldownSeconds > 0
        && _lastShown.TryGetValue(alertId, out var last)
        && now - last < TimeSpan.FromSeconds(settings.PerAlertCooldownSeconds);

    private void PurgeStaleSessions(DateTimeOffset now)
    {
        var threshold = now.UtcDateTime.Ticks - StaleSessionTimeout.Ticks;

        foreach (var pair in _sessions)
        {
            lock (pair.Value.Gate)
            {
                if (Volatile.Read(ref pair.Value.LastActivityUtcTicks) < threshold)
                {
                    _sessions.TryRemove(pair.Key, out _);
                }
            }
        }
    }

    private sealed class SessionState(long lastActivityUtcTicks)
    {
        public Lock Gate { get; } = new();
        public LinkedList<string> Words { get; } = new();
        public HashSet<Guid> PreviousMatched { get; set; } = [];
        public long LastActivityUtcTicks = lastActivityUtcTicks;
    }
}
