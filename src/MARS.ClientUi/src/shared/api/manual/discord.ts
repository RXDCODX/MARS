/**
 * Discord: статус gateway, проверка техканала и ручной реконнект.
 *
 * Эндпоинты `/api/Discord/*` пока не описаны в OpenAPI-документах, поэтому
 * ручной клиент живёт здесь. Ответ — конверт `DiscordOperationResult`
 * (`{ success, message, data }`), который `HttpClient` разворачивает сам:
 * полезная нагрузка лежит в `response.data.data`, а `success: false`
 * превращается в исключение с текстом `message`.
 */

import {
  ContentType,
  HttpClient,
  type RequestParams as RequestParameters,
} from "../http-clients/http-client";
import type { OperationResult } from "../types/data-contracts";

export type DiscordGatewayState =
  | "Disconnected"
  | "Connecting"
  | "Connected"
  | "Reconnecting"
  | "Faulted";

export type DiscordHealthCheckState =
  | "Disabled"
  | "ConfigError"
  | "Idle"
  | "Checking"
  | "Succeeded"
  | "Failed";

export interface DiscordTtsRelayStatus {
  isVoiceRoutingEnabled: boolean;
  gatewayConnected: boolean;
  lavalinkConnected: boolean;
  ttsHubConnected: boolean;
  targetUserInChannel: boolean;
  botInChannel: boolean;
  lastError?: string | null;
}

export interface DiscordStatusResponse {
  isConnected: boolean;
  ttsRelay: DiscordTtsRelayStatus;
  state: DiscordGatewayState;
  lastConnectedAtUtc?: string | null;
  lastDisconnectedAtUtc?: string | null;
  disconnectReason?: string | null;
  lastError?: string | null;
  lastHeartbeatAtUtc?: string | null;
  lastHeartbeatLatencyMs?: number | null;
  reconnectAttempts: number;
  nextReconnectAtUtc?: string | null;
  healthCheckConfigured: boolean;
  healthCheckChannelId?: string | null;
  healthCheckState: DiscordHealthCheckState;
  healthCheckLastRunAtUtc?: string | null;
  healthCheckLastSuccessAtUtc?: string | null;
  healthCheckLastLatencyMs?: number | null;
  healthCheckNextRunAtUtc?: string | null;
  healthCheckConsecutiveFailures: number;
  healthCheckLastError?: string | null;
}

export interface DiscordHealthCheckStatusDto {
  configured: boolean;
  channelId?: string | null;
  state: DiscordHealthCheckState;
  lastRunAtUtc?: string | null;
  lastSuccessAtUtc?: string | null;
  lastLatencyMs?: number | null;
  nextRunAtUtc?: string | null;
  consecutiveFailures: number;
  lastError?: string | null;
}

export interface DiscordHealthCheckRunResponse {
  success: boolean;
  latencyMs?: number | null;
  error?: string | null;
  status: DiscordHealthCheckStatusDto;
}

export interface DiscordHealthCheckChannelRequest {
  /** Строка с ID или `null` для очистки техканала. */
  channelId: string | null;
}

/**
 * Ручная проверка на сервере ждёт эхо до 30 с плюс запас на дорогу, ручной
 * реконнект — до 30 с. Клиентский таймаут чуть больше, чтобы запрос не висел
 * вечно при зависшем сервисе и кнопка гарантированно вернулась в рабочее
 * состояние.
 */
export const DISCORD_HEALTH_CHECK_RUN_TIMEOUT_MS = 40_000;
export const DISCORD_RECONNECT_TIMEOUT_MS = 35_000;

export class DiscordApi extends HttpClient<unknown> {
  discordStatus = (parameters: RequestParameters = {}) =>
    this.request<OperationResult<DiscordStatusResponse>, unknown>({
      path: `/api/Discord/status`,
      method: "GET",
      format: "json",
      ...parameters,
    });

  discordHealthCheckChannelSave = (
    data: DiscordHealthCheckChannelRequest,
    parameters: RequestParameters = {}
  ) =>
    this.request<OperationResult<DiscordHealthCheckStatusDto>, unknown>({
      path: `/api/Discord/health-check/channel`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...parameters,
    });

  discordHealthCheckRun = (parameters: RequestParameters = {}) =>
    this.request<OperationResult<DiscordHealthCheckRunResponse>, unknown>({
      path: `/api/Discord/health-check/run`,
      method: "POST",
      format: "json",
      timeout: DISCORD_HEALTH_CHECK_RUN_TIMEOUT_MS,
      ...parameters,
    });

  discordReconnect = (parameters: RequestParameters = {}) =>
    this.request<OperationResult<DiscordStatusResponse>, unknown>({
      path: `/api/Discord/reconnect`,
      method: "POST",
      format: "json",
      timeout: DISCORD_RECONNECT_TIMEOUT_MS,
      ...parameters,
    });
}
