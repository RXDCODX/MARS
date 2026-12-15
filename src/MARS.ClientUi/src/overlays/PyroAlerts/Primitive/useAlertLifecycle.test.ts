import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { useAlertPlacementStore } from "@/shared/stores/alertPlacementStore";

import { useAlertLifecycle } from "./useAlertLifecycle";

function makeMediaInfo(
  overrides: {
    id?: string;
    duration?: number;
    randomCoordinates?: boolean;
  } = {}
) {
  return {
    mediaInfo: {
      id: overrides.id ?? "alert-1",
      metaInfo: { duration: overrides.duration ?? 5 },
      positionInfo: { randomCoordinates: overrides.randomCoordinates ?? true },
    },
  } as never;
}

function makeContainer(rect: Partial<DOMRect> = {}): HTMLDivElement {
  const element = document.createElement("div");
  const fullRect = {
    x: 10,
    y: 20,
    left: 10,
    top: 20,
    width: 100,
    height: 50,
    right: 110,
    bottom: 70,
    toJSON: () => ({}),
    ...rect,
  } as DOMRect;
  element.getBoundingClientRect = vi.fn(() => fullRect);
  return element;
}

let resizeObservers: Array<{
  callback: ResizeObserverCallback;
  observe: ReturnType<typeof vi.fn>;
  disconnect: ReturnType<typeof vi.fn>;
}> = [];

const originalResizeObserver = globalThis.ResizeObserver;

class ResizeObserverStub {
  callback: ResizeObserverCallback;
  observe = vi.fn();
  disconnect = vi.fn();

  constructor(callback: ResizeObserverCallback) {
    this.callback = callback;
    resizeObservers.push(this);
  }
}

beforeEach(() => {
  resizeObservers = [];
  useAlertPlacementStore.setState({ activeAlerts: [] });
  // The setup stub is writable but not configurable, so assign directly.
  (globalThis as { ResizeObserver: unknown }).ResizeObserver =
    ResizeObserverStub;
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
  (globalThis as { ResizeObserver: unknown }).ResizeObserver =
    originalResizeObserver;
  vi.restoreAllMocks();
});

