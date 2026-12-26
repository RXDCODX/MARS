using MARS.Shared.Constants.Twitch;

namespace MARS.Twitch.Infrastructure.Services.Connection;

/// <summary>
/// Нормализация имён каналов Twitch и выбор канала активной проверки.
/// Используется и менеджером подключения при входе в каналы, и монитором.
/// </summary>
internal static class TwitchChatChannels
{
    public static string ResolveProbeChannel(string? configured) =>
        Normalize(configured) ?? TwitchConstants.BotName;

    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim().TrimStart('#').Trim().ToLowerInvariant();
        return normalized.Length == 0 ? null : normalized;
    }
}
