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
  PredictionSnapshotResponse,
} from "../types/data-contracts";
import { HttpClient, RequestParams } from "./http-client";

export class TwitchPredictions<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags TwitchPredictions
   * @name TwitchPredictionsCurrentList
   * @request GET:/api/Twitch/predictions/current
   * @response `200` `PredictionSnapshotResponse` OK
   */
  twitchPredictionsCurrentList = (params: RequestParams = {}) =>
    this.request<PredictionSnapshotResponse, any>({
      path: `/api/Twitch/predictions/current`,
      method: "GET",
      format: "json",
      ...params,
    });
}
