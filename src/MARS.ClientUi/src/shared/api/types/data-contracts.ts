/* eslint-disable */
/* tslint:disable */
// @ts-nocheck
/*
 * ---------------------------------------------------------------
 * ## THIS FILE WAS GENERATED VIA SWAGGER-TYPESCRIPT-API        ##
 * ##                                                           ##
 * ## AUTHOR: acacode                                           ##
 * ## SOURCE: https://github.com/acacode/swagger-typescript-api ##
 * ---------------------------------------------------------------
 */

/**
 * Обобщённый результат операции.
 *
 * Поля data и result повторяют друг друга: транспорт кладёт полезную нагрузку
 * в оба поля, потому что вызовы на проекте читают response.data.data, а
 * сервис отвечает result.
 * @template TData - Тип данных, возвращаемых в поле data
 */
export interface OperationResult<TData = any> {
  /** Флаг успешности операции */
  success: boolean;
  /** Сообщение о результате операции */
  message?: string;
  /** Сообщение об ошибке */
  errorMessage?: string;
  /** Данные результата операции */
  data?: TData;
  /** Данные результата операции в форме сервиса */
  result?: TData;
}

export enum StreamArchiveVideoFormats {
  None = "None",
  Mp4 = "Mp4",
  Webm = "Webm",
  Mkv = "Mkv",
  Avi = "Avi",
  Mov = "Mov",
}

export enum MediaType {
  None = "None",
  Image = "Image",
  Audio = "Audio",
  Video = "Video",
  TelegramSticker = "TelegramSticker",
  Voice = "Voice",
  Gif = "Gif",
}

export enum MediaAlertPriority {
  Low = "Low",
  Normal = "Normal",
  High = "High",
}

export enum ObsPauseMode {
  FreezeFrame = "FreezeFrame",
  PauseScene = "PauseScene",
}

export enum Platform {
  None = "None",
  Api = "Api",
  Telegram = "Telegram",
  Twitch = "Twitch",
  Discord = "Discord",
  Vk = "Vk",
  All = "All",
}

export enum CommandVisibility {
  None = "None",
  FullList = "FullList",
  ShortList = "ShortList",
  Inline = "Inline",
  All = "All",
}

export enum CommandParameterType {
  String = "String",
  Int = "Int",
  Long = "Long",
  Double = "Double",
  Bool = "Bool",
}

export enum CommandErrorCode {
  None = "None",
  UnknownCommand = "UnknownCommand",
  NotAvailableOnPlatform = "NotAvailableOnPlatform",
  BadArguments = "BadArguments",
  NotAllowed = "NotAllowed",
  NotImplemented = "NotImplemented",
  TargetUnreachable = "TargetUnreachable",
  Failed = "Failed",
  Accepted = "Accepted",
}

export enum CommandAttachmentKind {
  Image = "Image",
  Video = "Video",
  Audio = "Audio",
  File = "File",
}

export enum DiscordHealthProbeState {
  Disabled = "Disabled",
  ConfigError = "ConfigError",
  Idle = "Idle",
  Checking = "Checking",
  Succeeded = "Succeeded",
  Failed = "Failed",
}

export enum DiscordGatewayConnectionState {
  Disconnected = "Disconnected",
  Connecting = "Connecting",
  Connected = "Connected",
  Reconnecting = "Reconnecting",
  Faulted = "Faulted",
}

export enum TwitchAccountKind {
  Owner = "Owner",
  Bot = "Bot",
}

export enum HttpStatusCode {
  Continue = "Continue",
  SwitchingProtocols = "SwitchingProtocols",
  Processing = "Processing",
  EarlyHints = "EarlyHints",
  OK = "OK",
  Created = "Created",
  Accepted = "Accepted",
  NonAuthoritativeInformation = "NonAuthoritativeInformation",
  NoContent = "NoContent",
  ResetContent = "ResetContent",
  PartialContent = "PartialContent",
  MultiStatus = "MultiStatus",
  AlreadyReported = "AlreadyReported",
  IMUsed = "IMUsed",
  MultipleChoices = "MultipleChoices",
  MovedPermanently = "MovedPermanently",
  Found = "Found",
  SeeOther = "SeeOther",
  NotModified = "NotModified",
  UseProxy = "UseProxy",
  Unused = "Unused",
  TemporaryRedirect = "TemporaryRedirect",
  PermanentRedirect = "PermanentRedirect",
  BadRequest = "BadRequest",
  Unauthorized = "Unauthorized",
  PaymentRequired = "PaymentRequired",
  Forbidden = "Forbidden",
  NotFound = "NotFound",
  MethodNotAllowed = "MethodNotAllowed",
  NotAcceptable = "NotAcceptable",
  ProxyAuthenticationRequired = "ProxyAuthenticationRequired",
  RequestTimeout = "RequestTimeout",
  Conflict = "Conflict",
  Gone = "Gone",
  LengthRequired = "LengthRequired",
  PreconditionFailed = "PreconditionFailed",
  RequestEntityTooLarge = "RequestEntityTooLarge",
  RequestUriTooLong = "RequestUriTooLong",
  UnsupportedMediaType = "UnsupportedMediaType",
  RequestedRangeNotSatisfiable = "RequestedRangeNotSatisfiable",
  ExpectationFailed = "ExpectationFailed",
  MisdirectedRequest = "MisdirectedRequest",
  UnprocessableEntity = "UnprocessableEntity",
  Locked = "Locked",
  FailedDependency = "FailedDependency",
  UpgradeRequired = "UpgradeRequired",
  PreconditionRequired = "PreconditionRequired",
  TooManyRequests = "TooManyRequests",
  RequestHeaderFieldsTooLarge = "RequestHeaderFieldsTooLarge",
  UnavailableForLegalReasons = "UnavailableForLegalReasons",
  InternalServerError = "InternalServerError",
  NotImplemented = "NotImplemented",
  BadGateway = "BadGateway",
  ServiceUnavailable = "ServiceUnavailable",
  GatewayTimeout = "GatewayTimeout",
  HttpVersionNotSupported = "HttpVersionNotSupported",
  VariantAlsoNegotiates = "VariantAlsoNegotiates",
  InsufficientStorage = "InsufficientStorage",
  LoopDetected = "LoopDetected",
  NotExtended = "NotExtended",
  NetworkAuthenticationRequired = "NetworkAuthenticationRequired",
}

export enum CustomRewardRedemptionStatus {
  UNFULFILLED = "UNFULFILLED",
  FULFILLED = "FULFILLED",
  CANCELED = "CANCELED",
}

export interface AutoMessageDto {
  /** @format uuid */
  id: string;
  message: string;
}

export interface ChannelRewardDefinition {
  title: string;
  /** @format int32 */
  cost: number;
  isEnabled: boolean;
  prompt?: string;
  backgroundColor?: string;
  isUserInputRequired: boolean;
  rewardCode?: string;
  isMaxPerStreamEnabled?: boolean;
  /** @format int32 */
  maxPerStream?: number;
  isMaxPerUserPerStreamEnabled?: boolean;
  /** @format int32 */
  maxPerUserPerStream?: number;
  isGlobalCooldownEnabled?: boolean;
  /** @format int32 */
  globalCooldownSeconds?: number;
  shouldRedemptionsSkipRequestQueue?: boolean;
}

export interface ChannelRewardRecord {
  /** @format uuid */
  id: string;
  /** @minLength 1 */
  title: string;
  /** @format int32 */
  cost: number;
  isEnabled: boolean;
  prompt?: string;
  backgroundColor?: string;
  isUserInputRequired: boolean;
  isMaxPerStreamEnabled: boolean;
  /** @format int32 */
  maxPerStream?: number;
  isMaxPerUserPerStreamEnabled: boolean;
  /** @format int32 */
  maxPerUserPerStream?: number;
  isGlobalCooldownEnabled: boolean;
  /** @format int32 */
  globalCooldownSeconds?: number;
  shouldRedemptionsSkipRequestQueue: boolean;
  isDeleted: boolean;
  twitchRewardId?: string;
  rewardCode?: string;
  normalizedEmoji?: string;
  bindingStatus: string;
  /** @format uuid */
  mediaInfoId?: string;
}

