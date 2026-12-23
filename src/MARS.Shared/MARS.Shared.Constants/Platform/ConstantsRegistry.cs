namespace MARS.Shared.Constants.Platform;

/// <summary>
/// Связь ключа <c>.constants</c> с путём конфигурации C#.
/// </summary>
public sealed record ConstantDescriptor(string Key, string ConfigurationPath);

/// <summary>
/// Реестр констант, у которых есть явный путь конфигурации.
/// Ключи без пути (например POSTGRES_USER) остаются только в <c>.constants</c>
/// и в реестр не попадают.
/// </summary>
public static class ConstantsRegistry
{
    public static readonly IReadOnlyList<ConstantDescriptor> All =
    [
        new("SHIKIMORI_SITE", "Shikimori:ShikimoriSite"),
        new("AUDIO_CONTROLLER_URL", "AudioController:BaseUrl"),
        new("CONFIG365_TELEGRAM_CHANNEL_ID", "Config365:TelegramChannelId"),
        new("SOUND_REQUEST_TRACK_CACHE_DB_SIZE_MB", "YouTubeCache:DbSizeMb"),
        new("SOUND_REQUEST_TRACK_CACHE_RAM_SIZE_MB", "YouTubeCache:RamSizeMb"),
        new("DISCORD_TTS_RELAY_TARGET_USER_ID", "DiscordConfig:TtsRelayTargetUserId"),
        new(
            "DISCORD_TTS_RELAY_TARGET_VOICE_CHANNEL_ID",
            "DiscordConfig:TtsRelayTargetVoiceChannelId"
        ),
        new("RABBITMQ_USER", "RabbitMq:UserName"),
        new("TWITCH_AUTH_REQUEST_INTERVAL", "Twitch:AuthRequestInterval"),
        // Тему пульта и оверлея читает MARS.ClientUi; путь заведён под будущие
        // типизированные SoundRequestOptions.
        new("SOUND_REQUEST_LAYOUT", "SoundRequest:Layout"),
        new("SOUND_REQUEST_OVERLAY_VARIANT", "SoundRequest:OverlayVariant"),
        // Читатели PuntoSwitcher и TekkenStreams живут в MARS.Twitch; путь
        // заведён под будущие типизированные TwitchOptions.
        new("PUNTO_SWITCHER_FILTER_ENABLED", "Twitch:PuntoSwitcherFilterEnabled"),
        // Читатель кулдаунов живёт в MARS.WaifuGacha; путь заведён под будущие
        // типизированные WaifuGachaOptions.
        new("WAIFU_ROLL_COOLDOWN_MINUTES", "WaifuGacha:RollCooldownMinutes"),
        new("FUMO_ROLL_COOLDOWN_MINUTES", "WaifuGacha:FumoRollCooldownMinutes"),
        new("MIKU_ROLL_COOLDOWN_MINUTES", "WaifuGacha:MikuRollCooldownMinutes"),
        new("FROG_ROLL_COOLDOWN_MINUTES", "WaifuGacha:FrogRollCooldownMinutes"),
        new("TEKKEN_STREAMS_DISCORD_CHANNEL_ID", "Twitch:TekkenStreamsDiscordChannelId"),
        new("MEDIA_GIT_ENABLED", "MediaGit:Enabled"),
        new("MEDIA_GIT_REPOSITORY_URL", "MediaGit:RepositoryUrl"),
        new("MEDIA_STORAGE__MAXUPLOAD_SIZEMB", "MediaStorage:MaxUploadSizeMb"),
        new("MEDIA_STORAGE__TRASHRETENTIONDAYS", "MediaStorage:TrashRetentionDays"),
        new("TELEGRAM_PROXY_SERVER", "Telegram:ProxyServer"),
        new("TELEGRAM_PROXY_PORT", "Telegram:ProxyPort"),
        new("TELEGRAM_PROXY_MODE", "Telegram:ProxyMode"),
        new("TELEGRAM_PYRO_ALERTS_PER_USER_PER_MINUTE", "Telegram:PyroAlertsPerUserPerMinute"),
        new("TELEGRAM_PYRO_ALERTS_GLOBAL_PER_MINUTE", "Telegram:PyroAlertsGlobalPerMinute"),
        new("TELEGRAM_PYRO_ALERTS_MAX_FILE_MB", "Telegram:PyroAlertsMaxFileMb"),
        new("RANDOM_MEME_ONLINE_IS_STOP", "Telegram:RandomMemOnlineIsStop"),
        new("PYRO_ALERTS_CHAT_IS_STOPPED", "Telegram:PyroAlertsChatIsStopped"),
    ];

    private static readonly Dictionary<string, ConstantDescriptor> ByKey = All.ToDictionary(
        descriptor => descriptor.Key,
        StringComparer.Ordinal
    );

    public static ConstantDescriptor? Find(string key) => ByKey.GetValueOrDefault(key);
}
