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
  ChannelRewardDefinition,
  ChannelRewardRecord,
  OperationResult,
  RewardSyncResult,
  UpdateCustomRewardDto,
} from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class ChannelRewardsManager<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags ChannelRewardsManager
   * @name ChannelRewardsManagerList
   * @request GET:/api/ChannelRewardsManager
   * @response `200` `OperationResult<ChannelRewardRecord[]>` OK
   */
  channelRewardsManagerList = (params: RequestParams = {}) =>
    this.request<OperationResult<ChannelRewardRecord[]>, any>({
      path: `/api/ChannelRewardsManager`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags ChannelRewardsManager
   * @name ChannelRewardsManagerLocalList
   * @request GET:/api/ChannelRewardsManager/local
   * @response `200` `OperationResult<ChannelRewardRecord[]>` OK
   */
  channelRewardsManagerLocalList = (params: RequestParams = {}) =>
    this.request<OperationResult<ChannelRewardRecord[]>, any>({
      path: `/api/ChannelRewardsManager/local`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags ChannelRewardsManager
   * @name ChannelRewardsManagerLocalCreate
   * @request POST:/api/ChannelRewardsManager/local
   * @response `200` `OperationResult<ChannelRewardRecord>` OK
   */
  channelRewardsManagerLocalCreate = (
    data: ChannelRewardDefinition,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<ChannelRewardRecord>, any>({
      path: `/api/ChannelRewardsManager/local`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags ChannelRewardsManager
   * @name ChannelRewardsManagerLocalDetail
   * @request GET:/api/ChannelRewardsManager/local/{localId}
   * @response `200` `OperationResult<ChannelRewardRecord>` OK
   */
  channelRewardsManagerLocalDetail = (
    localId: string,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<ChannelRewardRecord>, any>({
      path: `/api/ChannelRewardsManager/local/${localId}`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags ChannelRewardsManager
   * @name ChannelRewardsManagerLocalUpdate
   * @request PUT:/api/ChannelRewardsManager/local/{localId}
   * @response `200` `OperationResult` OK
   */
  channelRewardsManagerLocalUpdate = (
    localId: string,
    data: UpdateCustomRewardDto,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult, any>({
      path: `/api/ChannelRewardsManager/local/${localId}`,
      method: "PUT",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags ChannelRewardsManager
   * @name ChannelRewardsManagerLocalDelete
   * @request DELETE:/api/ChannelRewardsManager/local/{localId}
   * @response `200` `OperationResult` OK
   */
  channelRewardsManagerLocalDelete = (
    localId: string,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult, any>({
      path: `/api/ChannelRewardsManager/local/${localId}`,
      method: "DELETE",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags ChannelRewardsManager
   * @name ChannelRewardsManagerDetail
   * @request GET:/api/ChannelRewardsManager/{rewardId}
   * @response `200` `OperationResult<ChannelRewardRecord>` OK
   */
  channelRewardsManagerDetail = (
    rewardId: string,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<ChannelRewardRecord>, any>({
      path: `/api/ChannelRewardsManager/${rewardId}`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags ChannelRewardsManager
   * @name ChannelRewardsManagerSyncCreate
   * @request POST:/api/ChannelRewardsManager/sync
   * @response `200` `OperationResult<RewardSyncResult>` OK
   */
  channelRewardsManagerSyncCreate = (
    query?: {
      /** @default false */
      forceDelete: boolean;
    },
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<RewardSyncResult>, any>({
      path: `/api/ChannelRewardsManager/sync`,
      method: "POST",
      query: query,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags ChannelRewardsManager
   * @name ChannelRewardsManagerLocalSyncCreate
   * @request POST:/api/ChannelRewardsManager/local/{localId}/sync
   * @response `200` `OperationResult<RewardSyncResult>` OK
   */
  channelRewardsManagerLocalSyncCreate = (
    localId: string,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<RewardSyncResult>, any>({
      path: `/api/ChannelRewardsManager/local/${localId}/sync`,
      method: "POST",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags ChannelRewardsManager
   * @name ChannelRewardsManagerSyncServicesCreate
   * @request POST:/api/ChannelRewardsManager/sync-services
   * @response `200` `OperationResult<number>` OK
   */
  channelRewardsManagerSyncServicesCreate = (params: RequestParams = {}) =>
    this.request<OperationResult<number>, any>({
      path: `/api/ChannelRewardsManager/sync-services`,
      method: "POST",
      format: "json",
      ...params,
    });
}
