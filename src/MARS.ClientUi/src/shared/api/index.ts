// Автоматически сгенерированный индексный файл
// Импорты утилит конфигурации
export * from "./api-config";

// Импорты типов (все типы из одного источника)
export * from "./types/data-contracts";

// Типы, которых нет в OpenAPI: нагрузки хаба, приезжающие полями bytes,
// описываются вручную — генератор видит их как number[].
export * from "./manual";

// Ручные типы перекрывают одноимённые сгенерированные.
export type { DiscordHealthCheckChannelRequest } from "./manual";
export type { DiscordHealthCheckRunResponse } from "./manual";
export type { DiscordHealthCheckStatusDto } from "./manual";
export type { DiscordStatusResponse } from "./manual";
export type { LinkRuleChatRefDto } from "./manual";
export type { LinkRuleDto } from "./manual";
export type { LinkRuleSaveRequest } from "./manual";
export type { MediaDto } from "./manual";
export type { MediaInfo } from "./manual";
export type { MikuTrackDto } from "./manual";
export type { VoiceActivationSettingsDto } from "./manual";

// Импорты HTTP клиентов
export { AutoMessages } from "./http-clients/AutoMessages";
export { ChannelRewardsManager } from "./http-clients/ChannelRewardsManager";
export { Commands } from "./http-clients/Commands";
export { Dashboard } from "./http-clients/Dashboard";
export { Discord } from "./http-clients/Discord";
export { DiscordLinkRules } from "./http-clients/DiscordLinkRules";
export { DownloadJobs } from "./http-clients/DownloadJobs";
export { Emotes } from "./http-clients/Emotes";
export { EnvironmentVariable } from "./http-clients/EnvironmentVariable";
export { Framedata } from "./http-clients/Framedata";
export { GooglePhotos } from "./http-clients/GooglePhotos";
export { HelloVideos } from "./http-clients/HelloVideos";
export { Leaderboard } from "./http-clients/Leaderboard";
export { LinkRules } from "./http-clients/LinkRules";
export { LoggerTest } from "./http-clients/LoggerTest";
export { MediaAlerts } from "./http-clients/MediaAlerts";
export { MediaDownloadArtifacts } from "./http-clients/MediaDownloadArtifacts";
export { MediaInfoApi } from "./http-clients/MediaInfoApi";
export { MediaStorage } from "./http-clients/MediaStorage";
export { Memory } from "./http-clients/Memory";
export { Obs } from "./http-clients/Obs";
export { OverlayTestEvent } from "./http-clients/OverlayTestEvent";
export { RandomMeme } from "./http-clients/RandomMeme";
export { RootState } from "./http-clients/RootState";
export { RxdcodxViewers } from "./http-clients/RxdcodxViewers";
export { Scoreboard } from "./http-clients/Scoreboard";
export { ServerStats } from "./http-clients/ServerStats";
export { Shikimori } from "./http-clients/Shikimori";
export { ShikimoriRateLimiter } from "./http-clients/ShikimoriRateLimiter";
export { SoundRequest } from "./http-clients/SoundRequest";
export { SpeechCommits } from "./http-clients/SpeechCommits";
export { StreamArchive } from "./http-clients/StreamArchive";
export { Telegram } from "./http-clients/Telegram";
export { TelegramAlert } from "./http-clients/TelegramAlert";
export { TelegramClipboardCopy } from "./http-clients/TelegramClipboardCopy";
export { TelegramLinkRules } from "./http-clients/TelegramLinkRules";
export { TestLogger } from "./http-clients/TestLogger";
export { TtsAudio } from "./http-clients/TtsAudio";
export { TwitchAuth } from "./http-clients/TwitchAuth";
export { TwitchConsole } from "./http-clients/TwitchConsole";
export { TwitchPredictions } from "./http-clients/TwitchPredictions";
export { TwitchRewards } from "./http-clients/TwitchRewards";
export { TwitchUsers } from "./http-clients/TwitchUsers";
export { VoiceActivation } from "./http-clients/VoiceActivation";
export { VoiceClips } from "./http-clients/VoiceClips";
export { WTelegram } from "./http-clients/WTelegram";
export { WaifuRoll } from "./http-clients/WaifuRoll";
export { WaifuRollCatalog } from "./http-clients/WaifuRollCatalog";
export { WaifuRollImage } from "./http-clients/WaifuRollImage";
export { YouTubeCache } from "./http-clients/YouTubeCache";

// Импорты SignalR клиентов
export { SoundRequestHubSignalRConnectionBuilder } from "./signalr-clients/SoundRequestHub/SignalRContext";
export { OverlayHubSignalRConnectionBuilder } from "./signalr-clients/OverlayHub/SignalRContext";
export { ScoreboardHubSignalRConnectionBuilder } from "./signalr-clients/ScoreboardHub/SignalRContext";
export { SoundRequestHubSignalRContext } from "./signalr-clients/SoundRequestHub/SignalRHubWrapper";
export { OverlayHubSignalRContext } from "./signalr-clients/OverlayHub/SignalRHubWrapper";
export { ScoreboardHubSignalRContext } from "./signalr-clients/ScoreboardHub/SignalRHubWrapper";
export { SoundRequestHubSignalRHubWrapper } from "./signalr-clients/SoundRequestHub/SignalRHubWrapper";
export { OverlayHubSignalRHubWrapper } from "./signalr-clients/OverlayHub/SignalRHubWrapper";
export { ScoreboardHubSignalRHubWrapper } from "./signalr-clients/ScoreboardHub/SignalRHubWrapper";
