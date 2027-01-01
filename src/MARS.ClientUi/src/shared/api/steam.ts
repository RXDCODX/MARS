/**
 * MARS.Steam: ручные типы и вызовы.
 *
 * Эндпоинты `/api/Steam` закрыты сервисным ключом, который подставляет Gateway
 * (`MARS.ServiceApiKey: true` в маршруте), поэтому ключ из браузера сюда не
 * уходит — путь входит в `GATEWAY_MANAGED_PATH_PREFIXES`.
 *
 * Клиент живёт вручную, а не в сгенерированном каталоге: генератор пересоздаёт
 * `http-clients` из снимка swagger с запущенного сервиса. Ответ — общий конверт
 * `OperationResult`, который транспорт разворачивает и бросает ошибку при
 * `success: false`; полезная нагрузка уже лежит в `response.data.data`.
 */

import type { AxiosResponse } from "axios";

import {
  ContentType,
  HttpClient,
  type RequestParams as RequestParameters,
} from "./http-clients/http-client";
import type { OperationResult } from "./types/data-contracts";

/** Учётная запись Steam. Refresh token сервис наружу не отдаёт. */
export interface SteamAccountDto {
  id: number;
  /** Известен после первого успешного логона бота: QR-вход приносит только имя и токен. */
  steamId64: string | null;
  accountName: string | null;
  createdAtUtc: string;
  lastLogonAtUtc: string | null;
  lastError: string | null;
  hasRefreshToken: boolean;
}

/** Шаг входа: `pending`, `guard-required`, `succeeded` или `failed`. */
export type SteamLoginStatus =
  | "pending"
  | "guard-required"
  | "succeeded"
  | "failed";

export interface SteamQrStartDto {
  challengeUrl: string;
}

/**
 * Исход шага входа.
 *
 * Для `guard-required` сервис не отдаёт отдельные поля: тип кода и домен почты
 * упакованы в `message` как `codeType|emailDomain`. Разбор — в
 * `parseSteamGuardMessage` на странице, контракт здесь остаётся как есть.
 */
export interface SteamLoginStatusDto {
  status: SteamLoginStatus;
  steamId64: string | null;
  accountName: string | null;
  message: string | null;
}

export interface SteamResolveRequest {
  input: string;
}

export interface SteamCredentialsRequest {
  login: string;
  password: string;
  guardCode?: string | null;
}

export interface SteamTargetDto {
  id: number;
  streamerId: number;
  steamId64: string;
  discordUserId: string | null;
  appIds: number[];
  isEnabled: boolean;
  messageTemplate: string | null;
  sendNonJoinableLobbies: boolean;
  lastAppId: number | null;
  lastLobbyId: string | null;
  lastDestination: string | null;
  updatedAtUtc: string;
}

export interface SteamStreamerDto {
  id: number;
  twitchLogin: string;
  twitchId: string | null;
  discordGuildId: string | null;
  discordChannelId: string | null;
  isEnabled: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
  targets: SteamTargetDto[];
}

export interface SteamStreamerRequest {
  twitchLogin: string;
  twitchId?: string | null;
  discordGuildId?: string | null;
  discordChannelId?: string | null;
  isEnabled: boolean;
}

export interface SteamTargetRequest {
  steamId64: string;
  discordUserId?: string | null;
  appIds?: number[] | null;
  isEnabled: boolean;
  messageTemplate?: string | null;
  sendNonJoinableLobbies: boolean;
}

/** Результат проверки цели: код причины и текст с сервера. */
export interface SteamTargetCheckDto {
  isOk: boolean;
  code: string;
  message: string;
}

/** Живое состояние цели: `status` приходит текстом сервиса. */
export interface SteamTargetStateDto {
  targetId: number;
  steamId64: string;
  streamerTwitchLogin: string;
  appId: number | null;
  lobbyId: string | null;
  status: string;
  check?: SteamTargetCheckDto;
  updatedAtUtc: string;
}

export interface SteamSettingsDto {
  forwardLobbyInvites: boolean;
}

export interface SteamSettingsRequest {
  forwardLobbyInvites: boolean;
}

/** Снимок, который хаб присылает на подключении. */
export interface SteamSnapshotDto {
  account: SteamAccountDto | null;
  targets: SteamTargetStateDto[];
}

const unwrap = <T>(response: AxiosResponse<OperationResult<T>>): T =>
  response.data.data as T;

export class SteamApi extends HttpClient<unknown> {
  getAccount = async (
    parameters: RequestParameters = {}
  ): Promise<SteamAccountDto | null> =>
    unwrap(
      await this.request<OperationResult<SteamAccountDto | null>, unknown>({
        path: `/api/Steam/account`,
        method: "GET",
        format: "json",
        ...parameters,
      })
    );

  startQr = async (
    parameters: RequestParameters = {}
  ): Promise<SteamQrStartDto> =>
    unwrap(
      await this.request<OperationResult<SteamQrStartDto>, unknown>({
        path: `/api/Steam/account/qr`,
        method: "POST",
        format: "json",
        ...parameters,
      })
    );

