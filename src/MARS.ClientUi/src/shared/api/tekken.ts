/**
 * MARS.Tekken: ручные типы и вызовы.
 *
 * Эндпоинты `/api/Tekken` закрыты сервисным ключом, который подставляет Gateway,
 * поэтому ключ из браузера сюда не уходит — путь входит в
 * `GATEWAY_MANAGED_PATH_PREFIXES`.
 */

import type { AxiosResponse } from "axios";

import {
  ContentType,
  HttpClient,
  type RequestParams as RequestParameters,
} from "./http-clients/http-client";
import type { OperationResult } from "./types/data-contracts";

export interface TekkenStatusDto {
  target: TekkenTargetDto | null;
  pollIntervalSeconds: number;
  isTracking: boolean;
  errorMessage: string | null;
  lastSuccessAtUtc: string | null;
  stats: TekkenStatsDto | null;
}

export interface TekkenTargetPreviewDto {
  tekkenId: string;
  displayTekkenId: string;
  playerName: string;
  platform: number;
  platformLabel: string;
  steamId64: string | null;
  steamNickname: string | null;
  avatarUrl: string | null;
  mainCharaId: string | null;
  mainCharaName: string | null;
  mainCharaRank: number | null;
  mainCharaRankName: string | null;
  mainCharaRankPoint: number | null;
  tekkenPower: number | null;
}

export interface TekkenTargetDto {
  tekkenId: string;
  displayTekkenId: string;
  playerName: string;
  /** Приходит, если сервис смог сопоставить цель со Steam-профилем. */
  steamNickname?: string | null;
  platform: number;
  platformLabel: string;
  avatarUrl: string | null;
  mainCharaId: string | null;
  mainCharaName: string | null;
  mainCharaRank: number | null;
  mainCharaRankName: string | null;
  mainCharaRankPoint: number | null;
}

export interface TekkenStatsDto {
  wins: number;
  losses: number;
  pointsGained: number;
  /** Положительная величина потерянных очков. */
  pointsLost: number;
  pointsBalance: number;
  currentRank: number | null;
  currentRankName: string | null;
  currentRankPoint: number | null;
}

export interface TekkenOverlayDto {
  isTracking: boolean;
  target: TekkenTargetDto | null;
  stats: TekkenStatsDto | null;
  errorMessage: string | null;
  lastSuccessAtUtc: string | null;
}

const unwrap = <T>(response: AxiosResponse<OperationResult<T>>): T =>
  response.data.data as T;

export class TekkenApi extends HttpClient<unknown> {
  getStatus = async (
    parameters: RequestParameters = {}
  ): Promise<TekkenStatusDto> =>
    unwrap(
      await this.request<OperationResult<TekkenStatusDto>, unknown>({
        path: `/api/Tekken/status`,
        method: "GET",
        format: "json",
        ...parameters,
      })
    );

  previewTarget = async (
    tekkenId: string,
    parameters: RequestParameters = {}
  ): Promise<TekkenTargetPreviewDto> =>
    unwrap(
      await this.request<OperationResult<TekkenTargetPreviewDto>, unknown>({
        path: `/api/Tekken/target/preview`,
        method: "POST",
        body: { tekkenId },
        type: ContentType.Json,
        format: "json",
        ...parameters,
      })
    );

  confirmTarget = async (
    tekkenId: string,
    parameters: RequestParameters = {}
  ): Promise<TekkenStatusDto> =>
    unwrap(
      await this.request<OperationResult<TekkenStatusDto>, unknown>({
        path: `/api/Tekken/target/confirm`,
        method: "POST",
        body: { tekkenId },
        type: ContentType.Json,
        format: "json",
        ...parameters,
      })
    );

  clearTarget = async (
    parameters: RequestParameters = {}
  ): Promise<TekkenStatusDto> =>
    unwrap(
      await this.request<OperationResult<TekkenStatusDto>, unknown>({
        path: `/api/Tekken/target`,
        method: "DELETE",
        format: "json",
        ...parameters,
      })
    );

  updateSettings = async (
    pollIntervalSeconds: number,
    parameters: RequestParameters = {}
  ): Promise<TekkenStatusDto> =>
    unwrap(
      await this.request<OperationResult<TekkenStatusDto>, unknown>({
        path: `/api/Tekken/settings`,
        method: "PUT",
        body: { pollIntervalSeconds },
        type: ContentType.Json,
        format: "json",
        ...parameters,
      })
    );

  refresh = async (
    parameters: RequestParameters = {}
  ): Promise<TekkenStatusDto> =>
    unwrap(
      await this.request<OperationResult<TekkenStatusDto>, unknown>({
        path: `/api/Tekken/refresh`,
        method: "POST",
        format: "json",
        ...parameters,
      })
    );

  getOverlay = async (
    parameters: RequestParameters = {}
  ): Promise<TekkenOverlayDto> =>
    unwrap(
      await this.request<OperationResult<TekkenOverlayDto>, unknown>({
        path: `/api/Tekken/overlay`,
        method: "GET",
        format: "json",
        ...parameters,
      })
    );
}

export const tekkenApi = new TekkenApi();
