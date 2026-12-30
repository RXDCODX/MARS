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
  DiscordHealthCheckChannelRequest,
  DiscordHealthCheckRunResponse,
  DiscordHealthCheckStatusDto,
  DiscordStatusResponse,
  OperationResult,
} from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class Discord<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags Discord
   * @name DiscordStatusList
   * @request GET:/api/Discord/status
   * @response `200` `OperationResult<DiscordStatusResponse>` OK
   */
  discordStatusList = (params: RequestParams = {}) =>
    this.request<OperationResult<DiscordStatusResponse>, any>({
      path: `/api/Discord/status`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags Discord
   * @name DiscordSendCreate
   * @request POST:/api/Discord/send
   * @response `200` `OperationResult` OK
   */
  discordSendCreate = (
    query?: {
      /** @format int64 */
      channelId: number;
      message: string;
    },
    params: RequestParams = {}
  ) =>
    this.request<OperationResult, any>({
      path: `/api/Discord/send`,
      method: "POST",
      query: query,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags Discord
   * @name DiscordHealthCheckChannelCreate
   * @request POST:/api/Discord/health-check/channel
   * @response `200` `OperationResult<DiscordHealthCheckStatusDto>` OK
   */
  discordHealthCheckChannelCreate = (
    data: DiscordHealthCheckChannelRequest,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<DiscordHealthCheckStatusDto>, any>({
      path: `/api/Discord/health-check/channel`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags Discord
   * @name DiscordHealthCheckRunCreate
   * @request POST:/api/Discord/health-check/run
   * @response `200` `OperationResult<DiscordHealthCheckRunResponse>` OK
   */
  discordHealthCheckRunCreate = (params: RequestParams = {}) =>
    this.request<OperationResult<DiscordHealthCheckRunResponse>, any>({
      path: `/api/Discord/health-check/run`,
      method: "POST",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags Discord
   * @name DiscordReconnectCreate
   * @request POST:/api/Discord/reconnect
   * @response `200` `OperationResult<DiscordStatusResponse>` OK
   */
  discordReconnectCreate = (params: RequestParams = {}) =>
    this.request<OperationResult<DiscordStatusResponse>, any>({
      path: `/api/Discord/reconnect`,
      method: "POST",
      format: "json",
      ...params,
    });
}
