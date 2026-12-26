import { getApiBaseUrl } from "@/shared/api/api-config";
import {
  getServiceApiKey,
  SERVICE_API_KEY_HEADER,
  shouldAttachServiceApiKey,
} from "@/shared/api/serviceApiKey";

import { parsePredictionSnapshot, type PredictionState } from "./types";

export const CURRENT_PREDICTION_PATH = "/api/Twitch/predictions/current";

export type PredictionSnapshotResult =
  | { status: "ok"; prediction: PredictionState | null }
  | { status: "failed" };

export async function fetchPredictionSnapshot(
  signal?: AbortSignal
): Promise<PredictionSnapshotResult> {
  const headers: Record<string, string> = { Accept: "application/json" };
  const apiKey = getServiceApiKey();

  if (apiKey !== null && shouldAttachServiceApiKey(CURRENT_PREDICTION_PATH)) {
    headers[SERVICE_API_KEY_HEADER] = apiKey;
  }

  const baseUrl = getApiBaseUrl().replace(/\/+$/, "");

  try {
    const response = await fetch(`${baseUrl}${CURRENT_PREDICTION_PATH}`, {
      method: "GET",
      headers,
      signal,
    });

    if (!response.ok) {
      return { status: "failed" };
    }

    const payload: unknown = await response.json();

    if (
      payload === null ||
      typeof payload !== "object" ||
      Array.isArray(payload) ||
      !("prediction" in payload)
    ) {
      return { status: "failed" };
    }

    return { status: "ok", prediction: parsePredictionSnapshot(payload) };
  } catch {
    return { status: "failed" };
  }
}