export interface CreateAutoMessageRequest {
  message: string;
}

export interface CreateCustomRewardsRequest {
  title?: string;
  /** @format int32 */
  cost: number;
  prompt?: string;
  isEnabled: boolean;
  backgroundColor?: string;
  isUserInputRequired: boolean;
  isMaxPerStreamEnabled: boolean;
  /** @format int32 */
  maxPerStream?: number;
  isMaxPerUserPerStreamEnabled: boolean;
  /** @format int32 */
  maxPerUserPerStream?: number;
  isGlobalCooldownEnabled: boolean;
  /** @format int32 */
  globalCooldownSeconds?: number;
  shouldRedemptionsSkipRequestQueue: boolean;
}

export interface CreateTwitchUserRequest {
  twitchId: string;
  userLogin: string;
  displayName: string;
  profileImageUrl?: string;
  chatColor?: string;
  isModerator: boolean;
  isVip: boolean;
  isInBlockList: boolean;
  aliasNickname?: string;
}

export interface CustomReward {
  broadcasterId?: string;
  broadcasterLogin?: string;
  broadcasterName?: string;
  id?: string;
  title?: string;
  prompt?: string;
  /** @format int32 */
  cost: number;
  image: Image;
  defaultImage: DefaultImage;
  backgroundColor?: string;
  isEnabled: boolean;
  isUserInputRequired: boolean;
  maxPerStreamSetting: MaxPerStreamSetting;
  maxPerUserPerStreamSetting: MaxPerUserPerStreamSetting;
  globalCooldownSetting: GlobalCooldownSetting;
  isPaused: boolean;
  isInStock: boolean;
  shouldRedemptionsSkipQueue: boolean;
  /** @format int32 */
  redemptionsRedeemedCurrentStream?: number;
  cooldownExpiresAt?: string;
}

export interface DefaultImage {
  url1x?: string;
  url2x?: string;
  url4x?: string;
}

export interface EmoteDto {
  provider: string;
  scope: string;
  emoteId: string;
  name: string;
  /** @format int32 */
  flags: number;
  animated: boolean;
  zeroWidth: boolean;
  /** @format int32 */
  width?: number;
  /** @format int32 */
  height?: number;
  imageUrl: string;
}

export interface FollowerInfo {
  /** @minLength 1 */
  userId: string;
  twitchUser: TwitchUserEntity;
}

export interface GetCustomRewardRedemptionResponse {
  data?: RewardRedemption[];
  pagination: Pagination;
}

export interface GetCustomRewardsResponse {
  data?: CustomReward[];
}

export interface GlobalCooldownSetting {
  isEnabled: boolean;
  /** @format int32 */
  globalCooldownSeconds: number;
}

export interface HelloVideoCreateRequest {
  twitchId: string;
  /** @format uuid */
  mediaInfoId: string;
  isEnabled: boolean;
}

export interface HelloVideoTestResult {
  /** @format uuid */
  attemptId: string;
}

export interface HelloVideoUpdateRequest {
  /** @format uuid */
  mediaInfoId: string;
  isEnabled: boolean;
}

export interface HelloVideoUserDto {
  /** @format uuid */
  id: string;
  twitchId: string;
  userLogin?: string;
  displayName?: string;
  profileImageUrl?: string;
  chatColor?: string;
  /** @format uuid */
  mediaInfoId: string;
  isEnabled: boolean;
  /** @format date-time */
  lastTimeNotif: string;
  /** @format date-time */
  lastAttemptAt?: string;
  lastAttemptStatus?: string;
  lastAttemptError?: string;
  /** @format int32 */
  consecutiveFailures: number;
  /** @format date-time */
  cooldownUntil?: string;
}

export interface Image {
  url1x?: string;
  url2x?: string;
  url4x?: string;
}

export interface LeaderboardEntry {
  twitchId: string;
  displayName?: string;
  /** @format int32 */
  totalWins: number;
  /** @format int32 */
  russianRouletteWins: number;
  /** @format int32 */
  triviaWins: number;
}

export interface LeaderboardStats {
  /** @format int32 */
  place: number;
  user: LeaderboardEntry;
}

export interface LeaderboardTop {
  entries: LeaderboardEntry[];
}

export interface MaxPerStreamSetting {
  isEnabled: boolean;
  /** @format int32 */
  maxPerStream: number;
}

export interface MaxPerUserPerStreamSetting {
  isEnabled: boolean;
  /** @format int32 */
  maxPerUserPerStream: number;
}

export interface Pagination {
  cursor?: string;
}

export interface PredictionOutcomeDto {
  id: string;
  title: string;
  color: string;
  /** @format int32 */
  channelPoints: number;
}

export interface PredictionSnapshotDto {
  id: string;
  title: string;
  phase: string;
  startedAt?: string;
  locksAt?: string;
  endedAt?: string;
  winningOutcomeId?: string;
  outcomes: PredictionOutcomeDto[];
}

export interface PredictionSnapshotResponse {
  prediction: PredictionSnapshotDto;
}

export interface Reward {
  id?: string;
  title?: string;
  prompt?: string;
  /** @format int32 */
  cost: number;
}

export interface RewardRedemption {
  broadcasterId?: string;
  broadcasterLogin?: string;
  broadcasterName?: string;
  id?: string;
  userLogin?: string;
  userId?: string;
  userName?: string;
  userInput?: string;
  status: CustomRewardRedemptionStatus;
  /** @format date-time */
  redeemedAt: string;
  reward: Reward;
}

export interface RewardSyncResult {
  dryRun: boolean;
  /** @format int32 */
  created: number;
  /** @format int32 */
  updated: number;
  /** @format int32 */
  deleted: number;
  /** @format int32 */
  skipped: number;
  /** @format int32 */
  ambiguities: number;
  errors: string[];
  hasErrors: boolean;
}

export interface RxdcodxAvatarMissingUserDto {
  userId: string;
  userName?: string;
  profileImageUrl?: string;
  /** @format date-time */
  lastUpdated?: string;
}

export interface RxdcodxAvatarsDebugDto {
  /** @format int32 */
  usersWithoutAvatarsCount: number;
  usersWithoutAvatars: RxdcodxAvatarMissingUserDto[];
  message: string;
}

export interface ServerStatsResponse {
  /** @format double */
  cpuUsagePercent: number;
  /** @format int64 */
  memoryWorkingSetBytes: number;
  /** @format int64 */
  memoryPrivateBytes: number;
  /** @format int64 */
  memoryGcHeapBytes: number;
  /** @format int64 */
  memoryTotalBytes: number;
  /** @format double */
  uptimeSeconds: number;
  /** @format int32 */
  threadCount: number;
  osVersion: string;
  runtimeVersion: string;
  version: string;
  machineName: string;
  /** @format int32 */
  processorCount: number;
  isEventSubConnected: boolean;
  isTwitchChatConnected: boolean;
  isOwnerTokenValid: boolean;
  isBotTokenValid: boolean;
  activeChatAccount?: string;
  isChatFallback: boolean;
  /** @format date-time */
  twitchChatLastProbeAtUtc?: string;
  twitchChatLastProbeSucceeded?: boolean;
  twitchChatLastProbeError?: string;
  /** @format int32 */
  twitchChatLastProbeLatencyMs?: number;
  /** @format date-time */
  twitchChatLastPingAtUtc?: string;
  isAudioControllerConnected: boolean;
  isTtsServiceAvailable: boolean;
  isTtsConnected: boolean;
  isPuntoSwitcherEnabled: boolean;
  isTtsFilterEnabled: boolean;
  isDiscordTtsRelayEnabled: boolean;
  discordGatewayConnected: boolean;
  discordGatewayState?: string;
  /** @format date-time */
  discordGatewayLastConnectedAtUtc?: string;
  /** @format date-time */
  discordGatewayLastDisconnectedAtUtc?: string;
  discordGatewayDisconnectReason?: string;
  discordGatewayLastError?: string;
  /** @format date-time */
  discordGatewayLastHeartbeatAtUtc?: string;
  /** @format int32 */
  discordGatewayLastHeartbeatLatencyMs?: number;
  /** @format int32 */
  discordGatewayReconnectAttempts: number;
  /** @format date-time */
  discordGatewayNextReconnectAtUtc?: string;
  discordHealthCheckConfigured: boolean;
  discordHealthCheckState?: string;
  discordHealthCheckLastError?: string;
  /** @format int32 */
  discordHealthCheckLastLatencyMs?: number;
  lavalinkConnected: boolean;
  ttsHubConnected: boolean;
  discordRelayState?: string;
  /** @format date-time */
  generatedAtUtc: string;
  nearestWeddingAnniversaryName?: string;
  /** @format date-time */
  nearestWeddingAnniversaryDate?: string;
  nearestWeddingAnniversaryUser?: string;
}

