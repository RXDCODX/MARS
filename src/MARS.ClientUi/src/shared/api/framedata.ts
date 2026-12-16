/**
 * MARS.Commands: фреймдата Tekken 8 (Okizeme).
 *
 * Эндпоинты `/api/Framedata` закрыты сервисным ключом, который подставляет
 * Gateway, поэтому ключ из браузера сюда не уходит — путь входит в
 * `GATEWAY_MANAGED_PATH_PREFIXES`.
 */

import type { AxiosResponse } from "axios";

import {
  ContentType,
  HttpClient,
  type RequestParams as RequestParameters,
} from "./http-clients/http-client";
import type { OperationResult } from "./types/data-contracts";

export interface FramedataMove {
  command: string;
  name: string | null;
  hitLevel: string | null;
  damage: string | null;
  startUpFrame: string | null;
  blockFrame: string | null;
  hitFrame: string | null;
  counterHitFrame: string | null;
  recovery: string | null;
  videoUrl: string | null;
  notes: string[] | null;
  stanceCode: string | null;
  stanceName: string | null;
  heatEngage: boolean;
  heatSmash: boolean;
  powerCrush: boolean;
  throw: boolean;
  homing: boolean;
  tornado: boolean;
  heatBurst: boolean;
  requiresHeat: boolean;
}

export interface FramedataCharacterSummary {
  slug: string;
  name: string;
  aliases: string[];
  moveCount: number;
  hasImage: boolean;
  imageUrl: string;
}

export interface FramedataCharacterDetail {
  slug: string;
  name: string;
  aliases: string[];
  hasImage: boolean;
  imageUrl: string;
  moves: FramedataMove[];
}

export interface FramedataSearchItem {
  characterSlug: string;
  characterName: string;
  move: FramedataMove;
}

export interface FramedataSearchResponse {
  query: string;
  characterSlug: string | null;
  characterName: string | null;
  total: number;
  limit: number;
  offset: number;
  items: FramedataSearchItem[];
}

const unwrap = <T>(response: AxiosResponse<OperationResult<T>>): T =>
  response.data.data as T;

export class FramedataApi extends HttpClient<unknown> {
  getCharacters = async (
    parameters: RequestParameters = {}
  ): Promise<FramedataCharacterSummary[]> =>
    unwrap(
      await this.request<OperationResult<FramedataCharacterSummary[]>, unknown>(
        {
          path: "/api/Framedata/characters",
          method: "GET",
          format: "json",
          ...parameters,
        }
      )
    );

  getCharacter = async (
    slug: string,
    parameters: RequestParameters = {}
  ): Promise<FramedataCharacterDetail> =>
    unwrap(
      await this.request<OperationResult<FramedataCharacterDetail>, unknown>({
        path: `/api/Framedata/characters/${encodeURIComponent(slug)}`,
        method: "GET",
        format: "json",
        ...parameters,
      })
    );

  search = async (
    query: string,
    options: { limit?: number; offset?: number } = {},
    parameters: RequestParameters = {}
  ): Promise<FramedataSearchResponse> =>
    unwrap(
      await this.request<OperationResult<FramedataSearchResponse>, unknown>({
        path: "/api/Framedata/search",
        method: "GET",
        query: {
          q: query,
          limit: options.limit ?? 100,
          offset: options.offset ?? 0,
        },
        format: "json",
        ...parameters,
      })
    );

  addAlias = async (
    slug: string,
    alias: string,
    parameters: RequestParameters = {}
  ): Promise<string[]> =>
    unwrap(
      await this.request<OperationResult<string[]>, unknown>({
        path: `/api/Framedata/characters/${encodeURIComponent(slug)}/aliases`,
        method: "POST",
        body: { alias },
        type: ContentType.Json,
        format: "json",
        ...parameters,
      })
    );

  removeAlias = async (
    slug: string,
    alias: string,
    parameters: RequestParameters = {}
  ): Promise<string[]> =>
    unwrap(
      await this.request<OperationResult<string[]>, unknown>({
        path: `/api/Framedata/characters/${encodeURIComponent(slug)}/aliases/${encodeURIComponent(alias)}`,
        method: "DELETE",
        format: "json",
        ...parameters,
      })
    );
}

export const framedataApi = new FramedataApi();
