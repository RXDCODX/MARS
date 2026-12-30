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
  HelloVideoCreateRequest,
  HelloVideoTestResult,
  HelloVideoUpdateRequest,
  HelloVideoUserDto,
  OperationResult,
} from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class HelloVideos<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags HelloVideos
   * @name HelloVideosList
   * @request GET:/api/HelloVideos
   * @response `200` `OperationResult<HelloVideoUserDto[]>` OK
   */
  helloVideosList = (params: RequestParams = {}) =>
    this.request<OperationResult<HelloVideoUserDto[]>, any>({
      path: `/api/HelloVideos`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags HelloVideos
   * @name HelloVideosCreate
   * @request POST:/api/HelloVideos
   * @response `200` `OperationResult<HelloVideoUserDto>` OK
   */
  helloVideosCreate = (
    data: HelloVideoCreateRequest,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<HelloVideoUserDto>, any>({
      path: `/api/HelloVideos`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags HelloVideos
   * @name HelloVideosUpdate
   * @request PUT:/api/HelloVideos/{id}
   * @response `200` `OperationResult<HelloVideoUserDto>` OK
   */
  helloVideosUpdate = (
    id: string,
    data: HelloVideoUpdateRequest,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<HelloVideoUserDto>, any>({
      path: `/api/HelloVideos/${id}`,
      method: "PUT",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags HelloVideos
   * @name HelloVideosDelete
   * @request DELETE:/api/HelloVideos/{id}
   * @response `200` `OperationResult<boolean>` OK
   */
  helloVideosDelete = (id: string, params: RequestParams = {}) =>
    this.request<OperationResult<boolean>, any>({
      path: `/api/HelloVideos/${id}`,
      method: "DELETE",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags HelloVideos
   * @name HelloVideosTestCreate
   * @request POST:/api/HelloVideos/{id}/test
   * @response `200` `OperationResult<HelloVideoTestResult>` OK
   */
  helloVideosTestCreate = (id: string, params: RequestParams = {}) =>
    this.request<OperationResult<HelloVideoTestResult>, any>({
      path: `/api/HelloVideos/${id}/test`,
      method: "POST",
      format: "json",
      ...params,
    });
}