export interface TestVoiceClipNotificationRequest {
  notifyTwitchChat: boolean;
  notifyTelegram: boolean;
  twitchNotificationTemplate?: string;
  telegramNotificationTemplate?: string;
}

export interface TriggerVoiceClipRequest {
  phrase?: string;
  source?: string;
}

export interface TwitchAccountStatus {
  accountKind: TwitchAccountKind;
  accountId?: string;
  login?: string;
  displayName?: string;
  hasToken: boolean;
  isTokenValid: boolean;
  needsReauth: boolean;
  /** @format date-time */
  createdAt?: string;
  /** @format date-time */
  expiresAt?: string;
}

export interface TwitchAuthStatusResponse {
  isChatConnected: boolean;
  isEventSubConnected: boolean;
  joinedChannels: string;
  /** @format date-time */
  lastConnectedAt?: string;
  /** @format date-time */
  lastDisconnectedAt?: string;
  lastDisconnectReason?: string;
  /** @format int32 */
  reconnectAttempts: number;
  isReconnecting: boolean;
  hasToken: boolean;
  /** @format date-time */
  tokenWhenCreated?: string;
  /** @format date-span */
  tokenExpiresIn?: string;
  isTokenExpired: boolean;
  owner: TwitchAccountStatus;
  bot: TwitchAccountStatus;
  activeChatAccount?: string;
  isChatFallback: boolean;
  /** @format date-time */
  lastChatProbeAtUtc?: string;
  lastChatProbeSucceeded?: boolean;
  lastChatProbeError?: string;
  /** @format int32 */
  lastChatProbeLatencyMs?: number;
  /** @format date-time */
  lastChatPingAtUtc?: string;
}

export interface TwitchConsoleChannelRequest {
  channel: string;
}

export interface TwitchConsoleIdentity {
  userId: string;
  login: string;
  displayName?: string;
  profileImageUrl?: string;
}

export interface TwitchConsoleSendRequest {
  channel: string;
  text: string;
}

export interface TwitchInboxEntry {
  /** @format date-time */
  receivedAtUtc: string;
  channel: string;
  userId: string;
  username: string;
  displayName: string;
  message: string;
  botUsername: string;
  isModerator: boolean;
  isVip: boolean;
  isSubscriber: boolean;
  isBroadcaster: boolean;
}

export interface TwitchUserDto {
  twitchId: string;
  userLogin: string;
  displayName: string;
  profileImageUrl?: string;
  chatColor?: string;
  isModerator: boolean;
  isVip: boolean;
  isBroadcaster: boolean;
  isSimpleUser: boolean;
  aliasNickname?: string;
  isInBlockList: boolean;
  /** @format date-time */
  followedAt?: string;
  /** @format date-time */
  lastUpdated?: string;
  /** @format date-time */
  createdAt?: string;
}

export interface TwitchUserEntity {
  /**
   * @minLength 1
   * @maxLength 50
   */
  twitchId: string;
  /**
   * @minLength 1
   * @maxLength 100
   */
  userLogin: string;
  /**
   * @minLength 1
   * @maxLength 100
   */
  displayName: string;
  /** @maxLength 500 */
  profileImageUrl?: string;
  /** @maxLength 20 */
  chatColor?: string;
  isModerator: boolean;
  isVip: boolean;
  isBroadcaster: boolean;
  /** @format date-time */
  followedAt?: string;
  /** @format date-time */
  lastUpdated: string;
  /** @format date-time */
  createdAt: string;
  /** @maxLength 100 */
  aliasNickname?: string;
  isInBlockList: boolean;
  isSimpleUser: boolean;
}

export interface UpdateAutoMessageRequest {
  message?: string;
}

export interface UpdateCustomRewardDto {
  title?: string;
  /** @format int32 */
  cost?: number;
  isEnabled?: boolean;
  prompt?: string;
  backgroundColor?: string;
  isUserInputRequired?: boolean;
  isMaxPerStreamEnabled?: boolean;
  /** @format int32 */
  maxPerStream?: number;
  isMaxPerUserPerStreamEnabled?: boolean;
  /** @format int32 */
  maxPerUserPerStream?: number;
  isGlobalCooldownEnabled?: boolean;
  /** @format int32 */
  globalCooldownSeconds?: number;
  shouldRedemptionsSkipRequestQueue?: boolean;
}

export interface UpdateCustomRewardRedemptionStatusRequest {
  status: CustomRewardRedemptionStatus;
}

export interface UpdateCustomRewardRequest {
  title?: string;
  prompt?: string;
  /** @format int32 */
  cost?: number;
  backgroundColor?: string;
  isEnabled?: boolean;
  isUserInputRequired?: boolean;
  isMaxPerStreamEnabled?: boolean;
  /** @format int32 */
  maxPerStream?: number;
  isMaxPerUserPerStreamEnabled?: boolean;
  /** @format int32 */
  maxPerUserPerStream?: number;
  isGlobalCooldownEnabled?: boolean;
  /** @format int32 */
  globalCooldownSeconds?: number;
  isPaused?: boolean;
  shouldRedemptionsSkipRequestQueue?: boolean;
}

export interface UpdateTwitchUserRequest {
  userLogin?: string;
  displayName?: string;
  profileImageUrl?: string;
  chatColor?: string;
  isModerator?: boolean;
  isVip?: boolean;
  isInBlockList?: boolean;
  aliasNickname?: string;
}

export interface UpdateVoiceClipSettingsRequest {
  phrases?: string[];
  language?: string;
  /** @format int32 */
  cooldownSeconds?: number;
  /** @format int32 */
  sensitivity?: number;
  notifyTwitchChat?: boolean;
  notifyTelegram?: boolean;
  twitchNotificationTemplate?: string;
  telegramNotificationTemplate?: string;
}

export interface VoiceClipHistoryEntryDto {
  /** @format uuid */
  id: string;
  createdAtUtc: string;
  phrase: string;
  source: string;
  status: string;
  twitchClipId?: string;
  editUrl?: string;
  clipUrl?: string;
  error?: string;
}

export interface VoiceClipNotificationTestResponse {
  results: VoiceClipNotificationTestResult[];
}

export interface VoiceClipNotificationTestResult {
  channel: string;
  success: boolean;
  message: string;
}

export interface VoiceClipSettingsDto {
  phrases: string[];
  language: string;
  /** @format int32 */
  cooldownSeconds: number;
  /** @format int32 */
  sensitivity: number;
  lastAutoTriggeredAtUtc?: string;
  /** @format int32 */
  cooldownRemainingSeconds: number;
  notifyTwitchChat: boolean;
  notifyTelegram: boolean;
  twitchNotificationTemplate: string;
  telegramNotificationTemplate: string;
}

export interface VoiceClipTriggerResponse {
  entry: VoiceClipHistoryEntryDto;
  /** @format int32 */
  cooldownRemainingSeconds: number;
}

export interface CreateWaifuRequest {
  shikiId: string;
  name: string;
  /** @format int64 */
  age: number;
  anime?: string;
  manga?: string;
  imageUrl?: string;
  /** @format uuid */
  audioId?: string;
}

export interface HusbandDto {
  twitchId: string;
  /** @format date-time */
  whenOrdered: string;
  waifuBrideId?: string;
  isPrivated: boolean;
  /** @format int64 */
  orderCount: number;
  waifuRollId?: string;
  /** @format date-time */
  whenPrivated?: string;
  /** @format int32 */
  lastWeddingCongratulatedMonths?: number;
}

