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
  OverlayTestEventRequest,
} from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class OverlayTestEvent<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags OverlayTestEvent
   * @name OverlayTestEventCreate
   * @request POST:/api/overlay-test/event
   * @response `200` `OperationResult<string>` OK
   */
  overlayTestEventCreate = (
    data: OverlayTestEventRequest,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<string>, any>({
      path: `/api/overlay-test/event`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
}
