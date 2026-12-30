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
  LinkRuleDto,
  LinkRuleSaveRequest,
  LinkRulesSnapshotDto,
  OperationResult,
  SetMasterEnabledRequest,
  ValidateRuleRequest,
  ValidateRuleResult,
} from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class LinkRules<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags LinkRules
   * @name LinkRulesList
   * @request GET:/api/LinkRules
   * @response `200` `OperationResult<LinkRulesSnapshotDto>` OK
   */
  linkRulesList = (params: RequestParams = {}) =>
    this.request<OperationResult<LinkRulesSnapshotDto>, any>({
      path: `/api/LinkRules`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags LinkRules
   * @name LinkRulesCreate
   * @request POST:/api/LinkRules
   * @response `200` `OperationResult<LinkRuleDto>` OK
   */
  linkRulesCreate = (data: LinkRuleSaveRequest, params: RequestParams = {}) =>
    this.request<OperationResult<LinkRuleDto>, any>({
      path: `/api/LinkRules`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags LinkRules
   * @name LinkRulesUpdate
   * @request PUT:/api/LinkRules/{id}
   * @response `200` `OperationResult<LinkRuleDto>` OK
   */
  linkRulesUpdate = (
    id: string,
    data: LinkRuleSaveRequest,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<LinkRuleDto>, any>({
      path: `/api/LinkRules/${id}`,
      method: "PUT",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags LinkRules
   * @name LinkRulesDelete
   * @request DELETE:/api/LinkRules/{id}
   * @response `200` `OperationResult` OK
   */
  linkRulesDelete = (id: string, params: RequestParams = {}) =>
    this.request<OperationResult, any>({
      path: `/api/LinkRules/${id}`,
      method: "DELETE",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags LinkRules
   * @name LinkRulesMasterEnabledUpdate
   * @request PUT:/api/LinkRules/master-enabled
   * @response `200` `OperationResult` OK
   */
  linkRulesMasterEnabledUpdate = (
    data: SetMasterEnabledRequest,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult, any>({
      path: `/api/LinkRules/master-enabled`,
      method: "PUT",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags LinkRules
   * @name LinkRulesValidateCreate
   * @request POST:/api/LinkRules/validate
   * @response `200` `OperationResult<ValidateRuleResult>` OK
   */
  linkRulesValidateCreate = (
    data: ValidateRuleRequest,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<ValidateRuleResult>, any>({
      path: `/api/LinkRules/validate`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
}