export interface RoulettePrizeDto {
  id: string;
  image: string;
  text: string;
}

export interface UpdateHusbandRequest {
  waifuBrideId?: string;
  isPrivated?: boolean;
  waifuRollId?: string;
  /** @format date-time */
  whenPrivated?: string;
  /** @format int32 */
  lastWeddingCongratulatedMonths?: number;
}

export interface UpdateWaifuRequest {
  name?: string;
  /** @format int64 */
  age?: number;
  anime?: string;
  manga?: string;
  imageUrl?: string;
  isPrivated?: boolean;
  /** @format uuid */
  audioId?: string;
}

export interface WaifuDto {
  shikiId: string;
  name: string;
  /** @format int64 */
  age: number;
  anime?: string;
  manga?: string;
  /** @format date-time */
  whenAdded: string;
  /** @format date-time */
  lastOrder: string;
  /** @format int32 */
  orderCount: number;
  isPrivated: boolean;
  imageUrl: string;
  /** @format uuid */
  audioId?: string;
  audioName?: string;
}

export interface WaifuRollAudioDto {
  /** @format uuid */
  id: string;
  name: string;
  fileExtension: string;
  /** @format date-time */
  createdAt: string;
}

export interface ShikimoriCharacterRef {
  /** @format int64 */
  id: number;
  name: string;
  russianName?: string;
  description?: string;
  imageUrl: string;
  imagePath: string;
  animeTitle?: string;
  mangaTitle?: string;
}

export interface ShikimoriRateLimiterInfo {
  /** @format int32 */
  availablePerSecond: number;
  /** @format int32 */
  availablePerMinute: number;
  /** @format double */
  secondsToResetSecondWindow: number;
  /** @format double */
  secondsToResetMinuteWindow: number;
}

export interface ShikimoriTitleRef {
  /** @format int64 */
  id: number;
  name?: string;
  russianName?: string;
  /** @format int32 */
  year?: number;
  url: string;
}

export interface LinkRuleChatRefDto {
  platform: string;
  externalId: string;
  title: string;
}

export interface LinkRuleDto {
  /** @format uuid */
  id: string;
  name: string;
  /** @format int32 */
  order: number;
  isEnabled: boolean;
  pattern: string;
  replacement: string;
  action: string;
  platforms: string[];
  chatScope: string;
  ignoreBots: boolean;
  chats: LinkRuleChatRefDto[];
}

export interface LinkRuleSaveRequest {
  name?: string;
  /** @format int32 */
  order: number;
  isEnabled: boolean;
  pattern?: string;
  replacement?: string;
  action?: string;
  platforms?: string[];
  chatScope?: string;
  ignoreBots: boolean;
  chats?: LinkRuleChatRefDto[];
}

export interface LinkRulesSnapshotDto {
  masterEnabled: boolean;
  rules: LinkRuleDto[];
}

export interface SetMasterEnabledRequest {
  enabled: boolean;
}

export interface ValidateRuleRequest {
  pattern?: string;
  replacement?: string;
}

export interface ValidateRuleResult {
  isValid: boolean;
  errors: string[];
}

export interface TelegramAlertResult {
  /** @format int32 */
  recipients: number;
}

export interface TelegramAlertWebhookItem {
  status: string;
  labels: Record<string, string>;
  annotations: Record<string, string>;
  /** @format date-time */
  startsAt?: string;
  /** @format date-time */
  endsAt?: string;
}

export interface TelegramAlertWebhookRequest {
  status: string;
  receiver: string;
  groupLabels: Record<string, string>;
  commonLabels: Record<string, string>;
  alerts: TelegramAlertWebhookItem[];
}

export interface TelegramBotStatus {
  isConnected: boolean;
  /** @format int64 */
  botUserId?: number;
  botUsername?: string;
  errorMessage?: string;
  /** @format date-time */
  checkedAtUtc: string;
}

export interface TelegramConsoleSendRequest {
  text: string;
}

export interface TelegramInboxEntry {
  /** @format date-time */
  receivedAtUtc: string;
  /** @format int64 */
  chatId: number;
  /** @format int32 */
  messageId: number;
  text: string;
  isChannelPost: boolean;
  hasMedia: boolean;
}

export interface TelegramLinkRuleChatOptionDto {
  id: string;
  title: string;
}

export interface TelegramLinkRulePreviewDto {
  links: string[];
  changed: boolean;
}

export interface TelegramLinkRulePreviewRequest {
  pattern?: string;
  replacement?: string;
  text?: string;
}

export interface TelegramLinkRuleVariableDto {
  name: string;
  description: string;
  example: string;
}

export interface VerificationCodeRequest {
  code: string;
}

export interface WTelegramClientStatus {
  isAuthenticated: boolean;
  /** @format int64 */
  userId?: number;
  username?: string;
  phone?: string;
  errorMessage?: string;
  isAwaitingCode: boolean;
}

export interface WTelegramOperationResult {
  success: boolean;
  message: string;
  errorDetails?: string;
  clientStatus: WTelegramClientStatus;
}

export interface DiscordHealthCheckChannelRequest {
  channelId: any;
}

export interface DiscordHealthCheckRunResponse {
  success: boolean;
  /** @format int32 */
  latencyMs?: number;
  error?: string;
  status: DiscordHealthCheckStatusDto;
}

export interface DiscordHealthCheckStatusDto {
  configured: boolean;
  channelId?: string;
  state: DiscordHealthProbeState;
  /** @format date-time */
  lastRunAtUtc?: string;
  /** @format date-time */
  lastSuccessAtUtc?: string;
  /** @format int32 */
  lastLatencyMs?: number;
  /** @format date-time */
  nextRunAtUtc?: string;
  /** @format int32 */
  consecutiveFailures: number;
  lastError?: string;
}

export interface DiscordLinkRuleChatOptionDto {
  id: string;
  title: string;
}

export interface DiscordLinkRulePreviewDto {
  links: string[];
  changed: boolean;
}

export interface DiscordLinkRulePreviewRequest {
  pattern: string;
  replacement: string;
  text: string;
}

export interface DiscordLinkRuleVariableDto {
  name: string;
  description: string;
  example: string;
}

export interface DiscordStatusResponse {
  isConnected: boolean;
  ttsRelay: TtsRelayStatus;
  state: DiscordGatewayConnectionState;
  /** @format date-time */
  lastConnectedAtUtc?: string;
  /** @format date-time */
  lastDisconnectedAtUtc?: string;
  disconnectReason?: string;
  lastError?: string;
  /** @format date-time */
  lastHeartbeatAtUtc?: string;
  /** @format int32 */
  lastHeartbeatLatencyMs?: number;
  /** @format int32 */
  reconnectAttempts: number;
  /** @format date-time */
  nextReconnectAtUtc?: string;
  healthCheckConfigured: boolean;
  healthCheckChannelId?: string;
  healthCheckState: DiscordHealthProbeState;
  /** @format date-time */
  healthCheckLastRunAtUtc?: string;
  /** @format date-time */
  healthCheckLastSuccessAtUtc?: string;
  /** @format int32 */
  healthCheckLastLatencyMs?: number;
  /** @format date-time */
  healthCheckNextRunAtUtc?: string;
  /** @format int32 */
  healthCheckConsecutiveFailures: number;
  healthCheckLastError?: string;
}

export interface TtsRelayStatus {
  isVoiceRoutingEnabled: boolean;
  gatewayConnected: boolean;
  lavalinkConnected: boolean;
  ttsHubConnected: boolean;
  targetUserInChannel: boolean;
  botInChannel: boolean;
  lastError?: string;
}

export interface BaseCommand {
  commandName: string;
  description: string;
  isAdminCommand: boolean;
  availablePlatforms: Platform[];
  aliases: string[];
  parameters: CommandParameterInfo[];
  visibility: CommandVisibility;
  supportsInline: boolean;
  supportsMediaInline: boolean;
  isDurable: boolean;
  inlinePreviewUrl?: string;
  inlineTitle: string;
  inlineDescription: string;
}

