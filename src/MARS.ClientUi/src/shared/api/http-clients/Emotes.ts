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

import type { EmoteDto, OperationResult } from "../types/data-contracts";
import { HttpClient, RequestParams } from "./http-client";

export class Emotes<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags Emotes
   * @name TwitchEmotesList
   * @request GET:/api/Twitch/emotes
   * @response `200` `OperationResult<EmoteDto[]>` OK
   */
  twitchEmotesList = (params: RequestParams = {}) =>
    this.request<OperationResult<EmoteDto[]>, any>({
      path: `/api/Twitch/emotes`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags Emotes
   * @name TwitchEmotesImageList
   * @request GET:/api/Twitch/emotes/{provider}/{scope}/{emoteId}/image
   * @response `200` `void` OK
   */
  twitchEmotesImageList = (
    provider: string,
    scope: string,
    emoteId: string,
    params: RequestParams = {}
  ) =>
    this.request<void, any>({
      path: `/api/Twitch/emotes/${provider}/${scope}/${emoteId}/image`,
      method: "GET",
      ...params,
    });
}
