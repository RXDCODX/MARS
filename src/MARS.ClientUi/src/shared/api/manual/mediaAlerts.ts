/* eslint-disable unicorn/filename-case -- имя файла задано контрактом фичи */
/**
 * Ручная отправка медиа-алерта в `/pyroalerts`.
 *
 * Контракт `POST /api/Alerts/media-alerts` не попал в OpenAPI-документы,
 * поэтому клиент живёт здесь. Тело — полный `ApiMediaInfo`; ответ — общий
 * конверт `OperationResult`, который `HttpClient` разворачивает сам, а
 * `success: false` превращает в исключение с текстом сервера.
 */

import {
  ContentType,
  HttpClient,
  type RequestParams as RequestParameters,
} from "../http-clients/http-client";
import type { ApiMediaInfo, OperationResult } from "../types/data-contracts";

export class MediaAlertsApi extends HttpClient<unknown> {
  sendMediaAlert = async (
    media: ApiMediaInfo,
    parameters: RequestParameters = {}
  ): Promise<void> => {
    await this.request<OperationResult, unknown>({
      path: "/api/Alerts/media-alerts",
      method: "POST",
      body: media,
      type: ContentType.Json,
      format: "json",
      ...parameters,
    });
  };
}