export interface CommandAttachment {
  kind: CommandAttachmentKind;
  url: string;
  caption?: string;
  fileName?: string;
  mimeType?: string;
  /** @format double */
  durationSeconds?: number;
  /** @format int32 */
  width?: number;
  /** @format int32 */
  height?: number;
}

export interface CommandParameterInfo {
  name: string;
  description: string;
  type: CommandParameterType;
  required: boolean;
  defaultValue?: string;
}

export interface CommandResult {
  success: boolean;
  text: string;
  errorCode: CommandErrorCode;
  jobId?: string;
  attachments: CommandAttachment[];
}

export interface DownloadJobStatusDto {
  jobId: string;
  shortJobId: string;
  /** @format int32 */
  status: number;
  sourceKind: string;
  title: string;
  stage: string;
  profile: string;
  failureCategory: string;
  failureReason: string;
  artifactUrl: string;
  artifactFileName: string;
  /** @format int64 */
  artifactSizeBytes: number;
  /** @format double */
  artifactDurationSeconds: number;
  /** @format int32 */
  artifactWidth: number;
  /** @format int32 */
  artifactHeight: number;
  trimmed: boolean;
  caption: string;
  /** @format int32 */
  attemptCount: number;
  /** @format int64 */
  processingTimeMs: number;
  createdAtUtc: string;
  completedAtUtc: string;
}

export interface TekkenAliasRequest {
  alias: string;
}

export interface TekkenCharacterDetailDto {
  slug: string;
  name: string;
  aliases: string[];
  hasImage: boolean;
  imageUrl: string;
  moves: TekkenMoveDto[];
}

export interface TekkenCharacterSummaryDto {
  slug: string;
  name: string;
  aliases: string[];
  /** @format int32 */
  moveCount: number;
  hasImage: boolean;
  imageUrl: string;
}

export interface TekkenMoveDto {
  command: string;
  name?: string;
  hitLevel?: string;
  damage?: string;
  startUpFrame?: string;
  blockFrame?: string;
  hitFrame?: string;
  counterHitFrame?: string;
  recovery?: string;
  videoUrl?: string;
  notes?: string[];
  stanceCode?: string;
  stanceName?: string;
  heatEngage: boolean;
  heatSmash: boolean;
  powerCrush: boolean;
  throw: boolean;
  homing: boolean;
  tornado: boolean;
  heatBurst: boolean;
  requiresHeat: boolean;
}

export interface TekkenSearchItemDto {
  characterSlug: string;
  characterName: string;
  move: TekkenMoveDto;
}

export interface TekkenSearchResponseDto {
  query: string;
  characterSlug?: string;
  characterName?: string;
  /** @format int32 */
  total: number;
  /** @format int32 */
  limit: number;
  /** @format int32 */
  offset: number;
  items: TekkenSearchItemDto[];
}

export interface BaseTrackInfo {
  /** @format uuid */
  id: string;
  /** @maxLength 300 */
  trackName: string;
  authors?: string[];
  /** @format date-span */
  duration: string;
  /** @format uri */
  url: string;
  /** @format date-time */
  lastTimePlays: string;
  /** @format uri */
  artworkUrl?: string;
  videoId?: string;
  /** @maxLength 512 */
  mediaUrl?: string;
  /** @maxLength 16 */
  mediaKind?: string;
  /** @maxLength 16 */
  cacheStatus: string;
  isDeleted: boolean;
  /** @format date-time */
  createdAt: string;
  /** @format date-time */
  updatedAt: string;
  title: string;
}

export interface BrowserTrackInfo {
  source: string;
  title: string;
  artist?: string;
  album?: string;
  artworkUrl?: string;
  url?: string;
  /** @format double */
  durationSeconds?: number;
  /** @format double */
  positionSeconds: number;
  reportedAtUtc: string;
}

export interface PlayerState {
  /** @format uuid */
  id: string;
  /** @format uuid */
  stateVersion: string;
  /** @format uuid */
  currentQueueItemId?: string;
  /** @format date-span */
  currentTrackProgress?: string;
  /** @format int64 */
  seekRevision: number;
  /** @format int64 */
  volumeRevision: number;
  state: PlayerStateStateEnum;
  videoState: PlayerStateVideoStateEnum;
  isMuted: boolean;
  pausedByMute: boolean;
  /** @format float */
  volume: number;
  currentQueueItem?: QueueItem;
  browserTrack?: BrowserTrackInfo;
}

export interface QueueItem {
  /** @format uuid */
  id: string;
  /** @format uuid */
  trackId: string;
  track?: BaseTrackInfo;
  /** @format int32 */
  queueOrder: number;
  /**
   * @minLength 1
   * @maxLength 50
   */
  requestedByTwitchId: string;
  /** @maxLength 256 */
  requestedByDisplayName: string;
  /** @format date-time */
  requestedAt: string;
}

export interface QueueReorderRequest {
  /** @format uuid */
  queueItemId: string;
  /** @format int32 */
  newPosition: number;
}

export interface YouTubeCacheStatusDto {
  videoId: string;
  status: string;
  mediaUrl: string;
  mediaKind: string;
  failureReason?: string;
}

export interface YouTubeSearchResultDto {
  videoId: string;
  title: string;
  author: string;
  /** @format double */
  durationSeconds: number;
  thumbnailUrl: string;
  url: string;
}

export interface MediaFileInfo {
  type: MediaFileInfoTypeEnum;
  filePath: string;
  isLocalFile: boolean;
  fileName: string;
  extension: string;
  isFileNotConvertable: boolean;
}

export interface MediaInfo {
  /** @format uuid */
  id: string;
  textInfo: MediaTextInfo;
  fileInfo: MediaFileInfo;
  positionInfo: MediaPositionInfo;
  metaInfo: MediaMetaInfo;
  stylesInfo: MediaStylesInfo;
}

export interface MediaMetaInfo {
  /** @format int32 */
  twitchPointsCost: number;
  /** @format uuid */
  twitchGuid?: string;
  vip: boolean;
  displayName: string;
  isLooped: boolean;
  isFreezeRequired: boolean;
  /** @format int32 */
  duration: number;
  priority: MediaMetaInfoPriorityEnum;
  /** @format int32 */
  volume: number;
  isEnabled: boolean;
  isVoiceActivationEnabled: boolean;
}

export interface MediaPositionInfo {
  isProportion: boolean;
  isResizeRequires: boolean;
  /** @format int32 */
  height: number;
  /** @format int32 */
  width: number;
  isRotated: boolean;
  /** @format int32 */
  rotation: number;
  /** @format int32 */
  xCoordinate: number;
  /** @format int32 */
  yCoordinate: number;
  randomCoordinates: boolean;
  isVerticallCenter: boolean;
  isHorizontalCenter: boolean;
  isUseOriginalWidthAndHeight: boolean;
}

export interface MediaStylesInfo {
  isBorder: boolean;
  isShowLetterbox: boolean;
}

export interface MediaTextInfo {
  keyWordsColor?: string;
  triggerWord?: string;
  text?: string;
  textColor?: string;
  keyWordSybmolDelimiter?: string;
}

export interface OverlayTestEventRequest {
  eventName: string;
  payloadJson?: string;
}

export interface SpeechTranscriptCommitRequest {
  sessionId?: string;
  text?: string;
}

export interface VoiceActivationPauseRequest {
  paused: boolean;
}

export interface VoiceActivationSettingsDto {
  /** @format int32 */
  globalCooldownSeconds: number;
  /** @format int32 */
  perAlertCooldownSeconds: number;
  /** @format int32 */
  transcriptWindowWords: number;
  isPaused: boolean;
}

export interface VoiceActivationSettingsUpdateRequest {
  /** @format int32 */
  globalCooldownSeconds: number;
  /** @format int32 */
  perAlertCooldownSeconds: number;
  /** @format int32 */
  transcriptWindowWords: number;
}

export interface ScoreboardColorsDto {
  mainColor: string;
  playerNamesColor: string;
  tournamentTitleColor: string;
  fightModeColor: string;
  scoreColor: string;
  backgroundColor: string;
  borderColor: string;
}

