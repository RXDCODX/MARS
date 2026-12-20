import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { useTrackProgress } from "./useTrackProgress";

let now = 1_000_000;
let rafCallback: FrameRequestCallback | null = null;
let rafId = 0;
let cancelAnimationFrameMock: ReturnType<typeof vi.fn>;

const runFrame = (time: number) => {
  const callback = rafCallback;
  rafCallback = null;
  callback?.(time);
};

beforeEach(() => {
  now = 1_000_000;
  rafCallback = null;
  rafId = 0;
  vi.spyOn(Date, "now").mockImplementation(() => now);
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

describe("useTrackProgress", () => {
  it("без трека и при некорректном значении возвращает 0", () => {
    const { result } = renderHook(() =>
      useTrackProgress({
        durationSec: 0,
        isPlaying: true,
        initialProgress: "PT10S",
      })
    );

    expect(result.current).toBe(0);

    const { result: invalid } = renderHook(() =>
      useTrackProgress({
        durationSec: 100,
        isPlaying: false,
        trackId: "track-bad",
        initialProgress: 123 as never,
      })
    );

    expect(invalid.current).toBe(0);
  });

  it("идёт от серверного прогресса и доверяет ему не больше 0.5 с вперёд", () => {
    const onFrame = vi.fn();
    const { result } = renderHook(() =>
      useTrackProgress({
        durationSec: 100,
        isPlaying: true,
        trackId: "track-play",
        initialProgress: "PT10S",
        onFrame,
      })
    );

    expect(result.current).toBeCloseTo(0.1);
    expect(onFrame).toHaveBeenCalledWith(0.1);

    now += 2000;
    act(() => runFrame(now));

    expect(onFrame.mock.calls.at(-1)?.[0]).toBeCloseTo(0.105);
    expect(result.current).toBeCloseTo(0.105);
  });

  it("замирает через 0.5 с и откатывается к меньшему подтверждённому значению", () => {
    const { result, rerender } = renderHook(
      (properties: Parameters<typeof useTrackProgress>[0]) =>
        useTrackProgress(properties),
      {
        initialProps: {
          durationSec: 100,
          isPlaying: true,
          trackId: "track-trust",
          initialProgress: "PT10S",
        },
      }
    );

    now += 600;
    act(() => runFrame(now));
    expect(result.current).toBeCloseTo(0.105);

    now += 2000;
    act(() => runFrame(now));
    expect(result.current).toBeCloseTo(0.105);

    rerender({
      durationSec: 100,
      isPlaying: true,
      trackId: "track-trust",
      initialProgress: "0:10.2",
    });
    expect(result.current).toBeCloseTo(0.102);

    now += 200;
    act(() => runFrame(now));
    expect(result.current).toBeCloseTo(0.104);
  });

  it("на паузе замирает и не запускает кадр", () => {
    const onFrame = vi.fn();
    const { result, rerender } = renderHook(
      (properties: Parameters<typeof useTrackProgress>[0]) =>
        useTrackProgress(properties),
      {
        initialProps: {
          durationSec: 100,
          isPlaying: true,
          trackId: "track-pause",
          initialProgress: "PT20S",
          onFrame,
        },
      }
    );

    now += 1000;
    act(() => runFrame(now));
    expect(result.current).toBeCloseTo(0.205);

    rerender({
      durationSec: 100,
      isPlaying: false,
      trackId: "track-pause",
      initialProgress: "PT20S",
      onFrame,
    });

    const frozen = result.current;
    expect(frozen).toBeCloseTo(0.205);

    now += 5000;
    act(() => runFrame(now));
    expect(result.current).toBeCloseTo(frozen);
    expect(onFrame).toHaveBeenLastCalledWith(frozen);
  });

  it("при перемотке синхронизируется с новым серверным прогрессом", () => {
    const { result, rerender } = renderHook(
      (properties: Parameters<typeof useTrackProgress>[0]) =>
        useTrackProgress(properties),
      {
        initialProps: {
          durationSec: 100,
          isPlaying: true,
          trackId: "track-seek",
          initialProgress: "PT10S",
        },
      }
    );

    now += 1000;
    act(() => runFrame(now));

    rerender({
      durationSec: 100,
      isPlaying: true,
      trackId: "track-seek",
      initialProgress: "PT60S",
    });

    expect(result.current).toBeCloseTo(0.6);

    now += 1000;
    act(() => runFrame(now));
    expect(result.current).toBeCloseTo(0.605);
  });

  it("новое подтверждение сдвигает опору и не дёргает полосу назад", () => {
    const { result, rerender } = renderHook(
      (properties: Parameters<typeof useTrackProgress>[0]) =>
        useTrackProgress(properties),
      {
        initialProps: {
          durationSec: 100,
          isPlaying: true,
          trackId: "track-drift",
          initialProgress: "PT10S",
        },
      }
    );

    now += 1000;
    act(() => runFrame(now));
    expect(result.current).toBeCloseTo(0.105);

    now += 1000;
    rerender({
      durationSec: 100,
      isPlaying: true,
      trackId: "track-drift",
      initialProgress: "PT11S",
    });

    expect(result.current).toBeCloseTo(0.11);
  });

  it("продолжает с замороженной позиции после снятия паузы", () => {
    const { result, rerender } = renderHook(
      (properties: Parameters<typeof useTrackProgress>[0]) =>
        useTrackProgress(properties),
      {
        initialProps: {
          durationSec: 10,
          isPlaying: true,
          trackId: "track-resume",
          initialProgress: "PT1S",
        },
      }
    );

    now += 2000;
    act(() => runFrame(now));
    expect(result.current).toBeCloseTo(0.15);

    rerender({
      durationSec: 10,
      isPlaying: false,
      trackId: "track-resume",
      initialProgress: "PT1S",
    });

    now += 5000;
    rerender({
      durationSec: 10,
      isPlaying: true,
      trackId: "track-resume",
      initialProgress: "PT1S",
    });

    expect(result.current).toBeCloseTo(0.15);
    now += 1000;
    act(() => runFrame(now));
    expect(result.current).toBeCloseTo(0.2);
  });

  it("при смене трека сбрасывается на его начальный прогресс и отменяет кадр при размонтировании", () => {
    const { result, rerender, unmount } = renderHook(
      (properties: Parameters<typeof useTrackProgress>[0]) =>
        useTrackProgress(properties),
      {
        initialProps: {
          durationSec: 100,
          isPlaying: true,
          trackId: "track-a",
          initialProgress: "PT50S",
        },
      }
    );

    expect(result.current).toBeCloseTo(0.5);

    rerender({
      durationSec: 100,
      isPlaying: true,
      trackId: "track-b",
      initialProgress: "PT5S",
    });

    expect(result.current).toBeCloseTo(0.05);

    unmount();
    expect(cancelAnimationFrameMock).toHaveBeenCalled();
  });
});
