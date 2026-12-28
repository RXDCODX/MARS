/* eslint-disable unicorn/filename-case -- имя файла задано контрактом фичи */
/**
 * API голосовых клипов Twitch.
 *
 * Контракт `/api/Twitch/voice-clips` уже описан backend-ом, но не попал в
 * OpenAPI-документы, поэтому типы и клиент живут здесь. Ответы — обычные DTO
 * без конверта `OperationResult`; ошибки приходят как HTTP 400/409/500 с
 * `{ error, message?, cooldownRemainingSeconds? }`. Клиент использует общий
 * `HttpClient`, чтобы сохранить базовый URL Gateway и заголовок сервисного
 * ключа.
 */

import type { AxiosRequestConfig } from "axios";

import { HttpClient } from "../http-clients/http-client";

export type VoiceClipLanguage = "ru" | "en";
export type VoiceClipSource = "auto" | "manual";
export type VoiceClipStatus = "creating" | "ready" | "failed";

export interface VoiceClipSettingsDto {
  phrases: string[];
  language: VoiceClipLanguage;
  cooldownSeconds: number;
  sensitivity: number;
  lastAutoTriggeredAtUtc: string | null;
  cooldownRemainingSeconds: number;
  notifyTwitchChat: boolean;
  notifyTelegram: boolean;
  twitchNotificationTemplate: string;
  telegramNotificationTemplate: string;
}

export interface UpdateVoiceClipSettingsRequest {
  phrases: string[];
  language: VoiceClipLanguage;
  cooldownSeconds: number;
  sensitivity: number;
  notifyTwitchChat: boolean;
  notifyTelegram: boolean;
  twitchNotificationTemplate: string;
  telegramNotificationTemplate: string;
}

export interface TestVoiceClipNotificationRequest {
  notifyTwitchChat: boolean;
  notifyTelegram: boolean;
  twitchNotificationTemplate: string;
  telegramNotificationTemplate: string;
}

export interface VoiceClipNotificationTestResultDto {
  channel: string;
  success: boolean;
  message: string;
}

export interface VoiceClipNotificationTestResponse {
  results: VoiceClipNotificationTestResultDto[];
}

export interface VoiceClipHistoryEntryDto {
  id: string;
  createdAtUtc: string;
  phrase: string;
  source: VoiceClipSource | string;
  status: VoiceClipStatus | string;
  twitchClipId: string | null;
  editUrl: string | null;
  clipUrl: string | null;
  error: string | null;
}

export interface TriggerVoiceClipRequest {
  phrase: string;
  source: VoiceClipSource;
}

export interface VoiceClipTriggerResponse {
  entry: VoiceClipHistoryEntryDto;
  cooldownRemainingSeconds: number;
}

export interface VoiceClipsRequestOptions {
  signal?: AbortSignal;
}

export interface VoiceClipsApiErrorBody {
  error?: string;
  message?: string;
  cooldownRemainingSeconds?: number;
}

/** HTTP-ошибка API голосовых клипов с сохранёнными статусом и телом. */
export class VoiceClipsApiError extends Error {
  readonly status: number | undefined;
  readonly body: unknown;

  constructor(message: string, status: number | undefined, body: unknown) {
    super(message);
    this.name = "VoiceClipsApiError";
    this.status = status;
    this.body = body;
  }

  get cooldownRemainingSeconds(): number | undefined {
    if (typeof this.body !== "object" || this.body === null) {
      return undefined;
    }

    const value = (this.body as VoiceClipsApiErrorBody)
      .cooldownRemainingSeconds;

    return typeof value === "number" && Number.isFinite(value)
      ? Math.max(0, value)
      : undefined;
  }

  get isCooldown(): boolean {
    return this.status === 409;
  }
}

export function isVoiceClipsCooldownError(
  error: unknown
): error is VoiceClipsApiError {
  return error instanceof VoiceClipsApiError && error.isCooldown;
}

