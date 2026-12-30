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
  TekkenAliasRequest,
  TekkenCharacterDetailDto,
  TekkenCharacterSummaryDto,
  TekkenSearchResponseDto,
} from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class Framedata<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags Framedata
   * @name FramedataCharactersList
   * @request GET:/api/Framedata/characters
   * @response `200` `OperationResult<TekkenCharacterSummaryDto[]>` OK
   */
  framedataCharactersList = (params: RequestParams = {}) =>
    this.request<OperationResult<TekkenCharacterSummaryDto[]>, any>({
      path: `/api/Framedata/characters`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags Framedata
   * @name FramedataCharactersDetail
   * @request GET:/api/Framedata/characters/{slug}
   * @response `200` `OperationResult<TekkenCharacterDetailDto>` OK
   */
  framedataCharactersDetail = (slug: string, params: RequestParams = {}) =>
    this.request<OperationResult<TekkenCharacterDetailDto>, any>({
      path: `/api/Framedata/characters/${slug}`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags Framedata
   * @name FramedataSearchList
   * @request GET:/api/Framedata/search
   * @response `200` `OperationResult<TekkenSearchResponseDto>` OK
   */
  framedataSearchList = (
    query?: {
      q: string;
      /**
       * @format int32
       * @default 100
       */
      limit: number;
      /**
       * @format int32
       * @default 0
       */
      offset: number;
    },
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<TekkenSearchResponseDto>, any>({
      path: `/api/Framedata/search`,
      method: "GET",
      query: query,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags Framedata
   * @name FramedataCharactersImageList
   * @request GET:/api/Framedata/characters/{slug}/image
   * @response `200` `void` OK
   */
  framedataCharactersImageList = (slug: string, params: RequestParams = {}) =>
    this.request<void, any>({
      path: `/api/Framedata/characters/${slug}/image`,
      method: "GET",
      ...params,
    });
  /**
   * No description
   *
   * @tags Framedata
   * @name FramedataCharactersAliasesCreate
   * @request POST:/api/Framedata/characters/{slug}/aliases
   * @response `200` `OperationResult<string[]>` OK
   */
  framedataCharactersAliasesCreate = (
    slug: string,
    data: TekkenAliasRequest,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<string[]>, any>({
      path: `/api/Framedata/characters/${slug}/aliases`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags Framedata
   * @name FramedataCharactersAliasesDelete
   * @request DELETE:/api/Framedata/characters/{slug}/aliases/{alias}
   * @response `200` `OperationResult<string[]>` OK
   */
  framedataCharactersAliasesDelete = (
    slug: string,
    alias: string,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<string[]>, any>({
      path: `/api/Framedata/characters/${slug}/aliases/${alias}`,
      method: "DELETE",
      format: "json",
      ...params,
    });
}
