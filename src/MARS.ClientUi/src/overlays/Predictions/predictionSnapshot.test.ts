import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { setServiceApiKey } from "@/shared/api/serviceApiKey";

import {
  CURRENT_PREDICTION_PATH,
  fetchPredictionSnapshot,
} from "./predictionSnapshot";

function jsonResponse(body: unknown, status = 200): Response {
  return {
    ok: status >= 200 && status < 300,
    status,
    json: async () => body,
  } as Response;
}

const snapshotPrediction = {
  id: "pred-1",
  title: "Кто победит?",
  phase: "active",
  startedAt: "2026-12-26T12:00:00.000Z",
  locksAt: "2026-12-26T12:01:00.000Z",
  endedAt: null,
  winningOutcomeId: null,
  outcomes: [
    { id: "out-1", title: "Да", color: "blue", channelPoints: 1200 },
    { id: "out-2", title: "Нет", color: "pink", channelPoints: 300 },
  ],
};

describe("fetchPredictionSnapshot", () => {
  const fetchMock = vi.fn();

  beforeEach(() => {
    localStorage.clear();
    fetchMock.mockReset();
    vi.stubGlobal("fetch", fetchMock);
  });

  afterEach(() => {
    localStorage.clear();
    vi.unstubAllGlobals();
  });

  it("GETs the gateway path and parses the prediction", async () => {
    fetchMock.mockResolvedValue(
      jsonResponse({ prediction: snapshotPrediction })
    );

    await expect(fetchPredictionSnapshot()).resolves.toEqual({
      status: "ok",
      prediction: snapshotPrediction,
    });
    expect(fetchMock).toHaveBeenCalledWith(CURRENT_PREDICTION_PATH, {
      method: "GET",
      headers: { Accept: "application/json" },
      signal: undefined,
    });
  });

  it("passes the service API key using shared plumbing", async () => {
    const controller = new AbortController();
    setServiceApiKey("  secret-key ");
    fetchMock.mockResolvedValue(jsonResponse({ prediction: null }));

    await expect(fetchPredictionSnapshot(controller.signal)).resolves.toEqual({
      status: "ok",
      prediction: null,
    });
    expect(fetchMock).toHaveBeenCalledWith(CURRENT_PREDICTION_PATH, {
      method: "GET",
      headers: {
        Accept: "application/json",
        "X-Api-Key": "secret-key",
      },
      signal: controller.signal,
    });
  });

  it("treats HTTP failures such as 503 as failed", async () => {
    fetchMock.mockResolvedValue(jsonResponse({ prediction: null }, 503));

    await expect(fetchPredictionSnapshot()).resolves.toEqual({
      status: "failed",
    });
  });

  it("returns failed on network rejection and invalid JSON", async () => {
    fetchMock.mockRejectedValueOnce(new TypeError("network down"));
    await expect(fetchPredictionSnapshot()).resolves.toEqual({
      status: "failed",
    });

    fetchMock.mockResolvedValueOnce({
      ok: true,
      status: 200,
      json: async () => {
        throw new SyntaxError("bad json");
      },
    } as unknown as Response);
    await expect(fetchPredictionSnapshot()).resolves.toEqual({
      status: "failed",
    });
  });

  it("treats a body without the prediction field as failed", async () => {
    fetchMock.mockResolvedValueOnce(jsonResponse({}));
    await expect(fetchPredictionSnapshot()).resolves.toEqual({
      status: "failed",
    });
  });

  it("returns an ok-null snapshot for an explicit null prediction", async () => {
    fetchMock.mockResolvedValueOnce(jsonResponse({ prediction: null }));
    await expect(fetchPredictionSnapshot()).resolves.toEqual({
      status: "ok",
      prediction: null,
    });
  });

  it("treats a malformed non-null prediction or invalid envelope as failed", async () => {
    const invalidBodies: unknown[] = [
      { prediction: undefined },
      { prediction: [] },
      { prediction: "prediction" },
      { prediction: {} },
      { prediction: { ...snapshotPrediction, phase: "unknown" } },
      { prediction: { ...snapshotPrediction, outcomes: [] } },
      null,
      [],
    ];

    for (const body of invalidBodies) {
      fetchMock.mockResolvedValueOnce(jsonResponse(body));
      await expect(fetchPredictionSnapshot()).resolves.toEqual({
        status: "failed",
      });
    }
  });
});