export function isVoiceClipSettingsDto(
  value: unknown
): value is VoiceClipSettingsDto {
  if (typeof value !== "object" || value === null) return false;

  const candidate = value as Record<string, unknown>;

  return (
    Array.isArray(candidate.phrases) &&
    candidate.phrases.every(phrase => typeof phrase === "string") &&
    (candidate.language === "ru" || candidate.language === "en") &&
    typeof candidate.cooldownSeconds === "number" &&
    Number.isFinite(candidate.cooldownSeconds) &&
    typeof candidate.sensitivity === "number" &&
    Number.isFinite(candidate.sensitivity) &&
    typeof candidate.cooldownRemainingSeconds === "number" &&
    Number.isFinite(candidate.cooldownRemainingSeconds) &&
    (candidate.lastAutoTriggeredAtUtc === null ||
      typeof candidate.lastAutoTriggeredAtUtc === "string") &&
    typeof candidate.notifyTwitchChat === "boolean" &&
    typeof candidate.notifyTelegram === "boolean" &&
    typeof candidate.twitchNotificationTemplate === "string" &&
    typeof candidate.telegramNotificationTemplate === "string"
  );
}

export function isVoiceClipNotificationTestResultDto(
  value: unknown
): value is VoiceClipNotificationTestResultDto {
  if (typeof value !== "object" || value === null) return false;

  const candidate = value as Record<string, unknown>;

  return (
    typeof candidate.channel === "string" &&
    typeof candidate.success === "boolean" &&
    typeof candidate.message === "string"
  );
}

export function isVoiceClipNotificationTestResponse(
  value: unknown
): value is VoiceClipNotificationTestResponse {
  if (typeof value !== "object" || value === null) return false;

  const candidate = value as Record<string, unknown>;

  return (
    Array.isArray(candidate.results) &&
    candidate.results.every(isVoiceClipNotificationTestResultDto)
  );
}

function isNullableString(value: unknown): value is string | null {
  return value === null || typeof value === "string";
}

export function isVoiceClipHistoryEntryDto(
  value: unknown
): value is VoiceClipHistoryEntryDto {
  if (typeof value !== "object" || value === null) return false;

  const candidate = value as Record<string, unknown>;

  return (
    typeof candidate.id === "string" &&
    typeof candidate.createdAtUtc === "string" &&
    typeof candidate.phrase === "string" &&
    typeof candidate.source === "string" &&
    typeof candidate.status === "string" &&
    isNullableString(candidate.twitchClipId) &&
    isNullableString(candidate.editUrl) &&
    isNullableString(candidate.clipUrl) &&
    isNullableString(candidate.error)
  );
}

export function isVoiceClipTriggerResponse(
  value: unknown
): value is VoiceClipTriggerResponse {
  if (typeof value !== "object" || value === null) return false;

  const candidate = value as Record<string, unknown>;

  return (
    isVoiceClipHistoryEntryDto(candidate.entry) &&
    typeof candidate.cooldownRemainingSeconds === "number" &&
    Number.isFinite(candidate.cooldownRemainingSeconds)
  );
}

function messageFromBody(body: unknown): string | undefined {
  if (typeof body !== "object" || body === null) {
    return undefined;
  }

  const candidate = body as Record<string, unknown>;

  for (const key of ["message", "error", "detail", "title"]) {
    const value = candidate[key];

    if (typeof value === "string" && value.trim().length > 0) {
      return key === "error" && value === "cooldown"
        ? "Кулдаун ещё не истёк."
        : value;
    }
  }

  return undefined;
}

function describeAxiosFailure(error: unknown): VoiceClipsApiError {
  if (error instanceof VoiceClipsApiError) {
    return error;
  }

  if (typeof error === "object" && error !== null) {
    const response = (
      error as { response?: { status?: number; data?: unknown } }
    ).response;

    if (response?.status) {
      const body = response.data;
      const message =
        messageFromBody(body) ??
        `Сервис голосовых клипов ответил ошибкой HTTP ${response.status}.`;

      return new VoiceClipsApiError(message, response.status, body);
    }

    if (error instanceof Error && error.message.length > 0) {
      return new VoiceClipsApiError(error.message, undefined, undefined);
    }
  }

  return new VoiceClipsApiError(
    "Не удалось выполнить запрос к сервису голосовых клипов.",
    undefined,
    undefined
  );
}

const BASE_PATH = "/api/Twitch/voice-clips";
const JSON_HEADERS = {
  Accept: "application/json",
  "Content-Type": "application/json",
};