export interface ScoreboardDto {
  player1: ScoreboardPlayerDto;
  player2: ScoreboardPlayerDto;
  meta: ScoreboardMeta;
  colors: ScoreboardColorsDto;
  isVisible: boolean;
  /** @format int32 */
  animationDuration: number;
  layout?: ScoreboardLayoutDto;
}

export interface ScoreboardLayoutDto {
  /** @format int32 */
  headerTop: number;
  /** @format int32 */
  headerLeft: number;
  /** @format int32 */
  playersTop: number;
  /** @format int32 */
  playersLeft: number;
  /** @format int32 */
  playersRight: number;
  /** @format int32 */
  headerHeight: number;
  /** @format int32 */
  headerWidth: number;
  /** @format int32 */
  playerBarHeight: number;
  /** @format int32 */
  playerBarWidth: number;
  /** @format int32 */
  scoreSize: number;
  /** @format int32 */
  flagSize: number;
  /** @format int32 */
  spacing: number;
  /** @format int32 */
  padding: number;
  showHeader: boolean;
  showFlags: boolean;
  showSponsors: boolean;
  showTags: boolean;
}

export interface ScoreboardMeta {
  title: string;
  fightRule: string;
}

export interface ScoreboardPlayerDto {
  name: string;
  sponsor: string;
  /** @format int32 */
  score: number;
  tag: string;
  flag: string;
  final: string;
}

export interface ApiMediaInfo {
  /** @format uuid */
  id: string;
  textInfo: MediaTextInfo;
  fileInfo: MediaFileInfo;
  positionInfo: MediaPositionInfo;
  metaInfo: MediaMetaInfo;
  stylesInfo: MediaStylesInfo;
}

export interface BulkMoveRequest {
  ids: string[];
  dryRun: boolean;
  targetDirectory: string;
}

export interface BulkOperationResultDto {
  /** @format int32 */
  requested: number;
  /** @format int32 */
  succeeded: number;
  /** @format int32 */
  failed: number;
  errors: string[];
}

export interface BulkRestoreRequest {
  ids: string[];
  dryRun: boolean;
}

export interface BulkStorageRequest {
  ids: string[];
  dryRun: boolean;
}

export interface CreateMemeOrderDto {
  /** @minLength 1 */
  filePath: string;
  /** @format int32 */
  memeTypeId?: number;
}

export interface CreateMemeTypeDto {
  /**
   * @minLength 1
   * @maxLength 50
   */
  name: string;
  /** @minLength 1 */
  folderPath: string;
}

export interface GitStatusResult {
  isRepositoryReady: boolean;
  pendingPaths: string[];
  currentBranch?: string;
  error?: string;
}

export interface IndexResultDto {
  /** @format int32 */
  added: number;
  /** @format int32 */
  updated: number;
}

export interface MediaGitSyncRequest {
  ids: string[];
}

export interface MediaGitSyncResultDto {
  /** @format int32 */
  filesSelected: number;
  committed: boolean;
}

export interface MediaStorageBrowseDirectory {
  name: string;
  relativePath: string;
  hasChildren: boolean;
}

export interface MediaStorageBrowseFile {
  name: string;
  relativePath: string;
  /** @format int64 */
  sizeBytes: number;
  /** @format date-time */
  lastWriteTimeUtc: string;
  /** @format uuid */
  storageEntryId?: string;
  /** @format int32 */
  mediaType?: number;
  isIndexed: boolean;
  /** @format date-time */
  uploadedAt?: string;
  /** @format date-time */
  lastDownloadedAt?: string;
}

export interface MediaStorageBrowseResult {
  name: string;
  relativePath: string;
  parentDirectory?: string;
  directories: MediaStorageBrowseDirectory[];
  files: MediaStorageBrowseFile[];
}

export interface MediaStorageEntryDto {
  /** @format uuid */
  id: string;
  path: string;
  fileName: string;
  extension: string;
  mediaType: MediaType;
  /** @format int64 */
  sizeBytes: number;
  /** @format date-time */
  uploadedAt: string;
  /** @format date-time */
  lastDownloadedAt?: string;
  /** @format date-time */
  deletedAt?: string;
  originalPath?: string;
  isDeleted: boolean;
}

export interface MediaStorageSearchResultDto {
  entries: MediaStorageEntryDto[];
  /** @format int32 */
  total: number;
  /** @format int32 */
  page: number;
  /** @format int32 */
  pageSize: number;
}

export interface MediaStorageTextPreviewDto {
  content: string;
  /** @format int64 */
  sizeBytes: number;
  truncated: boolean;
}

export interface MemeOrderDto {
  /** @format uuid */
  id: string;
  /** @format int32 */
  order: number;
  /** @minLength 1 */
  filePath: string;
  /** @format int32 */
  memeTypeId?: number;
  type: MemeTypeDto;
}

export interface MemeTypeDto {
  /** @format int32 */
  id: number;
  /**
   * @minLength 1
   * @maxLength 50
   */
  name: string;
  /** @minLength 1 */
  folderPath: string;
}

export interface ProblemDetails {
  type?: string;
  title?: string;
  /** @format int32 */
  status?: number;
  detail?: string;
  instance?: string;
  [key: string]: any;
}

export interface UpdateMemeOrderDto {
  /** @minLength 1 */
  filePath: string;
  /** @format int32 */
  memeTypeId?: number;
  /**
   * @format int32
   * @min 1
   * @max 2147483647
   */
  order: number;
}

export interface UpdateMemeTypeDto {
  /**
   * @minLength 1
   * @maxLength 50
   */
  name: string;
  /** @minLength 1 */
  folderPath: string;
}

export interface DashboardActivityActor {
  actorDisplayName: string;
  /** @format int32 */
  count: number;
}

export interface DashboardActivityDto {
  /** @format date-time */
  occurredAtUtc: string;
  level: string;
  service: string;
  activityType?: string;
  category?: string;
  platform?: string;
  outcome?: string;
  actorDisplayName?: string;
  message: string;
  rawMessage?: string;
}

export interface DashboardActivityStatsResponse {
  /** @format int32 */
  total: number;
  /** @format int32 */
  warnings: number;
  /** @format int32 */
  errors: number;
  byAction: Record<string, number>;
  byService: Record<string, number>;
  byPlatform: Record<string, number>;
  timeline: DashboardActivityTimelinePoint[];
  topActors: DashboardActivityActor[];
}

export interface DashboardActivityTimelinePoint {
  /** @format date-time */
  timestampUtc: string;
  /** @format int32 */
  count: number;
}

export interface DashboardEventDto {
  /** @format uuid */
  id: string;
  type: string;
  sourceService: string;
  /** @format date-time */
  occurredAtUtc: string;
  actorDisplayName?: string;
  payloadJson: string;
}

export interface DashboardEventStatsResponse {
  /** @format int32 */
  total: number;
  byType: Record<string, number>;
  topActors: ValueTuple2[];
}

export interface DashboardInfraEntry {
  name: string;
  status: string;
}

export interface DashboardMetricsHistoryResponse {
  points: DashboardMetricsPoint[];
}

export interface DashboardMetricsPoint {
  /** @format date-time */
  timestampUtc: string;
  /** @format double */
  cpuPercent?: number;
  /** @format int64 */
  memoryBytes?: number;
  /** @format int64 */
  gcHeapBytes?: number;
}

export interface DashboardOverviewResponse {
  services: DashboardServiceEntry[];
  infrastructure: DashboardInfraEntry[];
  /** @format int32 */
  activeAlerts: number;
  metricsAvailable: boolean;
  connections: Record<string, boolean>;
  /** @format date-time */
  generatedAtUtc: string;
}

export interface DashboardServiceEntry {
  name: string;
  displayName: string;
  status: string;
  /** @format double */
  cpuPercent?: number;
  /** @format int64 */
  memoryBytes?: number;
  /** @format int64 */
  gcHeapBytes?: number;
  /** @format int64 */
  threadsCount?: number;
  /** @format double */
  uptimeSeconds?: number;
}

