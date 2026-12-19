import { act, renderHook } from "@testing-library/react";
import type { KeyboardEvent, PointerEvent } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { usePlayerStore } from "../stores/usePlayerStore";

import { useSeekableProgress } from "./useSeekableProgress";

describe("useSeekableProgress", () => {
  const seek = vi.fn();

  beforeEach(() => {
    vi.useFakeTimers();
    seek.mockReset();
    usePlayerStore.setState({
      seekPreviewRatio: null,
      actions: {
        handlePlayPrevious: vi.fn(),
        handleTogglePlayPause: vi.fn(),
        handleStop: vi.fn(),
        handleSkip: vi.fn(),
        handleMute: vi.fn(),
        handleVolumeChange: vi.fn(),
        handleToggleVideoState: vi.fn(),
        handleSetVideoState: vi.fn(),
        handleSeek: seek,
      },
    });
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  const pointerEvent = (clientX: number) =>
    ({
      button: 0,
      pointerId: 1,
      clientX,
      preventDefault: vi.fn(),
      currentTarget: {
        getBoundingClientRect: () => ({
          left: 0,
          width: 200,
        }),
        setPointerCapture: vi.fn(),
        hasPointerCapture: () => true,
        releasePointerCapture: vi.fn(),
      },
    }) as unknown as PointerEvent<Element>;

  it("во время перетаскивания шлёт throttled seek и финальный при отпускании", () => {
    const { result } = renderHook(() => useSeekableProgress(200, () => 0));

    act(() => result.current.onPointerDown(pointerEvent(50)));
    expect(seek).toHaveBeenLastCalledWith(50);
    expect(usePlayerStore.getState().seekPreviewRatio).toBe(0.25);

    act(() => result.current.onPointerMove(pointerEvent(100)));
    expect(seek).toHaveBeenCalledTimes(1);
    expect(usePlayerStore.getState().seekPreviewRatio).toBe(0.5);

    vi.advanceTimersByTime(200);
    act(() => result.current.onPointerMove(pointerEvent(150)));
    expect(seek).toHaveBeenLastCalledWith(150);

    act(() => result.current.onPointerUp(pointerEvent(180)));
    expect(seek).toHaveBeenLastCalledWith(180);

    act(() => {
      vi.advanceTimersByTime(300);
    });
    expect(usePlayerStore.getState().seekPreviewRatio).toBeNull();
  });

  it("клавиатура перематывает на 5 секунд, Home и End", () => {
    const { result } = renderHook(() => useSeekableProgress(100, () => 0.5));
    const key = (value: string) =>
      ({
        key: value,
        preventDefault: vi.fn(),
      }) as unknown as KeyboardEvent<Element>;

    act(() => result.current.onKeyDown(key("ArrowRight")));
    expect(seek.mock.lastCall?.[0]).toBeCloseTo(55, 5);

    act(() => result.current.onKeyDown(key("ArrowLeft")));
    expect(seek.mock.lastCall?.[0]).toBeCloseTo(50, 5);

    act(() => result.current.onKeyDown(key("Home")));
    expect(seek).toHaveBeenLastCalledWith(0);

    act(() => result.current.onKeyDown(key("End")));
    expect(seek).toHaveBeenLastCalledWith(100);
  });
});
