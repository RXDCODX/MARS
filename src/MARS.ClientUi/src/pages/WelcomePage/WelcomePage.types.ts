export interface ServerStats {
  cpuUsagePercent: number;
  memoryWorkingSetBytes: number;
  memoryPrivateBytes: number;
  memoryGcHeapBytes: number;
  memoryTotalBytes: number;
  uptimeSeconds: number;
  threadCount: number;
  osVersion: string;
  runtimeVersion: string;
  machineName: string;
  processorCount: number;
  isEventSubConnected: boolean;
  isTwitchChatConnected: boolean;
  isAudioControllerConnected: boolean;
  isTtsServiceAvailable: boolean;
  isTtsConnected: boolean;
  isPuntoSwitcherEnabled: boolean;
  isTtsFilterEnabled: boolean;
  isDiscordTtsRelayEnabled: boolean;
  discordGatewayConnected: boolean;
  lavalinkConnected: boolean;
  ttsHubConnected: boolean;
  discordRelayState?: string | null;
  generatedAtUtc?: string;
  nearestWeddingAnniversaryName?: string;
  nearestWeddingAnniversaryDate?: string;
  nearestWeddingAnniversaryUser?: string;
}