export interface EnvironmentVariable {
  key: string;
  value?: string;
  description?: string;
  /** @format date-time */
  createdAt: string;
  /** @format date-time */
  updatedAt: string;
}

export interface RootState {
  name: string;
  value: string;
  description: string;
  typeDescription: string;
}

export interface SetEnvironmentVariableRequest {
  key: string;
  value?: string;
  description?: string;
}

export interface StreamArchiveConfig {
  /** @format uuid */
  id: string;
  /** @format int64 */
  telegramChannelId: number;
  fileNameFormat: string;
  /** @format date-span */
  checkSpan: string;
  folderPath: string;
  isConvertFile: boolean;
  fileConvertType: StreamArchiveVideoFormats;
}

export interface UpdateValueRequest {
  value: string;
}

export interface ValidateFolderRequest {
  folderPath: string;
}

export interface ValidateFolderResponse {
  exists: boolean;
  accessible: boolean;
  /** @format int32 */
  videoFilesCount: number;
  sampleFiles: string[];
}

export type ValueTuple2 = object;

export type SoundRequestYouTubeCacheStatusDtoOperationResultStatusCodeEnum =
  HttpStatusCode;
export const SoundRequestYouTubeCacheStatusDtoOperationResultStatusCodeEnum =
  HttpStatusCode;

export type SoundRequestYouTubeSearchResultDtoListOperationResultStatusCodeEnum =
  HttpStatusCode;
export const SoundRequestYouTubeSearchResultDtoListOperationResultStatusCodeEnum =
  HttpStatusCode;

export type SoundRequestBaseTrackInfoListOperationResultStatusCodeEnum =
  HttpStatusCode;
export const SoundRequestBaseTrackInfoListOperationResultStatusCodeEnum =
  HttpStatusCode;

export type SoundRequestQueueItemListOperationResultStatusCodeEnum =
  HttpStatusCode;
export const SoundRequestQueueItemListOperationResultStatusCodeEnum =
  HttpStatusCode;

export type SoundRequestStringOperationResultStatusCodeEnum = HttpStatusCode;
export const SoundRequestStringOperationResultStatusCodeEnum = HttpStatusCode;

export type SoundRequestPlayerStateOperationResultStatusCodeEnum =
  HttpStatusCode;
export const SoundRequestPlayerStateOperationResultStatusCodeEnum =
  HttpStatusCode;

export enum PlayerStateStateEnum {
  Stopped = "Stopped",
  Playing = "Playing",
  Paused = "Paused",
  SwitchingTrack = "SwitchingTrack",
  WaitingForTrack = "WaitingForTrack",
}

export enum PlayerStateVideoStateEnum {
  Video = "Video",
  NoVideo = "NoVideo",
  AudioOnly = "AudioOnly",
}

export type MediaFileInfoTypeEnum = MediaType;
export const MediaFileInfoTypeEnum = MediaType;

export type MediaMetaInfoPriorityEnum = MediaAlertPriority;
export const MediaMetaInfoPriorityEnum = MediaAlertPriority;

export type AlertsStringOperationResultStatusCodeEnum = HttpStatusCode;
export const AlertsStringOperationResultStatusCodeEnum = HttpStatusCode;

export type ScoreboardScoreboardDtoOperationResultStatusCodeEnum =
  HttpStatusCode;
export const ScoreboardScoreboardDtoOperationResultStatusCodeEnum =
  HttpStatusCode;
// ========================================
// SignalR-специфичные типы
// ========================================

export interface AddNewWaifuEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  color: string;
  /** @format uuid */
  correlationId?: string;
  displayName: string;
  user?: TwitchUserDto;
  waifu?: WaifuDto;
}

export interface AdhdConfigEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  config?: AdhdLayoutConfigDto;
  /** @format uuid */
  correlationId?: string;
}

export interface AdhdEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  /** @format int32 */
  seconds: number;
}

export interface AdhdLayoutConfigDto {
  /** @format int32 */
  dvdLogosCount: number;
  showBreakingNews: boolean;
  showCatisa: boolean;
  showDVDLogos: boolean;
  showFitnessVideo: boolean;
  showGTAVideo: boolean;
  showHydraulicMobileVideo: boolean;
  showLOFIGirl: boolean;
  showMukbangVideo: boolean;
  showNotifications: boolean;
  showQuiz: boolean;
  showRainEffect: boolean;
  showSlimeVideo: boolean;
  showStreamerVideo: boolean;
  showSurfer: boolean;
  showTimer: boolean;
}

export interface AlertEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  media?: MediaDto;
}

export interface AlertsEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  media: MediaDto[];
}

export interface AllRefundEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  user?: TwitchUserDto;
}

export interface BrowserTrackSnapshot {
  album?: string;
  artist?: string;
  artworkUrl?: string;
  /** @format double */
  durationSeconds?: number;
  /** @format double */
  positionSeconds: number;
  reportedAtUtc: string;
  source: string;
  title: string;
  url?: string;
}

export interface CancellationToken {
  canBeCanceled: boolean;
  isCancellationRequested: boolean;
  waitHandle: WaitHandle;
}

export interface ChatEventMessageEvent {
  /** @format int32 */
  bits: number;
  /** @format double */
  bitsInDollars: number;
  botUsername: string;
  channel: string;
  chatColor?: string;
  customRewardId?: string;
  displayName: string;
  emoteReplacedMessage?: string;
  id: string;
  isBroadcaster: boolean;
  isFirstMessage: boolean;
  isHighlighted: boolean;
  isModerator: boolean;
  isSkippingSubMode: boolean;
  isVip: boolean;
  message: string;
  roomId: string;
  /** @format date-time */
  timestamp: string;
  /** @format date-time */
  tmiSent: string;
  user?: TwitchUser;
  userId: string;
  userName: string;
}

export interface DeleteMessageEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  id: string;
}

export interface EmojiRouletteEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  outcome: EmojiRouletteEventOutcomeEnum;
  /** @format int32 */
  refundedPoints: number;
  /** @format int32 */
  refundedRedemptions: number;
  slots: EmojiRouletteSlot[];
  user?: TwitchUserDto;
}

export interface EmojiRouletteSlot {
  emoteId: string;
  name: string;
  provider: string;
  scope: string;
}

export interface FrogDto {
  category?: string;
  commonName: string;
  family?: string;
  habits?: string;
  /** @format date-time */
  lastOrder: string;
  /** @format int32 */
  orderCount: number;
  /** @format int32 */
  pid: number;
  russianName?: string;
  scientificName: string;
  size?: string;
  status?: string;
  thumbnailUrl: string;
  /** @format date-time */
  whenAdded: string;
}

export interface FrogRollEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  frog?: FrogDto;
  user?: TwitchUserDto;
}

export interface FumoDto {
  character: string;
  characterTranslit?: string;
  /** @format date-time */
  lastOrder: string;
  /** @format int32 */
  mfcId: number;
  name: string;
  /** @format int32 */
  orderCount: number;
  origin?: string;
  /** @format double */
  rating: number;
  /** @format int32 */
  ratingCount: number;
  thumbnailUrl: string;
  /** @format date-time */
  whenAdded: string;
}

export interface FumoFridayEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  user?: TwitchUserDto;
}

export interface FumoRollEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format int32 */
  collectedCount: number;
  /** @format uuid */
  correlationId?: string;
  fumo?: FumoDto;
  /** @format int32 */
  totalCount: number;
  user?: TwitchUserDto;
}

export interface GaoAlertEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  /** @format uuid */
  id: string;
  isJustText: boolean;
  justText?: string;
  twitchUser?: TwitchUserDto;
}

export interface HighliteEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  color: string;
  /** @format uuid */
  correlationId?: string;
  id: string;
  message?: ChatEventMessageEvent;
}

export interface HusbandAutoHelloDto {
  /** @format uuid */
  guid: string;
  husbandId: string;
  /** @format date-time */
  time: string;
}

export interface HusbandCoolDownDto {
  /** @format uuid */
  guid: string;
  husbandId: string;
  /** @format date-time */
  time: string;
}

export interface MediaDto {
  mediaInfo: MediaInfo;
  /** @format date-time */
  uploadStartTime: string;
}

