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

import type {
  OperationResult,
  TelegramAlertResult,
  TelegramAlertWebhookRequest,
} from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class TelegramAlert<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags TelegramAlert
   * @name InternalTelegramAlertsCreate
   * @request POST:/api/internal/telegram/alerts
   * @response `200` `OperationResult<TelegramAlertResult>` OK
   */
  internalTelegramAlertsCreate = (
    data: TelegramAlertWebhookRequest,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<TelegramAlertResult>, any>({
      path: `/api/internal/telegram/alerts`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
}
