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

import type { MediaInfo, OperationResult } from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class MediaAlerts<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags MediaAlerts
   * @name AlertsMediaAlertsCreate
   * @request POST:/api/Alerts/media-alerts
   * @response `200` `OperationResult` OK
   */
  alertsMediaAlertsCreate = (data: MediaInfo, params: RequestParams = {}) =>
    this.request<OperationResult, any>({
      path: `/api/Alerts/media-alerts`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
}
