/**
 * Управляемые cookies YouTube и Яндекс.Музыки.
 *
 * Эндпоинты `/api/YouTube/cookies` пока не попали в OpenAPI-документы, поэтому
 * типы и клиент живут здесь. Ответ — общий конверт `OperationResult`, но
 * бизнес-отказ приходит как HTTP 200 с `success: false` и подробностями в
 * `result` (outcome, message, status). Поэтому клиент возвращает конверт как
 * есть, а не разворачивает его через общий `HttpClient.request`, который
 * превращает `success: false` в исключение и теряет `result`.
 */

import type { AxiosRequestConfig } from "axios";

import { HttpClient } from "../http-clients/http-client";
import type { OperationResult } from "../types/data-contracts";

export type MediaCookieProvider = "youtube" | "yandex-music";

export type MediaCookieSource =
  | "managed"
  | "environment"
  | "none"
  | "unavailable";

export type MediaCookieVerificationStatus =
  | "never"
  | "verified"
  | "rejected"
  | "unavailable";

export type MediaCookieOperationOutcome =
  | "saved"
  | "invalid"
  | "rejected"
  | "verification-unavailable"
  | "storage-unavailable"
  | "deleted"
  | "conflict"
  | "verified"
  | "not-configured"
  | "unavailable";

export interface MediaCookieProviderStatusDto {
  provider: string;
  configured: boolean;
  active: boolean;
  source: MediaCookieSource | string;
  updatedAt?: string | null;
  verifiedAt?: string | null;
  verificationStatus: MediaCookieVerificationStatus | string;
  verificationMessage?: string | null;
  cookieCount: number;
  probeTargetCount: number;
  domains: string[];
  revision: number;
  environmentFallbackConfigured: boolean;
}

export interface MediaCookiesStatusDto {
  providers: MediaCookieProviderStatusDto[];
  databaseAvailable: boolean;
  databaseMessage?: string | null;
}

export interface MediaCookieOperationResultDto {
  succeeded: boolean;
  outcome: MediaCookieOperationOutcome | string;
  message: string;
  status: MediaCookiesStatusDto;
}

export type MediaCookieHealthVerdict =
  | "ok"
  | "attention"
  | "rejected"
  | "verification_unavailable"
  | "unavailable"
  | "not_configured"
  | "environment_fallback"
  | "capabilities-missing";

export interface MediaCookieHealthClientLogDto {
  occurredAtUtc: string;
  level: string;
  action: string;
  message: string;
}

export interface MediaCookieHealthCapabilityDto {
  key: string;
  available: boolean;
}

export interface MediaCookieHealthUserscriptDto {
  lastSeenAtUtc?: string | null;
  lastSeenKind?: string | null;
  isOnline: boolean;
  loaderVersion?: string | null;
  latestLoaderVersion: string;
  loaderOutdated: boolean;
  scriptRevision?: number | null;
  activeScriptRevision?: number | null;
  capabilities?: MediaCookieHealthCapabilityDto[] | null;
  syncRequestPending?: boolean | null;
  pingPending?: boolean | null;
  lastClientLog?: MediaCookieHealthClientLogDto | null;
}

export interface MediaCookieHealthBackendDto {
  configured: boolean;
  active: boolean;
  source: string;
  environmentFallbackConfigured: boolean;
  cookieCount: number;
  domains: string[];
  revision: number;
  updatedAtUtc?: string | null;
  verifiedAtUtc?: string | null;
  verificationStatus: string;
  verificationMessage?: string | null;
}

export interface MediaCookieHealthLastSyncDto {
  occurredAtUtc: string;
  outcome: string;
  message: string;
  cookieCount?: number | null;
  domains: string[];
  revision?: number | null;
  matchesStoredJar?: boolean | null;
}

export interface MediaCookieHealthFailedTargetDto {
  label: string;
  safeUrl?: string | null;
}

export interface MediaCookieHealthProbeDto {
  probedAtUtc?: string | null;
  source?: string | null;
  scope?: string | null;
  outcome?: string | null;
  stage?: string | null;
  failedTarget?: MediaCookieHealthFailedTargetDto | null;
  message?: string | null;
}

export interface MediaCookieHealthTrackDto {
  label: string;
  safeUrl?: string | null;
  failureCount: number;
  firstFailedAtUtc: string;
  lastFailedAtUtc: string;
  lastCheckedAtUtc?: string | null;
  lastOutcome?: string | null;
  lastError?: string | null;
}

export interface MediaCookieHealthTracksDto {
  totalCount: number;
  items: MediaCookieHealthTrackDto[];
}

export interface MediaCookieProviderHealthDto {
  provider: string;
  verdict: MediaCookieHealthVerdict | string;
  summary: string;
  actionHint?: string | null;
  userscript: MediaCookieHealthUserscriptDto;
  backend: MediaCookieHealthBackendDto;
  lastSync?: MediaCookieHealthLastSyncDto | null;
  probe: MediaCookieHealthProbeDto;
  tracks: MediaCookieHealthTracksDto;
}

