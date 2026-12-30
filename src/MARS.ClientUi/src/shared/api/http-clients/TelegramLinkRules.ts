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
  TelegramLinkRuleChatOptionDto,
  TelegramLinkRulePreviewDto,
  TelegramLinkRulePreviewRequest,
  TelegramLinkRuleVariableDto,
} from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class TelegramLinkRules<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags TelegramLinkRules
   * @name TelegramLinkRulesVariablesList
   * @request GET:/api/TelegramLinkRules/variables
   * @response `200` `OperationResult<TelegramLinkRuleVariableDto[]>` OK
   */
  telegramLinkRulesVariablesList = (params: RequestParams = {}) =>
    this.request<OperationResult<TelegramLinkRuleVariableDto[]>, any>({
      path: `/api/TelegramLinkRules/variables`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags TelegramLinkRules
   * @name TelegramLinkRulesChatsList
   * @request GET:/api/TelegramLinkRules/chats
   * @response `200` `OperationResult<TelegramLinkRuleChatOptionDto[]>` OK
   */
  telegramLinkRulesChatsList = (params: RequestParams = {}) =>
    this.request<OperationResult<TelegramLinkRuleChatOptionDto[]>, any>({
      path: `/api/TelegramLinkRules/chats`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags TelegramLinkRules
   * @name TelegramLinkRulesPreviewCreate
   * @request POST:/api/TelegramLinkRules/preview
   * @response `200` `OperationResult<TelegramLinkRulePreviewDto>` OK
   */
  telegramLinkRulesPreviewCreate = (
    data: TelegramLinkRulePreviewRequest,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<TelegramLinkRulePreviewDto>, any>({
      path: `/api/TelegramLinkRules/preview`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
}
