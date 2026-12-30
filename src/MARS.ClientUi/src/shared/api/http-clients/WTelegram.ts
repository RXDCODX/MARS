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
  TelegramBotStatus,
  TelegramConsoleSendRequest,
  TelegramInboxEntry,
  VerificationCodeRequest,
} from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class WTelegram<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags WTelegram
   * @name WTelegramReloginCreate
   * @request POST:/api/WTelegram/relogin
   * @response `200` `WTelegramOperationResult` OK
   */
  wTelegramReloginCreate = (params: RequestParams = {}) =>
    this.request<WTelegramOperationResult, any>({
      path: `/api/WTelegram/relogin`,
      method: "POST",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags WTelegram
   * @name WTelegramStatusList
   * @request GET:/api/WTelegram/status
   * @response `200` `WTelegramOperationResult` OK
   */
  wTelegramStatusList = (params: RequestParams = {}) =>
    this.request<WTelegramOperationResult, any>({
      path: `/api/WTelegram/status`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags WTelegram
   * @name WTelegramVerificationCodeCreate
   * @request POST:/api/WTelegram/verification-code
   * @response `200` `WTelegramOperationResult` OK
   */
  wTelegramVerificationCodeCreate = (
    data: VerificationCodeRequest,
    params: RequestParams = {}
  ) =>
    this.request<WTelegramOperationResult, any>({
      path: `/api/WTelegram/verification-code`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags WTelegram
   * @name WTelegramInboxList
   * @request GET:/api/WTelegram/inbox
   * @response `200` `(TelegramInboxEntry)[]` OK
   */
  wTelegramInboxList = (params: RequestParams = {}) =>
    this.request<TelegramInboxEntry[], any>({
      path: `/api/WTelegram/inbox`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags WTelegram
   * @name WTelegramBotStatusList
   * @request GET:/api/WTelegram/bot-status
   * @response `200` `TelegramBotStatus` OK
   */
  wTelegramBotStatusList = (params: RequestParams = {}) =>
    this.request<TelegramBotStatus, any>({
      path: `/api/WTelegram/bot-status`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags WTelegram
   * @name WTelegramBotCheckCreate
   * @request POST:/api/WTelegram/bot-check
   * @response `200` `TelegramBotStatus` OK
   */
  wTelegramBotCheckCreate = (params: RequestParams = {}) =>
    this.request<TelegramBotStatus, any>({
      path: `/api/WTelegram/bot-check`,
      method: "POST",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags WTelegram
   * @name WTelegramSendMessageCreate
   * @request POST:/api/WTelegram/send-message
   * @response `200` `OperationResult<number>` OK
   */
  wTelegramSendMessageCreate = (
    data: TelegramConsoleSendRequest,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<number>, any>({
      path: `/api/WTelegram/send-message`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
}
