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
  DownloadJobStatusDto,
  OperationResult,
} from "../types/data-contracts";
import { HttpClient, RequestParams } from "./http-client";

export class DownloadJobs<
  SecurityDataType = unknown,
> extends HttpClient<SecurityDataType> {
  /**
   * No description
   *
   * @tags DownloadJobs
   * @name CommandsDownloadJobsDetail
   * @request GET:/api/Commands/download-jobs/{jobId}
   * @response `200` `OperationResult<DownloadJobStatusDto>` OK
   */
  commandsDownloadJobsDetail = (jobId: string, params: RequestParams = {}) =>
    this.request<OperationResult<DownloadJobStatusDto>, any>({
      path: `/api/Commands/download-jobs/${jobId}`,
      method: "GET",
      format: "json",
      ...params,
    });
  /**
   * No description
   *
   * @tags DownloadJobs
   * @name CommandsDownloadJobsCancelCreate
   * @request POST:/api/Commands/download-jobs/{jobId}/cancel
   * @response `200` `OperationResult<DownloadJobStatusDto>` OK
   */
  commandsDownloadJobsCancelCreate = (
    jobId: string,
    params: RequestParams = {}
  ) =>
    this.request<OperationResult<DownloadJobStatusDto>, any>({
      path: `/api/Commands/download-jobs/${jobId}/cancel`,
      method: "POST",
      format: "json",
      ...params,
    });
}
