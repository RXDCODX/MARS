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
  RoulettePrizeDto,
} from "../types/data-contracts";
import { HttpClient, RequestParams } from "./http-client";

export class WaifuRollCatalog<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags WaifuRollCatalog
   * @name WaifuRollPrizesWaifusList
   * @request GET:/api/WaifuRoll/prizes/waifus
   * @response `200` `OperationResult<RoulettePrizeDto[]>` OK
   */
  waifuRollPrizesWaifusList = (params: RequestParams = {}) =>
    this.request<OperationResult<RoulettePrizeDto[]>, any>({
      path: `/api/WaifuRoll/prizes/waifus`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags WaifuRollCatalog
   * @name WaifuRollPrizesMikuList
   * @request GET:/api/WaifuRoll/prizes/miku
   * @response `200` `OperationResult<RoulettePrizeDto[]>` OK
   */
  waifuRollPrizesMikuList = (params: RequestParams = {}) =>
    this.request<OperationResult<RoulettePrizeDto[]>, any>({
      path: `/api/WaifuRoll/prizes/miku`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags WaifuRollCatalog
   * @name WaifuRollPrizesFumosList
   * @request GET:/api/WaifuRoll/prizes/fumos
   * @response `200` `OperationResult<RoulettePrizeDto[]>` OK
   */
  waifuRollPrizesFumosList = (params: RequestParams = {}) =>
    this.request<OperationResult<RoulettePrizeDto[]>, any>({
      path: `/api/WaifuRoll/prizes/fumos`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags WaifuRollCatalog
   * @name WaifuRollPrizesFrogsList
   * @request GET:/api/WaifuRoll/prizes/frogs
   * @response `200` `OperationResult<RoulettePrizeDto[]>` OK
   */
  waifuRollPrizesFrogsList = (params: RequestParams = {}) =>
    this.request<OperationResult<RoulettePrizeDto[]>, any>({
      path: `/api/WaifuRoll/prizes/frogs`,
      method: "GET",
      format: "json",
      ...params,
    });
}
