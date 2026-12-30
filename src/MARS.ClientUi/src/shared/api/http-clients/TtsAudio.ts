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

export class TtsAudio<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags TtsAudio
   * @name AudioDetail
   * @request GET:/tts/audio/{id}
   * @response `200` `void` OK
   */
  audioDetail = (id: string, params: RequestParams = {}) =>
    this.request<void, any>({
      path: `/tts/audio/${id}`,
      method: "GET",
      ...params,
    });
}