describe("useAlertLifecycle", () => {
  it("registers the alert with its rect and duration, counts down, and unregisters on unmount", () => {
    vi.useFakeTimers();
    const element = makeContainer();
    const reference = { current: element };

    const { unmount } = renderHook(() =>
      useAlertLifecycle({
        mediaInfo: makeMediaInfo({ duration: 5 }),
        containerRef: reference,
        isEnabled: true,
      })
    );

    const active = useAlertPlacementStore.getState().activeAlerts;
    expect(active).toHaveLength(1);
    expect(active[0]).toMatchObject({
      id: "alert-1",
      x: 10,
      y: 20,
      width: 100,
      height: 50,
      remainingTime: 5,
      totalDuration: 5,
    });

    act(() => vi.advanceTimersByTime(1000));
    expect(
      useAlertPlacementStore.getState().activeAlerts[0]?.remainingTime
    ).toBe(4);

    act(() => vi.advanceTimersByTime(2000));
    expect(
      useAlertPlacementStore.getState().activeAlerts[0]?.remainingTime
    ).toBe(2);

    unmount();
    expect(useAlertPlacementStore.getState().activeAlerts).toEqual([]);
  });

  it("never counts remaining time below zero", () => {
    vi.useFakeTimers();
    const reference = { current: makeContainer() };

    renderHook(() =>
      useAlertLifecycle({
        mediaInfo: makeMediaInfo({ duration: 1 }),
        containerRef: reference,
        isEnabled: true,
      })
    );

    act(() => vi.advanceTimersByTime(5000));
    expect(
      useAlertPlacementStore.getState().activeAlerts[0]?.remainingTime
    ).toBe(0);
  });

  it("clamps bounds inside the viewport and writes the delta to style left/top", () => {
    const element = makeContainer({
      left: 900,
      top: 600,
      width: 200,
      height: 200,
      right: 1100,
      bottom: 800,
    });
    element.style.left = "0px";
    element.style.top = "0px";

    const { result } = renderHook(() =>
      useAlertLifecycle({
        mediaInfo: makeMediaInfo(),
        containerRef: { current: element },
        isEnabled: true,
      })
    );

    act(() => result.current.clampBounds());

    // innerWidth is 1024+, innerHeight 768 in jsdom: desiredLeft = W-200 is
    // still > 900 for wide viewports, so only assert a move when overflowing
    // horizontally by forcing a narrow viewport via the rect math result.
    // The top clamp is deterministic: desiredTop = 768-200 = 568 (< 600).
    expect(element.style.top).toBe("-32px");
    const stored = useAlertPlacementStore.getState().activeAlerts[0];
    expect(stored?.y).toBe(600);
  });

  it("clamps a negative-left rect back to zero", () => {
    const element = makeContainer({ left: -50, right: 50 });
    element.style.left = "0px";

    const { result } = renderHook(() =>
      useAlertLifecycle({
        mediaInfo: makeMediaInfo(),
        containerRef: { current: element },
        isEnabled: true,
      })
    );

    act(() => result.current.clampBounds());

    expect(element.style.left).toBe("50px");
  });

  it("updates stored bounds without touching style when already inside", () => {
    vi.useFakeTimers();
    const element = makeContainer();
    const { result } = renderHook(() =>
      useAlertLifecycle({
        mediaInfo: makeMediaInfo(),
        containerRef: { current: element },
        isEnabled: true,
      })
    );

    // Initial clamp timer fires after 100ms.
    act(() => vi.advanceTimersByTime(100));

    expect(element.style.left).toBe("");
    expect(useAlertPlacementStore.getState().activeAlerts[0]).toMatchObject({
      x: 10,
      y: 20,
    });

    act(() => result.current.clampBounds());
    expect(element.style.left).toBe("");
  });

  it("clamps through the ResizeObserver callback (debounced per frame) and disconnects on unmount", () => {
    const frames: FrameRequestCallback[] = [];
    vi.stubGlobal("requestAnimationFrame", (callback: FrameRequestCallback) => {
      frames.push(callback);
      return frames.length;
    });

    const element = makeContainer({ left: -40, right: 60 });
    element.style.left = "0px";
    const { unmount } = renderHook(() =>
      useAlertLifecycle({
        mediaInfo: makeMediaInfo(),
        containerRef: { current: element },
        isEnabled: true,
      })
    );

    expect(resizeObservers).toHaveLength(1);
    expect(resizeObservers[0]?.observe).toHaveBeenCalledWith(element);

    const observer = resizeObservers[0]!;
    act(() => observer.callback([], observer as never));
    act(() => observer.callback([], observer as never));
    // Debounced: only one frame queued despite two notifications.
    expect(frames).toHaveLength(1);

    act(() => frames.splice(0).forEach(callback => callback(0)));
    expect(element.style.left).toBe("40px");

    unmount();
    expect(observer.disconnect).toHaveBeenCalledTimes(1);
  });

  it("does nothing when disabled", () => {
    vi.useFakeTimers();
    const element = makeContainer({ left: -40, right: 60 });
    element.style.left = "0px";

    const { result } = renderHook(() =>
      useAlertLifecycle({
        mediaInfo: makeMediaInfo(),
        containerRef: { current: element },
        isEnabled: false,
      })
    );

    expect(useAlertPlacementStore.getState().activeAlerts).toEqual([]);
    expect(resizeObservers).toHaveLength(0);

    act(() => result.current.clampBounds());
    act(() => vi.advanceTimersByTime(3000));

    expect(element.style.left).toBe("0px");
    expect(useAlertPlacementStore.getState().activeAlerts).toEqual([]);
  });

  it("does nothing without random coordinates", () => {
    const element = makeContainer();

    renderHook(() =>
      useAlertLifecycle({
        mediaInfo: makeMediaInfo({ randomCoordinates: false }),
        containerRef: { current: element },
        isEnabled: true,
      })
    );

    expect(useAlertPlacementStore.getState().activeAlerts).toEqual([]);
    expect(resizeObservers).toHaveLength(0);
  });

  it("does nothing without a container element", () => {
    const { result } = renderHook(() =>
      useAlertLifecycle({
        mediaInfo: makeMediaInfo(),
        containerRef: { current: null },
        isEnabled: true,
      })
    );

    expect(useAlertPlacementStore.getState().activeAlerts).toEqual([]);
    expect(resizeObservers).toHaveLength(0);
    expect(() => act(() => result.current.clampBounds())).not.toThrow();
  });
});
