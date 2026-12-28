namespace MARS.Shared.Constants.Twitch;

public static class VoiceClipConstants
{
    public const string HttpClientName = "twitch-clips";
    public const int SettingsId = 1;
    public const int DefaultCooldownSeconds = 60;
    public const int DefaultSensitivity = 50;
    public const int MinCooldownSeconds = 0;
    public const int MaxCooldownSeconds = 3600;
    public const int MinSensitivity = 0;
    public const int MaxSensitivity = 100;
    public const int MaxPhrases = 50;
    public const int MaxPhraseLength = 200;
    public const int MaxClipTitleLength = 140;
    public const int MaxStoredHistoryEntries = 100;
    public const int DefaultHistoryLimit = 50;
    public const int MaxHistoryLimit = 50;
    public const int ClipCreationTimeoutSeconds = 120;
    public const string DefaultLanguage = "ru";
    public const string LanguageRu = "ru";
    public const string LanguageEn = "en";
    public const string SourceAuto = "auto";
    public const string SourceManual = "manual";
    public const string StatusCreating = "creating";
    public const string StatusReady = "ready";
    public const string StatusFailed = "failed";
}
