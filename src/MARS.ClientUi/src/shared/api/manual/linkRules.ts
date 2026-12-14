/**
 * Правила замены ссылок: ручные типы и клиенты.
 *
 * Эндпоинты `/api/LinkRules`, `/api/TelegramLinkRules` и
 * `/api/DiscordLinkRules` пока не попали в OpenAPI-документы, поэтому клиенты
 * живут здесь, а не в сгенерированном каталоге. Форма ответа — общий конверт
 * `OperationResult`, который `HttpClient` разворачивает сам: полезная нагрузка
 * лежит в `response.data.data`.
 */

import {
  ContentType,
  HttpClient,
  type RequestParams as RequestParameters,
} from "../http-clients/http-client";
import type { OperationResult } from "../types/data-contracts";

export type LinkRuleAction = "Reply" | "DeleteAndPost" | "DeleteElseReply";

export type LinkRulePlatform = "Telegram" | "Discord";

export type LinkRuleChatScope = "All" | "Whitelist" | "Blacklist";

// eslint-disable-next-line unicorn/name-replacements -- имя из общего контракта API
export interface LinkRuleChatRefDto {
  platform: LinkRulePlatform;
  externalId: string;
  title: string;
}

export interface LinkRuleDto {
  id: string;
  name: string;
  order: number;
  isEnabled: boolean;
  pattern: string;
  replacement: string;
  action: LinkRuleAction;
  platforms: LinkRulePlatform[];
  chatScope: LinkRuleChatScope;
  ignoreBots: boolean;
  chats: LinkRuleChatRefDto[];
}

export interface LinkRuleSaveRequest {
  name: string;
  order: number;
  isEnabled: boolean;
  pattern: string;
  replacement: string;
  action: LinkRuleAction;
  platforms: LinkRulePlatform[];
  chatScope: LinkRuleChatScope;
  ignoreBots: boolean;
  chats: LinkRuleChatRefDto[];
}

export interface LinkRulesSnapshot {
  masterEnabled: boolean;
  rules: LinkRuleDto[];
}

export interface LinkRuleMasterEnabledRequest {
  enabled: boolean;
}

export interface LinkRuleValidationRequest {
  pattern: string;
  replacement: string;
}

export interface LinkRuleValidationDto {
  isValid: boolean;
  errors: string[];
}

export interface LinkPreviewRequest {
  pattern: string;
  replacement: string;
  text: string;
}

export interface LinkPreviewDto {
  links: string[];
  changed: boolean;
}

export interface VariableDto {
  /** Имя переменной без фигурных скобок. */
  name: string;
  description: string;
  example: string;
}

export interface ChatOptionDto {
  id: string;
  title: string;
}

export class LinkRulesApi extends HttpClient<unknown> {
  linkRulesList = (parameters: RequestParameters = {}) =>
    this.request<OperationResult<LinkRulesSnapshot>, unknown>({
      path: `/api/LinkRules`,
      method: "GET",
      format: "json",
      ...parameters,
    });

  linkRulesCreate = (
    data: LinkRuleSaveRequest,
    parameters: RequestParameters = {}
  ) =>
    this.request<OperationResult<LinkRuleDto>, unknown>({
      path: `/api/LinkRules`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...parameters,
    });

  linkRulesUpdate = (
    id: string,
    data: LinkRuleSaveRequest,
    parameters: RequestParameters = {}
  ) =>
    this.request<OperationResult<LinkRuleDto>, unknown>({
      path: `/api/LinkRules/${id}`,
      method: "PUT",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...parameters,
    });

  linkRulesDelete = (id: string, parameters: RequestParameters = {}) =>
    this.request<OperationResult, unknown>({
      path: `/api/LinkRules/${id}`,
      method: "DELETE",
      format: "json",
      ...parameters,
    });

  linkRulesMasterEnabledUpdate = (
    data: LinkRuleMasterEnabledRequest,
    parameters: RequestParameters = {}
  ) =>
    this.request<OperationResult, unknown>({
      path: `/api/LinkRules/master-enabled`,
      method: "PUT",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...parameters,
    });

  linkRulesValidate = (
    data: LinkRuleValidationRequest,
    parameters: RequestParameters = {}
  ) =>
    this.request<OperationResult<LinkRuleValidationDto>, unknown>({
      path: `/api/LinkRules/validate`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...parameters,
    });
}

export class TelegramLinkRulesApi extends HttpClient<unknown> {
  telegramLinkRulesVariablesList = (parameters: RequestParameters = {}) =>
    this.request<OperationResult<VariableDto[]>, unknown>({
      path: `/api/TelegramLinkRules/variables`,
      method: "GET",
      format: "json",
      ...parameters,
    });

  telegramLinkRulesChatsList = (parameters: RequestParameters = {}) =>
    this.request<OperationResult<ChatOptionDto[]>, unknown>({
      path: `/api/TelegramLinkRules/chats`,
      method: "GET",
      format: "json",
      ...parameters,
    });

  telegramLinkRulesPreviewCreate = (
    data: LinkPreviewRequest,
    parameters: RequestParameters = {}
  ) =>
    this.request<OperationResult<LinkPreviewDto>, unknown>({
      path: `/api/TelegramLinkRules/preview`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...parameters,
    });
}

export class DiscordLinkRulesApi extends HttpClient<unknown> {
  discordLinkRulesVariablesList = (parameters: RequestParameters = {}) =>
    this.request<OperationResult<VariableDto[]>, unknown>({
      path: `/api/DiscordLinkRules/variables`,
      method: "GET",
      format: "json",
      ...parameters,
    });

  discordLinkRulesChannelsList = (parameters: RequestParameters = {}) =>
    this.request<OperationResult<ChatOptionDto[]>, unknown>({
      path: `/api/DiscordLinkRules/channels`,
      method: "GET",
      format: "json",
      ...parameters,
    });

  discordLinkRulesPreviewCreate = (
    data: LinkPreviewRequest,
    parameters: RequestParameters = {}
  ) =>
    this.request<OperationResult<LinkPreviewDto>, unknown>({
      path: `/api/DiscordLinkRules/preview`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...parameters,
    });
}
