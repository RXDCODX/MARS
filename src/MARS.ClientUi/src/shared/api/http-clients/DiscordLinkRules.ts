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
  DiscordLinkRuleChatOptionDto,
  DiscordLinkRulePreviewDto,
  DiscordLinkRulePreviewRequest,
  DiscordLinkRuleVariableDto,
  OperationResult,
} from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class DiscordLinkRules<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags DiscordLinkRules
   * @name DiscordLinkRulesVariablesList
   * @request GET:/api/DiscordLinkRules/variables
   * @response `200` `OperationResult<DiscordLinkRuleVariableDto[]>` OK
   */
  discordLinkRulesVariablesList = (params: RequestParams = {}) =>
    this.request<OperationResult<DiscordLinkRuleVariableDto[]>, any>({
      path: `/api/DiscordLinkRules/variables`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags DiscordLinkRules
   * @name DiscordLinkRulesChannelsList
   * @request GET:/api/DiscordLinkRules/channels
   * @response `200` `OperationResult<DiscordLinkRuleChatOptionDto[]>` OK
   */
  discordLinkRulesChannelsList = (params: RequestParams = {}) =>
    this.request<OperationResult<DiscordLinkRuleChatOptionDto[]>, any>({
      path: `/api/DiscordLinkRules/channels`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags DiscordLinkRules
   * @name DiscordLinkRulesPreviewCreate
   * @request POST:/api/DiscordLinkRules/preview
   * @response `200` `OperationResult<DiscordLinkRulePreviewDto>` OK
   */
  discordLinkRulesPreviewCreate = (
    data: DiscordLinkRulePreviewRequest,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<DiscordLinkRulePreviewDto>, any>({
      path: `/api/DiscordLinkRules/preview`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
}