export class VoiceClipsApi extends HttpClient<unknown> {
  private requestJson = async <T>(config: AxiosRequestConfig): Promise<T> => {
    try {
      const response = await this.instance.request<T>(config);

      return response.data;
    } catch (error) {
      throw describeAxiosFailure(error);
    }
  };

  private requestSettings = async (
    config: AxiosRequestConfig
  ): Promise<VoiceClipSettingsDto> => {
    const data = await this.requestJson<unknown>(config);
    if (!isVoiceClipSettingsDto(data)) {
      throw new VoiceClipsApiError(
        "Сервис вернул некорректные настройки голосовых клипов.",
        undefined,
        data
      );
    }

    return data;
  };

  private requestHistoryEntry = async (
    config: AxiosRequestConfig
  ): Promise<VoiceClipHistoryEntryDto> => {
    const data = await this.requestJson<unknown>(config);
    if (!isVoiceClipHistoryEntryDto(data)) {
      throw new VoiceClipsApiError(
        "Сервис вернул некорректную запись истории голосовых клипов.",
        undefined,
        data
      );
    }

    return data;
  };

  getSettings = (options: VoiceClipsRequestOptions = {}) =>
    this.requestSettings({
      url: `${BASE_PATH}/settings`,
      method: "GET",
      signal: options.signal,
      headers: { Accept: "application/json" },
    });

  updateSettings = (
    request: UpdateVoiceClipSettingsRequest,
    options: VoiceClipsRequestOptions = {}
  ) =>
    this.requestSettings({
      url: `${BASE_PATH}/settings`,
      method: "PUT",
      data: request,
      signal: options.signal,
      headers: JSON_HEADERS,
    });

  trigger = async (
    request: TriggerVoiceClipRequest,
    options: VoiceClipsRequestOptions = {}
  ): Promise<VoiceClipTriggerResponse> => {
    const data = await this.requestJson<unknown>({
      url: `${BASE_PATH}/trigger`,
      method: "POST",
      data: request,
      signal: options.signal,
      headers: JSON_HEADERS,
    });
    if (!isVoiceClipTriggerResponse(data)) {
      throw new VoiceClipsApiError(
        "Сервис вернул некорректный ответ на создание голосового клипа.",
        undefined,
        data
      );
    }

    return data;
  };

  testNotification = async (
    request: TestVoiceClipNotificationRequest,
    options: VoiceClipsRequestOptions = {}
  ): Promise<VoiceClipNotificationTestResponse> => {
    const data = await this.requestJson<unknown>({
      url: `${BASE_PATH}/notifications/test`,
      method: "POST",
      data: request,
      signal: options.signal,
      headers: JSON_HEADERS,
    });
    if (!isVoiceClipNotificationTestResponse(data)) {
      throw new VoiceClipsApiError(
        "Сервис вернул некорректный ответ на тестовое уведомление.",
        undefined,
        data
      );
    }

    return data;
  };

  resetCooldown = (options: VoiceClipsRequestOptions = {}) =>
    this.requestSettings({
      url: `${BASE_PATH}/cooldown/reset`,
      method: "POST",
      signal: options.signal,
      headers: { Accept: "application/json" },
    });

  getHistory = async (
    limit = 50,
    options: VoiceClipsRequestOptions = {}
  ): Promise<VoiceClipHistoryEntryDto[]> => {
    const data = await this.requestJson<unknown>({
      url: `${BASE_PATH}/history`,
      method: "GET",
      params: { limit },
      signal: options.signal,
      headers: { Accept: "application/json" },
    });
    if (!Array.isArray(data) || !data.every(isVoiceClipHistoryEntryDto)) {
      throw new VoiceClipsApiError(
        "Сервис вернул некорректную историю голосовых клипов.",
        undefined,
        data
      );
    }

    return data;
  };

  getHistoryEntry = (id: string, options: VoiceClipsRequestOptions = {}) =>
    this.requestHistoryEntry({
      url: `${BASE_PATH}/history/${encodeURIComponent(id)}`,
      method: "GET",
      signal: options.signal,
      headers: { Accept: "application/json" },
    });
}