export interface MergeWaifuEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  husband?: HusbandDto;
  waifu?: WaifuDto;
}

export interface MikuMikuBeamEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  users: TwitchUserDto[];
}

export interface MikuModuleDto {
  description?: string;
  designer?: string;
  japaneseName?: string;
  /** @format date-time */
  lastOrder: string;
  /** @format int32 */
  orderCount: number;
  /** @format int32 */
  pageId: number;
  songs?: string;
  thumbnailUrl: string;
  title: string;
  /** @format date-time */
  whenAdded: string;
}

export interface MikuMondayEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  availableTracks?: MikuTrackDto[];
  /** @format uuid */
  correlationId?: string;
  /** @format uuid */
  id: string;
  selectedTrack?: MikuTrackDto;
  skipAvailableTracksUpdate: boolean;
  twitchUser?: TwitchUserDto;
}

export interface MikuRollEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format int32 */
  collectedCount: number;
  /** @format uuid */
  correlationId?: string;
  module?: MikuModuleDto;
  /** @format int32 */
  totalCount: number;
  user?: TwitchUserDto;
}

export interface MikuTrackDto {
  artist: string;
  /** @format uuid */
  id: string;
  /** @format int32 */
  number: number;
  thumbnailUrl?: string;
  title: string;
  url: string;
}

export interface NewMessageEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  id: string;
  message?: ChatEventMessageEvent;
}

export interface PlayerStateHubDto {
  browserTrack?: BrowserTrackSnapshot;
  currentQueueItem?: QueueItemHubDto;
  currentQueueItemId?: string;
  currentTrackProgress?: string;
  id: string;
  isMuted: boolean;
  pausedByMute: boolean;
  /** @format int64 */
  seekRevision: number;
  state: PlayerStateHubDtoStateEnum;
  videoState: PlayerStateHubDtoVideoStateEnum;
  /** @format float */
  volume: number;
  /** @format int64 */
  volumeRevision: number;
}

export interface PlayerStateSnapshot {
  browserTrack?: BrowserTrackSnapshot;
  currentQueueItem?: QueueItemSnapshot;
  currentQueueItemId: string;
  /** @format int64 */
  currentTrackProgressMilliseconds: number;
  /** @format int64 */
  currentTrackProgressSeconds: number;
  hasCurrentTrackProgress: boolean;
  id: string;
  isMuted: boolean;
  pausedByMute: boolean;
  /** @format int64 */
  seekRevision: number;
  state: PlayerStateSnapshotStateEnum;
  videoState: PlayerStateSnapshotVideoStateEnum;
  /** @format float */
  volume: number;
  /** @format int64 */
  volumeRevision: number;
}

export interface PredictionEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  /** @format date-time */
  endedAt?: string;
  id: string;
  /** @format date-time */
  locksAt?: string;
  outcomes: PredictionOutcomeEvent[];
  phase: string;
  /** @format date-time */
  startedAt?: string;
  title: string;
  winningOutcomeId?: string;
}

export interface PredictionOutcomeEvent {
  /** @format int64 */
  channelPoints: number;
  color: string;
  id: string;
  title: string;
}

export interface QueueItemHubDto {
  id: string;
  requestedAt: string;
  requestedByDisplayName: string;
  requestedByTwitchId: string;
  track?: TrackInfoHubDto;
}

export interface QueueItemSnapshot {
  id: string;
  /** @format int32 */
  queueOrder: number;
  requestedAt: string;
  requestedByDisplayName: string;
  requestedByTwitchId: string;
  track?: TrackInfo;
  trackId: string;
}

export interface QueueState {
  queue: QueueItemSnapshot[];
}

export interface RootStateChangedSnapshot {
  changeKind: string;
  name: string;
  value: string;
}

export interface SafeWaitHandle {
  isClosed: boolean;
  isInvalid: boolean;
}

export interface ScoreboardColors {
  backgroundColor: string;
  borderColor: string;
  fightModeColor: string;
  mainColor: string;
  playerNamesColor: string;
  scoreColor: string;
  tournamentTitleColor: string;
}

export interface ScoreboardLayoutSnapshot {
  /** @format int32 */
  flagSize: number;
  /** @format int32 */
  headerHeight: number;
  /** @format int32 */
  headerLeft: number;
  /** @format int32 */
  headerTop: number;
  /** @format int32 */
  headerWidth: number;
  /** @format int32 */
  padding: number;
  /** @format int32 */
  playerBarHeight: number;
  /** @format int32 */
  playerBarWidth: number;
  /** @format int32 */
  playersLeft: number;
  /** @format int32 */
  playersRight: number;
  /** @format int32 */
  playersTop: number;
  /** @format int32 */
  scoreSize: number;
  showFlags: boolean;
  showHeader: boolean;
  showSponsors: boolean;
  showTags: boolean;
  /** @format int32 */
  spacing: number;
}

export interface ScoreboardPlayer {
  final: string;
  flag: string;
  name: string;
  /** @format int32 */
  score: number;
  sponsor: string;
  tag: string;
}

export interface ScoreboardSnapshot {
  player1?: ScoreboardPlayer;
  player2?: ScoreboardPlayer;
  /** @format int32 */
  animationDuration: number;
  colors?: ScoreboardColors;
  isVisible: boolean;
  layout?: ScoreboardLayoutSnapshot;
  meta?: ScoreboardMeta;
}

export interface ScreenEmojisParticlesEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  message: string;
}

export interface ScreenParticlesEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  particles: string;
}

export interface ShowCurrentWifeEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  husband?: HusbandDto;
  waifu?: WaifuDto;
}

export interface TikTokEditEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  guid: string;
  text: string;
}

export interface TrackInfo {
  artworkUrl: string;
  authors: string[];
  cacheStatus: string;
  createdAt: string;
  /** @format int64 */
  durationSeconds: number;
  id: string;
  isDeleted: boolean;
  lastTimePlays: string;
  mediaKind: string;
  mediaUrl: string;
  trackName: string;
  updatedAt: string;
  url: string;
  videoId: string;
}

export interface TrackInfoHubDto {
  artworkUrl?: string;
  authors?: string[];
  cacheStatus: string;
  duration?: string;
  id: string;
  mediaKind?: string;
  mediaUrl?: string;
  trackName: string;
  url?: string;
  videoId?: string;
}

export interface TwitchUser {
  aliasNickname?: string;
  chatColor?: string;
  /** @format date-time */
  createdAt: string;
  displayName: string;
  /** @format date-time */
  followedAt?: string;
  isInBlockList: boolean;
  isModerator: boolean;
  isVip: boolean;
  /** @format date-time */
  lastUpdated: string;
  profileImageUrl?: string;
  twitchId: string;
  userLogin: string;
}

export interface VipAlertEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  displayName: string;
}

export interface VolumeUpdateResult {
  /** @format float */
  volume: number;
  /** @format int64 */
  volumeRevision: number;
}

export interface WaifuRollEvent {
  /** @format int32 */
  ackTimeoutMs?: number;
  /** @format uuid */
  correlationId?: string;
  husband?: HusbandDto;
  waifu?: WaifuDto;
}

export interface WaitHandle {
  /** @deprecated */
  handle: any;
  safeWaitHandle: SafeWaitHandle;
}

export enum EmojiRouletteEventOutcomeEnum {
  Miss = "Miss",
  SameEmoji = "SameEmoji",
  Jackpot = "Jackpot",
}

export type PlayerStateHubDtoStateEnum = PlayerStateStateEnum;
export const PlayerStateHubDtoStateEnum = PlayerStateStateEnum;

export type PlayerStateHubDtoVideoStateEnum = PlayerStateVideoStateEnum;
export const PlayerStateHubDtoVideoStateEnum = PlayerStateVideoStateEnum;

export type PlayerStateSnapshotStateEnum = PlayerStateStateEnum;
export const PlayerStateSnapshotStateEnum = PlayerStateStateEnum;

export type PlayerStateSnapshotVideoStateEnum = PlayerStateVideoStateEnum;
export const PlayerStateSnapshotVideoStateEnum = PlayerStateVideoStateEnum;
