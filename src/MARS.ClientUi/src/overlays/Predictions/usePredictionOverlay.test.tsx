import { act, cleanup, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { FakeHubAdapter } from "@/shared/api/realtime/FakeHubAdapter";
import {
  buildOverlayBusHandlers,
  resetOverlayEventBus,
} from "@/shared/api/realtime/overlayEventBus";
import { useOverlayHubStore } from "@/shared/stores/overlayHubStore";

import type { PredictionState } from "./types";

const soundMocks = vi.hoisted(() => ({
  playPredictionCue: vi.fn(),
}));
const snapshotMocks = vi.hoisted(() => ({
  fetchPredictionSnapshot: vi.fn(),
}));

vi.mock("./sound", () => ({
  playPredictionCue: soundMocks.playPredictionCue,
  stopPredictionSound: vi.fn(),
  preloadPredictionCues: vi.fn(),
}));

vi.mock("./predictionSnapshot", () => ({
  fetchPredictionSnapshot: snapshotMocks.fetchPredictionSnapshot,
}));

import { usePredictionOverlay } from "./usePredictionOverlay";

const NOW = Date.parse("2026-12-26T12:00:00.000Z");

function prediction(overrides: Partial<PredictionState> = {}): PredictionState {
  return {
    id: "pred-1",
    title: "Кто победит?",
    phase: "active",
    startedAt: "2026-12-26T12:00:00.000Z",
    locksAt: "2026-12-26T12:00:06.000Z",
    endedAt: null,
    winningOutcomeId: null,
    outcomes: [
      { id: "out-1", title: "Да", color: "blue", channelPoints: 100 },
      { id: "out-2", title: "Нет", color: "pink", channelPoints: 50 },
    ],
    ...overrides,
  };
}

function deferred<T>() {
  let resolve!: (value: T) => void;
  let reject!: (reason?: unknown) => void;
  const promise = new Promise<T>((res, rej) => {
    resolve = res;
    reject = rej;
  });

  return { promise, resolve, reject };
}

async function flushPromises() {
  await act(async () => {
    await Promise.resolve();
    await Promise.resolve();
  });
}

describe("usePredictionOverlay", () => {
  let adapter: FakeHubAdapter;

  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(NOW);
    resetOverlayEventBus();
    soundMocks.playPredictionCue.mockReset();
    snapshotMocks.fetchPredictionSnapshot.mockReset();
    snapshotMocks.fetchPredictionSnapshot.mockResolvedValue({
      status: "ok",
      prediction: null,
    });
    useOverlayHubStore.setState({ status: "idle", isConnected: false });
    adapter = new FakeHubAdapter();
    adapter.connect(buildOverlayBusHandlers());
  });

  afterEach(() => {
    cleanup();
    resetOverlayEventBus();
    useOverlayHubStore.setState({ status: "idle", isConnected: false });
    vi.clearAllTimers();
    vi.useRealTimers();
  });

  it("loads the mount snapshot without sound and ticks the active countdown", async () => {
    snapshotMocks.fetchPredictionSnapshot.mockResolvedValue({
      status: "ok",
      prediction: prediction(),
    });

    const { result } = renderHook(() => usePredictionOverlay());
    await flushPromises();

    expect(result.current).toEqual({
      prediction: prediction(),
      display: "active",
      secondsRemaining: 6,
      winnerOutcomeId: null,
    });
    expect(soundMocks.playPredictionCue).not.toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(1000);
    });

    expect(result.current?.secondsRemaining).toBe(5);

    act(() => {
      vi.advanceTimersByTime(10_000);
    });

    expect(result.current?.display).toBe("active");
    expect(result.current?.secondsRemaining).toBe(0);
  });

  it("plays live start, lock and win cues; ignores progress and late progress", async () => {
    const { result } = renderHook(() => usePredictionOverlay());
    await flushPromises();

    expect(result.current).toBeNull();

    act(() => {
      adapter.emit("Prediction", prediction());
    });

    expect(result.current?.display).toBe("active");
    expect(soundMocks.playPredictionCue.mock.calls).toEqual([["start"]]);

    const progressed = {
      ...prediction(),
      outcomes: [
        { ...prediction().outcomes[0], channelPoints: 400 },
        { ...prediction().outcomes[1], channelPoints: 50 },
      ],
    };

    act(() => {
      adapter.emit("Prediction", progressed);
    });

    expect(result.current?.prediction.outcomes[0].channelPoints).toBe(400);
    expect(soundMocks.playPredictionCue.mock.calls).toEqual([["start"]]);

    act(() => {
      adapter.emit("Prediction", prediction({ phase: "locked" }));
    });

    expect(result.current?.display).toBe("locked");
    expect(result.current?.secondsRemaining).toBeNull();
    expect(soundMocks.playPredictionCue.mock.calls).toEqual([
      ["start"],
      ["lock"],
    ]);

    act(() => {
      adapter.emit("Prediction", progressed);
    });

    expect(result.current?.display).toBe("locked");
    expect(soundMocks.playPredictionCue.mock.calls).toEqual([
      ["start"],
      ["lock"],
    ]);

    act(() => {
      adapter.emit(
        "Prediction",
        prediction({
          phase: "resolved",
          winningOutcomeId: "out-2",
          endedAt: "2026-12-26T12:00:10.000Z",
        })
      );
    });

    expect(result.current?.display).toBe("result");
    expect(result.current?.winnerOutcomeId).toBe("out-2");
    expect(result.current?.secondsRemaining).toBeNull();
    expect(soundMocks.playPredictionCue.mock.calls).toEqual([
      ["start"],
      ["lock"],
      ["win"],
    ]);

    act(() => {
      vi.advanceTimersByTime(4999);
    });
    expect(result.current?.display).toBe("result");

    act(() => {
      vi.advanceTimersByTime(1);
    });
    expect(result.current).toBeNull();
  });

  it("hides canceled immediately with cancel cue and stays terminal", async () => {
    const { result } = renderHook(() => usePredictionOverlay());
    await flushPromises();

    act(() => {
      adapter.emit("Prediction", prediction());
    });
    act(() => {
      adapter.emit(
        "Prediction",
        prediction({
          phase: "canceled",
          endedAt: "2026-12-26T12:00:05.000Z",
        })
      );
    });

    expect(result.current).toBeNull();
    expect(soundMocks.playPredictionCue.mock.calls).toEqual([
      ["start"],
      ["cancel"],
    ]);

    act(() => {
      adapter.emit("Prediction", prediction());
    });

    expect(result.current).toBeNull();
    expect(soundMocks.playPredictionCue.mock.calls).toEqual([
      ["start"],
      ["cancel"],
    ]);
  });

  it("replaces a result with a new prediction during the 5s window", async () => {
    const { result } = renderHook(() => usePredictionOverlay());
    await flushPromises();

    act(() => {
      adapter.emit(
        "Prediction",
        prediction({ phase: "resolved", winningOutcomeId: "out-1" })
      );
    });

    expect(result.current?.display).toBe("result");

    act(() => {
      vi.advanceTimersByTime(1000);
    });
    act(() => {
      adapter.emit(
        "Prediction",
        prediction({
          id: "pred-2",
          title: "Следующий прогноз",
          phase: "active",
        })
      );
    });

    expect(result.current?.prediction.id).toBe("pred-2");
    expect(result.current?.display).toBe("active");
    expect(soundMocks.playPredictionCue.mock.calls).toEqual([
      ["win"],
      ["start"],
    ]);

    act(() => {
      vi.advanceTimersByTime(5000);
    });
    expect(result.current?.prediction.id).toBe("pred-2");
    expect(result.current?.display).toBe("active");
  });

  it("keeps live state when an in-flight snapshot resolves later", async () => {
    const pending = deferred<{
      status: "ok";
      prediction: PredictionState;
    }>();
    snapshotMocks.fetchPredictionSnapshot.mockReturnValue(pending.promise);

    const { result } = renderHook(() => usePredictionOverlay());
    expect(snapshotMocks.fetchPredictionSnapshot).toHaveBeenCalledTimes(1);

    act(() => {
      adapter.emit(
        "Prediction",
        prediction({
          outcomes: [
            { ...prediction().outcomes[0], channelPoints: 900 },
            { ...prediction().outcomes[1], channelPoints: 100 },
          ],
        })
      );
    });

    expect(result.current?.prediction.outcomes[0].channelPoints).toBe(900);

    pending.resolve({
      status: "ok",
      prediction: prediction(),
    });
    await flushPromises();

    expect(result.current?.prediction.outcomes[0].channelPoints).toBe(900);
    expect(soundMocks.playPredictionCue.mock.calls).toEqual([["start"]]);
  });

  it("fetches a reconnect snapshot without sound and applies it", async () => {
    useOverlayHubStore.setState({ status: "connected", isConnected: true });
    snapshotMocks.fetchPredictionSnapshot
      .mockResolvedValueOnce({ status: "ok", prediction: prediction() })
      .mockResolvedValueOnce({
        status: "ok",
        prediction: prediction({ phase: "locked" }),
      });

    const { result } = renderHook(() => usePredictionOverlay());
    await flushPromises();

    expect(result.current?.display).toBe("active");
    expect(snapshotMocks.fetchPredictionSnapshot).toHaveBeenCalledTimes(1);

    act(() => {
      useOverlayHubStore.setState({
        status: "disconnected",
        isConnected: false,
      });
    });
    act(() => {
      useOverlayHubStore.setState({ status: "connected", isConnected: true });
    });
    await flushPromises();

    expect(snapshotMocks.fetchPredictionSnapshot).toHaveBeenCalledTimes(2);
    expect(result.current?.display).toBe("locked");
    expect(soundMocks.playPredictionCue).not.toHaveBeenCalled();
  });

  it("swallows failed snapshot fetches and keeps live state", async () => {
    snapshotMocks.fetchPredictionSnapshot.mockRejectedValueOnce(
      new Error("network down")
    );

    const { result } = renderHook(() => usePredictionOverlay());
    await flushPromises();

    expect(result.current).toBeNull();

    act(() => {
      adapter.emit("Prediction", prediction());
    });
    expect(result.current?.display).toBe("active");

    snapshotMocks.fetchPredictionSnapshot.mockRejectedValueOnce(
      new Error("still offline")
    );
    act(() => {
      useOverlayHubStore.setState({ status: "connected", isConnected: true });
    });
    await flushPromises();

    expect(result.current?.display).toBe("active");
    expect(result.current?.prediction.id).toBe("pred-1");
  });

  it("handles a failed snapshot result without clearing live state", async () => {
    snapshotMocks.fetchPredictionSnapshot.mockResolvedValueOnce({
      status: "failed",
    });

    const { result } = renderHook(() => usePredictionOverlay());
    await flushPromises();

    expect(result.current).toBeNull();

    act(() => {
      adapter.emit("Prediction", prediction());
    });

    snapshotMocks.fetchPredictionSnapshot.mockResolvedValueOnce({
      status: "failed",
    });
    act(() => {
      useOverlayHubStore.setState({ status: "connected", isConnected: true });
    });
    await flushPromises();

    expect(result.current?.display).toBe("active");
    expect(soundMocks.playPredictionCue.mock.calls).toEqual([["start"]]);
  });

  it("keeps a live locked prediction when a malformed snapshot fails", async () => {
    const { result } = renderHook(() => usePredictionOverlay());
    await flushPromises();

    act(() => {
      adapter.emit("Prediction", prediction());
    });
    act(() => {
      adapter.emit("Prediction", prediction({ phase: "locked" }));
    });

    expect(result.current?.display).toBe("locked");

    snapshotMocks.fetchPredictionSnapshot.mockResolvedValueOnce({
      status: "failed",
    });
    act(() => {
      useOverlayHubStore.setState({ status: "connected", isConnected: true });
    });
    await flushPromises();

    expect(snapshotMocks.fetchPredictionSnapshot).toHaveBeenCalledTimes(2);
    expect(result.current?.display).toBe("locked");
    expect(result.current?.prediction.id).toBe("pred-1");
  });
});
