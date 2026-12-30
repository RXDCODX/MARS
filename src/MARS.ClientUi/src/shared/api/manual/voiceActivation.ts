/* eslint-disable unicorn/filename-case -- имя файла задано контрактом фичи */
/**
 * API голосовой активации медиа-алертов и приёма commit-транскриптов ASR.
 *
 * Контракт `/api/Alerts/voice-activation` и `/api/Alerts/speech/commits`
 * описан backend-ом и не попал в OpenAPI-документы, поэтому типы и клиент
 * живут здесь. Клиент использует общий `HttpClient`, чтобы сохранить базовый
 * URL Gateway и заголовок сервисного ключа.
 */

import type { AxiosRequestConfig } from "axios";

import { HttpClient } from "../http-clients/http-client";

export interface VoiceActivationSettingsDto {
  globalCooldownSeconds: number;
  perAlertCooldownSeconds: number;
  transcriptWindowWords: number;
  isPaused: boolean;
}

export interface UpdateVoiceActivationSettingsRequest {
  globalCooldownSeconds: number;
  perAlertCooldownSeconds: number;
  transcriptWindowWords: number;
}

export interface SetVoiceActivationPausedRequest {
  paused: boolean;
}

export interface SpeechCommitRequest {
  sessionId: string;
  text: string;
}

export interface VoiceActivationRequestOptions {
  signal?: AbortSignal;
}

export class VoiceActivationApiError extends Error {
  readonly status: number | undefined;
  readonly body: unknown;

  constructor(message: string, status: number | undefined, body: unknown) {
    super(message);
    this.name = "VoiceActivationApiError";
    this.status = status;
    this.body = body;
  }
}

export function isVoiceActivationSettingsDto(
  value: unknown
): value is VoiceActivationSettingsDto {
  if (typeof value !== "object" || value === null) return false;

  const candidate = value as Record<string, unknown>;

  return (
    typeof candidate.globalCooldownSeconds === "number" &&
    Number.isFinite(candidate.globalCooldownSeconds) &&
    typeof candidate.perAlertCooldownSeconds === "number" &&
    Number.isFinite(candidate.perAlertCooldownSeconds) &&
    typeof candidate.transcriptWindowWords === "number" &&
    Number.isFinite(candidate.transcriptWindowWords) &&
    typeof candidate.isPaused === "boolean"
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
      return value;
    }
  }

  return undefined;
}

function describeAxiosFailure(error: unknown): VoiceActivationApiError {
  if (error instanceof VoiceActivationApiError) {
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
        `Сервис голосовой активации ответил ошибкой HTTP ${response.status}.`;

      return new VoiceActivationApiError(message, response.status, body);
    }

    if (error instanceof Error && error.message.length > 0) {
      return new VoiceActivationApiError(error.message, undefined, undefined);
    }
  }

  return new VoiceActivationApiError(
    "Не удалось выполнить запрос к сервису голосовой активации.",
    undefined,
    undefined
  );
}

const SETTINGS_PATH = "/api/Alerts/voice-activation/settings";
const PAUSE_PATH = "/api/Alerts/voice-activation/pause";
const SPEECH_COMMITS_PATH = "/api/Alerts/speech/commits";
const JSON_HEADERS = {
  Accept: "application/json",
  "Content-Type": "application/json",
};

export class VoiceActivationApi extends HttpClient<unknown> {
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
  ): Promise<VoiceActivationSettingsDto> => {
    const data = await this.requestJson<unknown>(config);
    if (!isVoiceActivationSettingsDto(data)) {
      throw new VoiceActivationApiError(
        "Сервис вернул некорректные настройки голосовой активации.",
        undefined,
        data
      );
    }

    return data;
  };

  getSettings = (options: VoiceActivationRequestOptions = {}) =>
    this.requestSettings({
      url: SETTINGS_PATH,
      method: "GET",
      signal: options.signal,
      headers: { Accept: "application/json" },
    });

  updateSettings = (
    request: UpdateVoiceActivationSettingsRequest,
    options: VoiceActivationRequestOptions = {}
  ) =>
    this.requestSettings({
      url: SETTINGS_PATH,
      method: "PUT",
      data: request,
      signal: options.signal,
      headers: JSON_HEADERS,
    });

  setPaused = (
    request: SetVoiceActivationPausedRequest,
    options: VoiceActivationRequestOptions = {}
  ) =>
    this.requestSettings({
      url: PAUSE_PATH,
      method: "POST",
      data: request,
      signal: options.signal,
      headers: JSON_HEADERS,
    });

  postSpeechCommit = async (
    request: SpeechCommitRequest,
    options: VoiceActivationRequestOptions = {}
  ): Promise<void> => {
    await this.requestJson<unknown>({
      url: SPEECH_COMMITS_PATH,
      method: "POST",
      data: request,
      signal: options.signal,
      headers: JSON_HEADERS,
    });
  };
}
