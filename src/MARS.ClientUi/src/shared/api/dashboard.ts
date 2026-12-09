import axios from "axios";

import { unwrapEnvelope } from "./envelope";

const API = (import.meta.env.VITE_API_BASE_URL ?? "").replace(/\/+$/, "");

export interface DashboardService {
  name: string;
  displayName: string;
  status: string;
  cpuPercent?: number | null;
  memoryBytes?: number | null;
  gcHeapBytes?: number | null;
  threadsCount?: number | null;
  uptimeSeconds?: number | null;
}

export interface DashboardInfra {
  name: string;
  status: string;
  latencyMs?: number | null;
  detail?: string | null;
}

export interface DashboardOverview {
  services: DashboardService[];
  infrastructure: DashboardInfra[];
  activeAlerts: number | null;
  metricsAvailable: boolean;
  connections: Record<string, boolean>;
  generatedAtUtc?: string;
  warnings?: string[];
}

export const dashboardApi = {
  overview: async (signal?: AbortSignal): Promise<DashboardOverview> => {
    const response = await axios.get(`${API}/api/Dashboard/overview`, { signal });
    return unwrapEnvelope<DashboardOverview>(response.data);
  },
};
