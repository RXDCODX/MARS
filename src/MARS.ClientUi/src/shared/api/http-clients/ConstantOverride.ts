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
  ConstantCatalogEntry,
  ConstantOverride,
  OperationResult,
  UpdateValueRequest,
  UpsertConstantOverrideRequest,
} from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class ConstantOverride<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags ConstantOverride
   * @name ConstantOverrideList
   * @request GET:/api/ConstantOverride
   * @response `200` `OperationResult<ConstantOverride[]>` OK
   */
  constantOverrideList = (params: RequestParams = {}) =>
    this.request<OperationResult<ConstantOverride[]>, any>({
      path: `/api/ConstantOverride`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags ConstantOverride
   * @name ConstantOverrideCreate
   * @request POST:/api/ConstantOverride
   * @response `200` `OperationResult<ConstantOverride>` OK
   */
  constantOverrideCreate = (
    data: UpsertConstantOverrideRequest,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<ConstantOverride>, any>({
      path: `/api/ConstantOverride`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags ConstantOverride
   * @name ConstantOverrideCatalogList
   * @request GET:/api/ConstantOverride/catalog
   * @response `200` `OperationResult<ConstantCatalogEntry[]>` OK
   */
  constantOverrideCatalogList = (params: RequestParams = {}) =>
    this.request<OperationResult<ConstantCatalogEntry[]>, any>({
      path: `/api/ConstantOverride/catalog`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags ConstantOverride
   * @name ConstantOverrideDetail
   * @request GET:/api/ConstantOverride/{key}
   * @response `200` `OperationResult<ConstantOverride>` OK
   */
  constantOverrideDetail = (key: string, params: RequestParams = {}) =>
    this.request<OperationResult<ConstantOverride>, any>({
      path: `/api/ConstantOverride/${key}`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags ConstantOverride
   * @name ConstantOverrideDelete
   * @request DELETE:/api/ConstantOverride/{key}
   * @response `200` `OperationResult` OK
   */
  constantOverrideDelete = (key: string, params: RequestParams = {}) =>
    this.request<OperationResult, any>({
      path: `/api/ConstantOverride/${key}`,
      method: "DELETE",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags ConstantOverride
   * @name ConstantOverrideValuePartialUpdate
   * @request PATCH:/api/ConstantOverride/{key}/value
   * @response `200` `OperationResult<ConstantOverride>` OK
   */
  constantOverrideValuePartialUpdate = (
    key: string,
    data: UpdateValueRequest,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<ConstantOverride>, any>({
      path: `/api/ConstantOverride/${key}/value`,
      method: "PATCH",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
}
