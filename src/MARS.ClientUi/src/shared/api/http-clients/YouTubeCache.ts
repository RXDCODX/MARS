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

export class YouTubeCache<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags YouTubeCache
   * @name SoundRequestCacheDetail
   * @request GET:/api/SoundRequest/cache/{videoId}/{fileName}
   * @response `200` `void` OK
   */
  soundRequestCacheDetail = (
    videoId: string,
    fileName: string,
    params: RequestParams = {}
  ) =>
    this.request<void, any>({
      path: `/api/SoundRequest/cache/${videoId}/${fileName}`,
      method: "GET",
      ...params,
    });
}
