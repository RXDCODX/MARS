import axios from "axios";

import type { ApiMediaInfo } from "@/shared/api/types/data-contracts";

import { unwrapEnvelope } from "./envelope";

const API = (import.meta.env.VITE_API_BASE_URL ?? "").replace(/\/+$/, "");

/** Строка админской таблицы hello-video (ответ MARS.Twitch). */
export interface HelloVideoUser {
  id: string;
  twitchId: string;
  userLogin?: string | null;
  displayName?: string | null;
  profileImageUrl?: string | null;
  chatColor?: string | null;
  mediaInfoId: string;
  isEnabled: boolean;
  lastTimeNotif: string;
  lastAttemptAt?: string | null;
  lastAttemptStatus?: string | null;
  lastAttemptError?: string | null;
  consecutiveFailures: number;
  cooldownUntil?: string | null;
}

export interface HelloVideoCreateRequest {
  twitchId: string;
  mediaInfoId: string;
  isEnabled: boolean;
}

export interface HelloVideoUpdateRequest {
  mediaInfoId: string;
  isEnabled: boolean;
}

export interface HelloVideoTestResult {
  attemptId: string;
}

export interface TwitchUserOption {
  twitchId: string;
  userLogin: string;
  displayName: string;
  profileImageUrl?: string | null;
}

/**
 * hello-video живёт в MARS.Twitch, но клиент написан вручную: генератор
 * `build-api` пересоздаёт `http-clients` из снимка swagger, а снимок обновляется
 * с запущенного сервиса. Ручной модуль не затирается регенерацией и явно
 * перечисляет используемые поля.
 */
export const helloVideosApi = {
  list: async (signal?: AbortSignal): Promise<HelloVideoUser[]> => {
    const response = await axios.get(`${API}/api/HelloVideos`, { signal });
    return unwrapEnvelope<HelloVideoUser[]>(response.data);
  },

  create: async (request: HelloVideoCreateRequest): Promise<HelloVideoUser> => {
    const response = await axios.post(`${API}/api/HelloVideos`, request);
    return unwrapEnvelope<HelloVideoUser>(response.data);
  },

  update: async (
    id: string,
    request: HelloVideoUpdateRequest
  ): Promise<HelloVideoUser> => {
    const response = await axios.put(`${API}/api/HelloVideos/${id}`, request);
    return unwrapEnvelope<HelloVideoUser>(response.data);
  },

  remove: async (id: string): Promise<void> => {
    const response = await axios.delete(`${API}/api/HelloVideos/${id}`);
    unwrapEnvelope<boolean>(response.data);
  },

  test: async (id: string): Promise<HelloVideoTestResult> => {
    const response = await axios.post(`${API}/api/HelloVideos/${id}/test`);
    return unwrapEnvelope<HelloVideoTestResult>(response.data);
  },

  twitchUsers: async (signal?: AbortSignal): Promise<TwitchUserOption[]> => {
    const response = await axios.get(`${API}/api/TwitchUsers`, { signal });
    return unwrapEnvelope<TwitchUserOption[]>(response.data);
  },

  media: async (signal?: AbortSignal): Promise<ApiMediaInfo[]> => {
    const response = await axios.get(`${API}/api/MediaInfoApi`, { signal });
    return unwrapEnvelope<ApiMediaInfo[]>(response.data);
  },
};
