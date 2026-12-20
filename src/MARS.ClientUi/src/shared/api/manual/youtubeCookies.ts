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

export interface MediaCookieEnvelope<T> extends OperationResult<T> {
  statusCode?: number;
}

export interface MediaCookieRequestParameters {
  signal?: AbortSignal;
}

/** Предел размера файла cookies на сервере; проверяем до отправки. */
export const MAX_COOKIE_FILE_BYTES = 256 * 1024;

function describeAxiosFailure(error: unknown): Error {
  if (typeof error === "object" && error !== null) {
    const response = (
      error as { response?: { data?: unknown; status?: number } }
    ).response;
    const data = response?.data;

    if (typeof data === "object" && data !== null) {
      const problem = data as Record<string, unknown>;

      for (const key of ["detail", "title", "errorMessage", "message"]) {
        const value = problem[key];

        if (typeof value === "string" && value.trim().length > 0) {
          return new Error(value);
        }
      }
    }

    if (response?.status) {
      return new Error(`Сервис ответил ошибкой HTTP ${response.status}.`);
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
}
