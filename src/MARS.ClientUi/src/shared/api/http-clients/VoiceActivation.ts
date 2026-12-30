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
  VoiceActivationPauseRequest,
  VoiceActivationSettingsDto,
  VoiceActivationSettingsUpdateRequest,
} from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class VoiceActivation<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags VoiceActivation
   * @name AlertsVoiceActivationSettingsList
   * @request GET:/api/Alerts/voice-activation/settings
   * @response `200` `VoiceActivationSettingsDto` OK
   */
  alertsVoiceActivationSettingsList = (params: RequestParams = {}) =>
    this.request<VoiceActivationSettingsDto, any>({
      path: `/api/Alerts/voice-activation/settings`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags VoiceActivation
   * @name AlertsVoiceActivationSettingsUpdate
   * @request PUT:/api/Alerts/voice-activation/settings
   * @response `200` `VoiceActivationSettingsDto` OK
   */
  alertsVoiceActivationSettingsUpdate = (
    data: VoiceActivationSettingsUpdateRequest,
    params: RequestParams = {}
  ) =>
    this.request<VoiceActivationSettingsDto, any>({
      path: `/api/Alerts/voice-activation/settings`,
      method: "PUT",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags VoiceActivation
   * @name AlertsVoiceActivationPauseCreate
   * @request POST:/api/Alerts/voice-activation/pause
   * @response `200` `VoiceActivationSettingsDto` OK
   */
  alertsVoiceActivationPauseCreate = (
    data: VoiceActivationPauseRequest,
    params: RequestParams = {}
  ) =>
    this.request<VoiceActivationSettingsDto, any>({
      path: `/api/Alerts/voice-activation/pause`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      format: "json",
      ...params,
    });
}
