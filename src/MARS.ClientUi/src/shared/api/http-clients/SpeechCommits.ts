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
  SpeechTranscriptCommitRequest,
} from "../types/data-contracts";
import { ContentType, HttpClient, RequestParams } from "./http-client";

export class SpeechCommits<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags SpeechCommits
   * @name AlertsSpeechCommitsCreate
   * @request POST:/api/Alerts/speech/commits
   * @response `200` `void` OK
   */
  alertsSpeechCommitsCreate = (
    data: SpeechTranscriptCommitRequest,
    params: RequestParams = {}
  ) =>
    this.request<void, any>({
      path: `/api/Alerts/speech/commits`,
      method: "POST",
      body: data,
      type: ContentType.Json,
      ...params,
    });
}