  pollQr = async (
    parameters: RequestParameters = {}
  ): Promise<SteamLoginStatusDto> =>
    unwrap(
      await this.request<OperationResult<SteamLoginStatusDto>, unknown>({
        path: `/api/Steam/account/qr/poll`,
        method: "POST",
        format: "json",
        ...parameters,
      })
    );

  login = async (
    data: SteamCredentialsRequest,
    parameters: RequestParameters = {}
  ): Promise<SteamLoginStatusDto> =>
    unwrap(
      await this.request<OperationResult<SteamLoginStatusDto>, unknown>({
        path: `/api/Steam/account/credentials`,
        method: "POST",
        body: data,
        type: ContentType.Json,
        format: "json",
        ...parameters,
      })
    );

  deleteAccount = async (parameters: RequestParameters = {}): Promise<void> => {
    await this.request<OperationResult, unknown>({
      path: `/api/Steam/account`,
      method: "DELETE",
      format: "json",
      ...parameters,
    });
  };

  resolve = async (
    input: string,
    parameters: RequestParameters = {}
  ): Promise<string> =>
    unwrap(
      await this.request<OperationResult<string>, unknown>({
        path: `/api/Steam/resolve`,
        method: "POST",
        body: { input } satisfies SteamResolveRequest,
        type: ContentType.Json,
        format: "json",
        ...parameters,
      })
    );

  listStreamers = async (
    parameters: RequestParameters = {}
  ): Promise<SteamStreamerDto[]> =>
    unwrap(
      await this.request<OperationResult<SteamStreamerDto[]>, unknown>({
        path: `/api/Steam/streamers`,
        method: "GET",
        format: "json",
        ...parameters,
      })
    );

  createStreamer = async (
    data: SteamStreamerRequest,
    parameters: RequestParameters = {}
  ): Promise<SteamStreamerDto> =>
    unwrap(
      await this.request<OperationResult<SteamStreamerDto>, unknown>({
        path: `/api/Steam/streamers`,
        method: "POST",
        body: data,
        type: ContentType.Json,
        format: "json",
        ...parameters,
      })
    );

  updateStreamer = async (
    id: number,
    data: SteamStreamerRequest,
    parameters: RequestParameters = {}
  ): Promise<SteamStreamerDto> =>
    unwrap(
      await this.request<OperationResult<SteamStreamerDto>, unknown>({
        path: `/api/Steam/streamers/${id}`,
        method: "PUT",
        body: data,
        type: ContentType.Json,
        format: "json",
        ...parameters,
      })
    );

  deleteStreamer = async (
    id: number,
    parameters: RequestParameters = {}
  ): Promise<void> => {
    await this.request<OperationResult, unknown>({
      path: `/api/Steam/streamers/${id}`,
      method: "DELETE",
      format: "json",
      ...parameters,
    });
  };

  createTarget = async (
    streamerId: number,
    data: SteamTargetRequest,
    parameters: RequestParameters = {}
  ): Promise<SteamTargetDto> =>
    unwrap(
      await this.request<OperationResult<SteamTargetDto>, unknown>({
        path: `/api/Steam/streamers/${streamerId}/targets`,
        method: "POST",
        body: data,
        type: ContentType.Json,
        format: "json",
        ...parameters,
      })
    );

  updateTarget = async (
    id: number,
    data: SteamTargetRequest,
    parameters: RequestParameters = {}
  ): Promise<SteamTargetDto> =>
    unwrap(
      await this.request<OperationResult<SteamTargetDto>, unknown>({
        path: `/api/Steam/targets/${id}`,
        method: "PUT",
        body: data,
        type: ContentType.Json,
        format: "json",
        ...parameters,
      })
    );

  deleteTarget = async (
    id: number,
    parameters: RequestParameters = {}
  ): Promise<void> => {
    await this.request<OperationResult, unknown>({
      path: `/api/Steam/targets/${id}`,
      method: "DELETE",
      format: "json",
      ...parameters,
    });
  };

  inviteTarget = async (
    id: number,
    parameters: RequestParameters = {}
  ): Promise<string> =>
    unwrap(
      await this.request<OperationResult<string>, unknown>({
        path: `/api/Steam/targets/${id}/invite-friend`,
        method: "POST",
        format: "json",
        ...parameters,
      })
    );

  getSettings = async (
    parameters: RequestParameters = {}
  ): Promise<SteamSettingsDto> =>
    unwrap(
      await this.request<OperationResult<SteamSettingsDto>, unknown>({
        path: `/api/Steam/settings`,
        method: "GET",
        format: "json",
        ...parameters,
      })
    );

  updateSettings = async (
    data: SteamSettingsRequest,
    parameters: RequestParameters = {}
  ): Promise<SteamSettingsDto> =>
    unwrap(
      await this.request<OperationResult<SteamSettingsDto>, unknown>({
        path: `/api/Steam/settings`,
        method: "PUT",
        body: data,
        type: ContentType.Json,
        format: "json",
        ...parameters,
      })
    );

  getState = async (
    parameters: RequestParameters = {}
  ): Promise<SteamTargetStateDto[]> =>
    unwrap(
      await this.request<OperationResult<SteamTargetStateDto[]>, unknown>({
        path: `/api/Steam/state`,
        method: "GET",
        format: "json",
        ...parameters,
      })
    );
}

export const steamApi = new SteamApi();
