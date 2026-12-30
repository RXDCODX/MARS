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
  DashboardActivityDto,
  DashboardActivityStatsResponse,
  DashboardEventDto,
  DashboardEventStatsResponse,
  DashboardMetricsHistoryResponse,
  DashboardOverviewResponse,
  OperationResult,
} from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class Dashboard<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags Dashboard
   * @name DashboardOverviewList
   * @request GET:/api/Dashboard/overview
   * @response `200` `OperationResult<DashboardOverviewResponse>` OK
   */
  dashboardOverviewList = (params: RequestParams = {}) =>
    this.request<OperationResult<DashboardOverviewResponse>, any>({
      path: `/api/Dashboard/overview`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags Dashboard
   * @name DashboardEventsList
   * @request GET:/api/Dashboard/events
   * @response `200` `OperationResult<DashboardEventDto[]>` OK
   */
  dashboardEventsList = (
    query?: {
      type: string;
      /**
       * @format int32
       * @default 50
       */
      limit: number;
    },
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<DashboardEventDto[]>, any>({
      path: `/api/Dashboard/events`,
      method: "GET",
      query: query,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags Dashboard
   * @name DashboardEventsCreate
   * @request POST:/api/Dashboard/events
   * @response `200` `OperationResult` OK
   */
  dashboardEventsCreate = (
    data: DashboardEventDto,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult, any>({
      path: `/api/Dashboard/events`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags Dashboard
   * @name DashboardActivitiesList
   * @request GET:/api/Dashboard/activities
   * @response `200` `OperationResult<DashboardActivityDto[]>` OK
   */
  dashboardActivitiesList = (
    query?: {
      /**
       * @format int32
       * @default 24
       */
      hours: number;
      service: string;
      type: string;
      category: string;
      platform: string;
      outcome: string;
      search: string;
      /**
       * @format int32
       * @default 100
       */
      limit: number;
    },
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<DashboardActivityDto[]>, any>({
      path: `/api/Dashboard/activities`,
      method: "GET",
      query: query,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags Dashboard
   * @name DashboardActivityStatsList
   * @request GET:/api/Dashboard/activity-stats
   * @response `200` `OperationResult<DashboardActivityStatsResponse>` OK
   */
  dashboardActivityStatsList = (
    query?: {
      /**
       * @format int32
       * @default 24
       */
      hours: number;
    },
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<DashboardActivityStatsResponse>, any>({
      path: `/api/Dashboard/activity-stats`,
      method: "GET",
      query: query,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags Dashboard
   * @name DashboardMetricsHistoryList
   * @request GET:/api/Dashboard/metrics/history
   * @response `200` `OperationResult<DashboardMetricsHistoryResponse>` OK
   */
  dashboardMetricsHistoryList = (
    query?: {
      /**
       * @format int32
       * @default 24
       */
      hours: number;
    },
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<DashboardMetricsHistoryResponse>, any>({
      path: `/api/Dashboard/metrics/history`,
      method: "GET",
      query: query,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags Dashboard
   * @name DashboardEventStatsList
   * @request GET:/api/Dashboard/event-stats
   * @response `200` `OperationResult<DashboardEventStatsResponse>` OK
   */
  dashboardEventStatsList = (
    query?: {
      /**
       * @format int32
       * @default 24
       */
      hours: number;
    },
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<DashboardEventStatsResponse>, any>({
      path: `/api/Dashboard/event-stats`,
      method: "GET",
      query: query,
      format: "json",
      ...params,
    });
}
