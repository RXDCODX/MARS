import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { useTrackProgress } from "./useTrackProgress";

let now = 1_000_000;
let rafCallback: FrameRequestCallback | null = null;
let rafId = 0;
let cancelAnimationFrameMock: ReturnType<typeof vi.fn>;

const runFrame = () => {
  const callback = rafCallback;
  rafCallback = null;
  callback?.(0);
};

beforeEach(() => {
  now = 1_000_000;
  rafCallback = null;
  rafId = 0;
  vi.spyOn(Date, "now").mockImplementation(() => now);
  vi.spyOn(console, "log").mockImplementation(() => {});
  cancelAnimationFrameMock = vi.fn();
  vi.stubGlobal(
    "requestAnimationFrame",
    vi.fn((callback: FrameRequestCallback) => {
      rafCallback = callback;
      rafId += 1;
      return rafId;
    })
  );
  vi.stubGlobal("cancelAnimationFrame", cancelAnimationFrameMock);
});

afterEach(() => {
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
});

describe("useTrackProgress branches", () => {
  it("парсинг не-строкового initialProgress попадает в catch и даёт 0", () => {
    const { result } = renderHook(() =>
      useTrackProgress({
        durationSec: 100,
        isPlaying: false,
        trackId: "track-bad",
        // duration.match у числа отсутствует — TypeError уходит в catch.
        initialProgress: 123 as never,
      })
    );
    expect(result.current).toBe(0);
  });

  it("значительный прыжок прогресса синхронизируется при игре", () => {
    const { result, rerender } = renderHook(
      (properties: Parameters<typeof useTrackProgress>[0]) =>
        useTrackProgress(properties),
      {
        initialProps: {
          durationSec: 100,
          isPlaying: true,
          trackId: "track-sync",
          initialProgress: "PT10S",
        },
      }
    );
    expect(result.current).toBeCloseTo(0.1);

    rerender({
      durationSec: 100,
      isPlaying: true,
      trackId: "track-sync",
      initialProgress: "PT50S",
    });

    expect(console.log).toHaveBeenCalledWith(
      expect.stringContaining("PROGRESS CHANGE"),
      expect.anything()
    );
    expect(console.log).toHaveBeenCalledWith(
      expect.stringContaining("SYNCING PROGRESS"),
      expect.anything()
    );
    expect(result.current).toBeCloseTo(0.5);
  });

  it("незначительное изменение (>0.01, но не резкое) только обновляет отслеживание", () => {
    const { result, rerender } = renderHook(
      (properties: Parameters<typeof useTrackProgress>[0]) =>
        useTrackProgress(properties),
      {
        initialProps: {
          durationSec: 50,
          isPlaying: false,
          trackId: "track-small",
          initialProgress: "PT5S",
        },
      }
    );
    expect(result.current).toBeCloseTo(0.1);

    // diff = 0.75/50 = 0.015: больше 0.01 (лог и else-if), но меньше
    // порога резкого изменения 1/50 = 0.02 — синхронизации нет.
    rerender({
      durationSec: 50,
      isPlaying: false,
      trackId: "track-small",
      initialProgress: "PT5.75S",
    });

    expect(result.current).toBeCloseTo(0.1);
  });

  it("пауза и продолжение сдвигают startTime на длительность паузы", () => {
    const { result, rerender } = renderHook(
      (properties: Parameters<typeof useTrackProgress>[0]) =>
        useTrackProgress(properties),
      {
        initialProps: {
          durationSec: 10,
          isPlaying: true,
          trackId: "track-pause",
          initialProgress: "PT1S",
        },
      }
    );

    now += 2000;
    act(() => {
      runFrame();
    });
    expect(result.current).toBeCloseTo(0.3);

    rerender({
      durationSec: 10,
      isPlaying: false,
      trackId: "track-pause",
      initialProgress: "PT1S",
    });

    now += 5000;
    rerender({
      durationSec: 10,
      isPlaying: true,
      trackId: "track-pause",
      initialProgress: "PT1S",
    });

    expect(console.log).toHaveBeenCalledWith(
      expect.stringContaining("TRACK RESUMED"),
      expect.anything()
    );
    // После resume кадр через 0 мс не должен уводить прогресс назад к 0.8:
    // startTime сдвинулся на 5 с паузы, прошло те же 3 с трека.
    act(() => {
      runFrame();
    });
    expect(result.current).toBeCloseTo(0.3, 1);
  });

  it("прогресс 99%+ логируется, размонтирование отменяет кадр", () => {
    const { result, unmount } = renderHook(() =>
      useTrackProgress({
        durationSec: 10,
        isPlaying: true,
        trackId: "track-end",
        initialProgress: "PT10S",
      })
    );
    expect(result.current).toBe(1);
    expect(console.log).toHaveBeenCalledWith(
      expect.stringContaining("PROGRESS 99%+"),
      expect.anything()
    );

    unmount();
    expect(cancelAnimationFrameMock).toHaveBeenCalled();
  });

  it("без трека прогресс сбрасывается в 0", () => {
    const { result, rerender } = renderHook(
      (properties: Parameters<typeof useTrackProgress>[0]) =>
        useTrackProgress(properties),
      {
        initialProps: {
          durationSec: 10,
          isPlaying: false,
          trackId: "track-once",
          initialProgress: "PT5S",
        } as Parameters<typeof useTrackProgress>[0],
      }
    );
    expect(result.current).toBeCloseTo(0.5);

    rerender({
      durationSec: 10,
      isPlaying: false,
      initialProgress: "PT5S",
    });
    expect(result.current).toBe(0);
  });
});
