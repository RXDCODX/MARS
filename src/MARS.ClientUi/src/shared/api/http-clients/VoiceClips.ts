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
  TestVoiceClipNotificationRequest,
  TriggerVoiceClipRequest,
  UpdateVoiceClipSettingsRequest,
  VoiceClipHistoryEntryDto,
  VoiceClipNotificationTestResponse,
  VoiceClipSettingsDto,
  VoiceClipTriggerResponse,
} from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class VoiceClips<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags VoiceClips
   * @name TwitchVoiceClipsSettingsList
   * @request GET:/api/Twitch/voice-clips/settings
   * @response `200` `VoiceClipSettingsDto` OK
   */
  twitchVoiceClipsSettingsList = (params: RequestParams = {}) =>
    this.request<VoiceClipSettingsDto, any>({
      path: `/api/Twitch/voice-clips/settings`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags VoiceClips
   * @name TwitchVoiceClipsSettingsUpdate
   * @request PUT:/api/Twitch/voice-clips/settings
   * @response `200` `VoiceClipSettingsDto` OK
   */
  twitchVoiceClipsSettingsUpdate = (
    data: UpdateVoiceClipSettingsRequest,
    params: RequestParams = {}
  ) =>
    this.request<VoiceClipSettingsDto, any>({
      path: `/api/Twitch/voice-clips/settings`,
      method: "PUT",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags VoiceClips
   * @name TwitchVoiceClipsNotificationsTestCreate
   * @request POST:/api/Twitch/voice-clips/notifications/test
   * @response `200` `VoiceClipNotificationTestResponse` OK
   */
  twitchVoiceClipsNotificationsTestCreate = (
    data: TestVoiceClipNotificationRequest,
    params: RequestParams = {}
  ) =>
    this.request<VoiceClipNotificationTestResponse, any>({
      path: `/api/Twitch/voice-clips/notifications/test`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags VoiceClips
   * @name TwitchVoiceClipsTriggerCreate
   * @request POST:/api/Twitch/voice-clips/trigger
   * @response `200` `VoiceClipTriggerResponse` OK
   */
  twitchVoiceClipsTriggerCreate = (
    data: TriggerVoiceClipRequest,
    params: RequestParams = {}
  ) =>
    this.request<VoiceClipTriggerResponse, any>({
      path: `/api/Twitch/voice-clips/trigger`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags VoiceClips
   * @name TwitchVoiceClipsCooldownResetCreate
   * @request POST:/api/Twitch/voice-clips/cooldown/reset
   * @response `200` `VoiceClipSettingsDto` OK
   */
  twitchVoiceClipsCooldownResetCreate = (params: RequestParams = {}) =>
    this.request<VoiceClipSettingsDto, any>({
      path: `/api/Twitch/voice-clips/cooldown/reset`,
      method: "POST",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags VoiceClips
   * @name TwitchVoiceClipsHistoryList
   * @request GET:/api/Twitch/voice-clips/history
   * @response `200` `(VoiceClipHistoryEntryDto)[]` OK
   */
  twitchVoiceClipsHistoryList = (
    query?: {
      /** @format int32 */
      limit: number;
    },
    params: RequestParams = {}
  ) =>
    this.request<VoiceClipHistoryEntryDto[], any>({
      path: `/api/Twitch/voice-clips/history`,
      method: "GET",
      query: query,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags VoiceClips
   * @name TwitchVoiceClipsHistoryDetail
   * @request GET:/api/Twitch/voice-clips/history/{id}
   * @response `200` `VoiceClipHistoryEntryDto` OK
   */
  twitchVoiceClipsHistoryDetail = (id: string, params: RequestParams = {}) =>
    this.request<VoiceClipHistoryEntryDto, any>({
      path: `/api/Twitch/voice-clips/history/${id}`,
      method: "GET",
      format: "json",
      ...params,
    });
}
