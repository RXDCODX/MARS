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

import { HttpClient, RequestParams } from "./http-client";

export class MediaDownloadArtifacts<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags MediaDownloadArtifacts
   * @name MediaDownloadJobsArtifactList
   * @request GET:/api/MediaDownloadJobs/{jobId}/artifact
   * @response `200` `void` OK
   */
  mediaDownloadJobsArtifactList = (jobId: string, params: RequestParams = {}) =>
    this.request<void, any>({
      path: `/api/MediaDownloadJobs/${jobId}/artifact`,
      method: "GET",
      ...params,
    });
}
