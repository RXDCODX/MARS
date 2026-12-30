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
  TwitchConsoleChannelRequest,
  TwitchConsoleIdentity,
  TwitchConsoleSendRequest,
  TwitchInboxEntry,
} from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class TwitchConsole<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags TwitchConsole
   * @name TwitchConsoleIdentityList
   * @request GET:/api/TwitchConsole/identity
   * @response `200` `OperationResult<TwitchConsoleIdentity>` OK
   */
  twitchConsoleIdentityList = (params: RequestParams = {}) =>
    this.request<OperationResult<TwitchConsoleIdentity>, any>({
      path: `/api/TwitchConsole/identity`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags TwitchConsole
   * @name TwitchConsoleInboxList
   * @request GET:/api/TwitchConsole/inbox
   * @response `200` `(TwitchInboxEntry)[]` OK
   */
  twitchConsoleInboxList = (
    query?: {
      channel: string;
    },
    params: RequestParams = {}
  ) =>
    this.request<TwitchInboxEntry[], any>({
      path: `/api/TwitchConsole/inbox`,
      method: "GET",
      query: query,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags TwitchConsole
   * @name TwitchConsoleChannelJoinCreate
   * @request POST:/api/TwitchConsole/channel/join
   * @response `200` `OperationResult<string>` OK
   */
  twitchConsoleChannelJoinCreate = (
    data: TwitchConsoleChannelRequest,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<string>, any>({
      path: `/api/TwitchConsole/channel/join`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags TwitchConsole
   * @name TwitchConsoleChatSendCreate
   * @request POST:/api/TwitchConsole/chat/send
   * @response `200` `OperationResult<string>` OK
   */
  twitchConsoleChatSendCreate = (
    data: TwitchConsoleSendRequest,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<string>, any>({
      path: `/api/TwitchConsole/chat/send`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
}