export interface MediaCookiesHealthDto {
  providers: MediaCookieProviderHealthDto[];
  databaseAvailable: boolean;
  databaseMessage?: string | null;
}

export interface MediaCookieEnvelope<T> extends OperationResult<T> {
  statusCode?: number;
}

export interface CookieUserscriptDocumentDto {
  revision: number;
  content: string;
  isBuiltin: boolean;
  isPinned: boolean;
  updatedAtUtc?: string | null;
  sizeBytes: number;
}

export interface CookieUserscriptRevisionDto {
  revision: number;
  isPinned: boolean;
  isActive: boolean;
  sizeBytes: number;
  createdAtUtc: string;
}

export interface CookieEventDto {
  id: number;
  occurredAtUtc: string;
  provider?: string | null;
  source: string;
  action: string;
  outcome: string;
  level: "info" | "warning" | "error" | string;
  message: string;
  durationMs?: number | null;
  revision?: number | null;
}

export interface CookieLogsQuery {
  provider?: string;
  source?: string;
  limit?: number;
  signal?: AbortSignal;
}

export interface MediaCookieRequestParameters {
  signal?: AbortSignal;
}

/** Предел размера файла cookies на сервере; проверяем до отправки. */
export const MAX_COOKIE_FILE_BYTES = 256 * 1024;

/** HTTP-ошибка API cookies с сохранённым статусом для различения 401/403. */
export class MediaCookiesHttpError extends Error {
  readonly status: number;

  constructor(message: string, status: number) {
    super(message);
    this.name = "MediaCookiesHttpError";
    this.status = status;
  }
}

/** Запрос отклонён из-за отсутствующего или неверного ключа доступа. */
export function isMediaCookiesAuthError(error: unknown): boolean {
  return (
    error instanceof MediaCookiesHttpError &&
    (error.status === 401 || error.status === 403)
  );
}

function authErrorMessage(status: number): string {
  return status === 401
    ? "Сервис требует ключ доступа (HTTP 401). Укажите X-Api-Key в шапке и повторите."
    : "Сервис отклонил ключ доступа (HTTP 403). Проверьте X-Api-Key в шапке и повторите.";
}

function describeAxiosFailure(error: unknown): Error {
  if (typeof error === "object" && error !== null) {
    const response = (
      error as { response?: { data?: unknown; status?: number } }
    ).response;
    const data = response?.data;
    const status = response?.status;

    if (status === 401 || status === 403) {
      return new MediaCookiesHttpError(authErrorMessage(status), status);
    }

    if (typeof data === "object" && data !== null) {
      const problem = data as Record<string, unknown>;

      for (const key of ["detail", "title", "errorMessage", "message"]) {
        const value = problem[key];

        if (typeof value === "string" && value.trim().length > 0) {
          return status
            ? new MediaCookiesHttpError(value, status)
            : new Error(value);
        }
      }
    }

    if (status) {
      return new MediaCookiesHttpError(
        `Сервис ответил ошибкой HTTP ${status}.`,
        status
      );
    }
  }

  return error instanceof Error
    ? error
    : new Error("Не удалось выполнить запрос к сервису cookies.");
}

/**
 * HTTP-клиент управления cookies. Использует общий axios-инстанс `HttpClient`
 * с перехватчиком сервисного ключа, но не оборачивает ответ в `request`,
 * чтобы сохранить `result` бизнес-отказа.
 */
export class YouTubeCookiesApi extends HttpClient<unknown> {
  private requestEnvelope = async <T>(
    config: AxiosRequestConfig
  ): Promise<MediaCookieEnvelope<T>> => {
    try {
      const response =
        await this.instance.request<MediaCookieEnvelope<T>>(config);
      const body = response.data;

      if (
        typeof body !== "object" ||
        body === null ||
        typeof (body as { success?: unknown }).success !== "boolean"
      ) {
        throw new Error("Сервис вернул некорректный ответ.");
      }

      return body;
    } catch (error) {
      throw describeAxiosFailure(error);
    }
  };

  getStatus = (parameters: MediaCookieRequestParameters = {}) =>
    this.requestEnvelope<MediaCookiesStatusDto>({
      url: "/api/YouTube/cookies",
      method: "GET",
      signal: parameters.signal,
      headers: { Accept: "application/json" },
    });

  getHealth = (parameters: MediaCookieRequestParameters = {}) =>
    this.requestEnvelope<MediaCookiesHealthDto>({
      url: "/api/YouTube/cookies/health",
      method: "GET",
      signal: parameters.signal,
      headers: { Accept: "application/json" },
    });

  upload = (
    provider: MediaCookieProvider,
    file: File,
    parameters: MediaCookieRequestParameters = {}
  ) => {
    const body = new FormData();
    body.append("file", file);

    return this.requestEnvelope<MediaCookieOperationResultDto>({
      url: `/api/YouTube/cookies/${provider}`,
      method: "PUT",
      data: body,
      signal: parameters.signal,
    });
  };

