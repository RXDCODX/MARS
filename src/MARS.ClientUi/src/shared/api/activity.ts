import axios from "axios";

import { unwrapEnvelope } from "./envelope";

const API = (import.meta.env.VITE_API_BASE_URL ?? "").replace(/\/+$/, "");

export interface BusinessActivity {
  occurredAtUtc: string;
  level: string;
  service: string;
  activityType?: string | null;
  category?: string | null;
  platform?: string | null;
  outcome?: string | null;
  actorDisplayName?: string | null;
  message: string;
  rawMessage?: string | null;
}

export interface ActivityQuery {
  hours?: number;
  service?: string;
  type?: string;
  category?: string;
  platform?: string;
  outcome?: string;
  search?: string;
  limit?: number;
}

export const activityApi = {
  list: async (
    query: ActivityQuery = {},
    signal?: AbortSignal
  ): Promise<BusinessActivity[]> => {
    const response = await axios.get(`${API}/api/Dashboard/activities`, {
      params: query,
      signal,
    });
    return unwrapEnvelope<BusinessActivity[]>(response.data);
  },

  preview: async (signal?: AbortSignal): Promise<BusinessActivity[]> =>
    activityApi.list({ hours: 24, limit: 10 }, signal),
};
