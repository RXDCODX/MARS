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

import { HttpClient, RequestParams } from "./http-client";

export class WaifuRollImage<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags WaifuRollImage
   * @name WaifuRollImagesProxyList
   * @request GET:/api/WaifuRoll/images/proxy
   * @response `200` `void` OK
   */
  waifuRollImagesProxyList = (
    query?: {
      url: string;
    },
    params: RequestParams = {}
  ) =>
    this.request<void, any>({
      path: `/api/WaifuRoll/images/proxy`,
      method: "GET",
      query: query,
      ...params,
    });
}