  remove = (
    provider: MediaCookieProvider,
    parameters: MediaCookieRequestParameters = {}
  ) =>
    this.requestEnvelope<MediaCookieOperationResultDto>({
      url: `/api/YouTube/cookies/${provider}`,
      method: "DELETE",
      signal: parameters.signal,
      headers: { Accept: "application/json" },
    });

  verify = (
    provider: MediaCookieProvider,
    parameters: MediaCookieRequestParameters = {}
  ) =>
    this.requestEnvelope<MediaCookieOperationResultDto>({
      url: `/api/YouTube/cookies/${provider}/verify`,
      method: "POST",
      signal: parameters.signal,
      headers: { Accept: "application/json" },
    });

  requestUserscriptSync = (
    provider: MediaCookieProvider,
    parameters: MediaCookieRequestParameters = {}
  ) =>
    this.requestEnvelope<undefined>({
      url: `/api/YouTube/cookies/${provider}/userscript/sync-request`,
      method: "POST",
      signal: parameters.signal,
      headers: { Accept: "application/json" },
    });

  pingUserscript = (
    provider: MediaCookieProvider,
    parameters: MediaCookieRequestParameters = {}
  ) =>
    this.requestEnvelope<undefined>({
      url: `/api/YouTube/cookies/${provider}/userscript/ping`,
      method: "POST",
      signal: parameters.signal,
      headers: { Accept: "application/json" },
    });

  getUserscript = (parameters: MediaCookieRequestParameters = {}) =>
    this.requestEnvelope<CookieUserscriptDocumentDto>({
      url: "/api/YouTube/cookies/userscript",
      method: "GET",
      signal: parameters.signal,
      headers: { Accept: "application/json" },
    });

  saveUserscript = (
    content: string,
    parameters: MediaCookieRequestParameters = {}
  ) =>
    this.requestEnvelope<CookieUserscriptDocumentDto>({
      url: "/api/YouTube/cookies/userscript",
      method: "PUT",
      data: { content },
      signal: parameters.signal,
      headers: { Accept: "application/json" },
    });

  resetUserscript = (parameters: MediaCookieRequestParameters = {}) =>
    this.requestEnvelope<CookieUserscriptDocumentDto>({
      url: "/api/YouTube/cookies/userscript/reset",
      method: "POST",
      signal: parameters.signal,
      headers: { Accept: "application/json" },
    });

  getUserscriptRevisions = (parameters: MediaCookieRequestParameters = {}) =>
    this.requestEnvelope<CookieUserscriptRevisionDto[]>({
      url: "/api/YouTube/cookies/userscript/revisions",
      method: "GET",
      signal: parameters.signal,
      headers: { Accept: "application/json" },
    });

  getUserscriptRevision = (
    revision: number,
    parameters: MediaCookieRequestParameters = {}
  ) =>
    this.requestEnvelope<CookieUserscriptDocumentDto>({
      url: `/api/YouTube/cookies/userscript/revisions/${revision}`,
      method: "GET",
      signal: parameters.signal,
      headers: { Accept: "application/json" },
    });

  restoreUserscriptRevision = (
    revision: number,
    parameters: MediaCookieRequestParameters = {}
  ) =>
    this.requestEnvelope<CookieUserscriptDocumentDto>({
      url: `/api/YouTube/cookies/userscript/revisions/${revision}/restore`,
      method: "POST",
      signal: parameters.signal,
      headers: { Accept: "application/json" },
    });

  setUserscriptRevisionPinned = (
    revision: number,
    isPinned: boolean,
    parameters: MediaCookieRequestParameters = {}
  ) =>
    this.requestEnvelope<CookieUserscriptRevisionDto>({
      url: `/api/YouTube/cookies/userscript/revisions/${revision}/pin`,
      method: "PUT",
      data: { pinned: isPinned },
      signal: parameters.signal,
      headers: { Accept: "application/json" },
    });

  getLogs = (query: CookieLogsQuery = {}) =>
    this.requestEnvelope<CookieEventDto[]>({
      url: "/api/YouTube/cookies/logs",
      method: "GET",
      params: {
        provider: query.provider || undefined,
        source: query.source || undefined,
        limit: query.limit ?? 200,
      },
      signal: query.signal,
      headers: { Accept: "application/json" },
    });

  getUserscriptLoader = async (
    parameters: MediaCookieRequestParameters = {}
  ): Promise<string> => {
    try {
      const response = await this.instance.request<string>({
        url: "/api/YouTube/cookies/userscript.user.js",
        method: "GET",
        responseType: "text",
        transformResponse: [data => data],
        signal: parameters.signal,
        headers: { Accept: "text/javascript, text/plain, */*" },
      });
      const text = response.data;

      if (typeof text !== "string" || text.trim().length === 0) {
        throw new Error("Сервис вернул пустой загрузчик userscript.");
      }

      return text;
    } catch (error) {
      throw describeAxiosFailure(error);
    }
  };
}
