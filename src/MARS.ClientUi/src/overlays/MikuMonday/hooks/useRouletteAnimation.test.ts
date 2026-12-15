import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { useRouletteAnimation } from "./useRouletteAnimation";

describe("useRouletteAnimation", () => {
  it("инициализируется", () => {
    const { result } = renderHook(() =>
      useRouletteAnimation({
        rouletteGroups: [],
        shouldSkipAvailableTracksUpdate: false,
        decrementAvailableTrack: vi.fn(),
        showToast: vi.fn(),
        onComplete: vi.fn(),
      })
    );
    expect(result.current.rouletteStart).toBe(false);
    expect(result.current.rouletteOpacities).toEqual([]);
  });
});

function makeGroup(hasWinner: boolean, prizeIndex = 0) {
  return {
    prizes: [
      { id: "p1", text: "Первый" },
      { id: "p2", text: "Второй" },
    ],
    prizeIndex,
    hasWinner,
    isReversed: false,
  } as never;
}

function makeParameters(
  groups: unknown[],
  overrides: Record<string, unknown> = {}
) {
  return {
    rouletteGroups: groups,
    shouldSkipAvailableTracksUpdate: false,
    decrementAvailableTrack: vi.fn(async () => {}),
    showToast: vi.fn(),
    onComplete: vi.fn(),
    ...overrides,
  };
}

type Parameters = ReturnType<typeof makeParameters>;

function renderAnimation(parameters: Parameters) {
  // Stable parameters object: a fresh groups array per render would retrigger
  // the fade effect cleanup (which sets state) in a loop.
  return renderHook(() => useRouletteAnimation(parameters as never));
}

describe("useRouletteAnimation interactions", () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.spyOn(console, "log").mockImplementation(() => {});
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it("exposes the base style and initial opacities per group", () => {
    const { result } = renderAnimation(
      makeParameters([makeGroup(true), makeGroup(false)])
    );

    expect(result.current.baseStyle).toMatchObject({
      width: "100%",
      height: "100%",
      flexDirection: "column",
      animationDuration: "2.2s",
    });
    expect(result.current.rouletteOpacities).toEqual([1, 1]);
    expect(result.current.visible).toBe(false);
    expect(result.current.pointerHeight).toBe(0);
    expect(result.current.containerRef).toBeTruthy();
    expect(result.current.groupsRef).toBeTruthy();
  });

  it("starts the roulette 2200ms after the container animation ends", () => {
    const { result } = renderAnimation(makeParameters([makeGroup(true)]));

    act(() => result.current.handleContainerAnimationEnd());
    act(() => vi.advanceTimersByTime(2199));
    expect(result.current.rouletteStart).toBe(false);

    act(() => vi.advanceTimersByTime(1));
    expect(result.current.rouletteStart).toBe(true);
  });

  it("cancels the pending start timer on unmount", () => {
    const { result, unmount } = renderAnimation(
      makeParameters([makeGroup(true)])
    );

    act(() => result.current.handleContainerAnimationEnd());
    unmount();
    expect(() => act(() => vi.advanceTimersByTime(5000))).not.toThrow();
  });

  it("fades out losers 15s after start for multiple groups", () => {
    const { result } = renderAnimation(
      makeParameters([makeGroup(false), makeGroup(true, 1), makeGroup(false)])
    );

    act(() => result.current.handleContainerAnimationEnd());
    act(() => vi.advanceTimersByTime(2200));
    expect(result.current.rouletteStart).toBe(true);
    expect(result.current.rouletteOpacities).toEqual([1, 1, 1]);

    act(() => vi.advanceTimersByTime(14_999));
    expect(result.current.rouletteOpacities).toEqual([1, 1, 1]);

    act(() => vi.advanceTimersByTime(1));
    expect(result.current.rouletteOpacities).toEqual([0, 1, 0]);
  });

  it("never fades a single group", () => {
    const { result } = renderAnimation(makeParameters([makeGroup(true)]));

    act(() => result.current.handleContainerAnimationEnd());
    act(() => vi.advanceTimersByTime(2200 + 20_000));

    expect(result.current.rouletteOpacities).toEqual([1]);
  });

  it("cleans up timers on unmount without errors", () => {
    const { result, unmount } = renderAnimation(
      makeParameters([makeGroup(true), makeGroup(false)])
    );

    act(() => result.current.handleContainerAnimationEnd());
    act(() => vi.advanceTimersByTime(2200));
    unmount();
    expect(() => act(() => vi.advanceTimersByTime(20_000))).not.toThrow();
  });

  it("tracks the groups height for the pointer once the element has size", () => {
    let height = 0;
    const groupsElement = document.createElement("div");
    Object.defineProperty(groupsElement, "offsetHeight", {
      configurable: true,
      get: () => height,
    });

    const { result, rerender } = renderHook(
      ({ parameters }: { parameters: Parameters }) => {
        const hook = useRouletteAnimation(parameters as never);
        (hook.groupsRef as { current: HTMLDivElement | null }).current =
          groupsElement;
        return hook;
      },
      {
        initialProps: {
          parameters: makeParameters([makeGroup(true)]),
        },
      }
    );

    expect(result.current.visible).toBe(false);
    expect(result.current.pointerHeight).toBe(0);

    height = 140;
    rerender({
      parameters: makeParameters([makeGroup(true), makeGroup(false)]),
    });

    expect(result.current.visible).toBe(true);
    expect(result.current.pointerHeight).toBe(140);
  });

  it("handleOthersFaded fades everything and hides the pointer after 800ms, once", () => {
    const groupsElement = document.createElement("div");
    Object.defineProperty(groupsElement, "offsetHeight", {
      configurable: true,
      get: () => 120,
    });
    const parameters = makeParameters([makeGroup(true), makeGroup(false)]);

    const { result } = renderHook(() => {
      const hook = useRouletteAnimation(parameters as never);
      (hook.groupsRef as { current: HTMLDivElement | null }).current =
        groupsElement;
      return hook;
    });

    expect(result.current.visible).toBe(true);

    act(() => result.current.handleOthersFaded());
    act(() => vi.advanceTimersByTime(799));
    expect(result.current.rouletteOpacities).toEqual([1, 1]);

    act(() => vi.advanceTimersByTime(1));
    expect(result.current.rouletteOpacities).toEqual([0, 0]);
    expect(result.current.visible).toBe(false);

    // Second call is a no-op (guarded): advancing again changes nothing.
    act(() => result.current.handleOthersFaded());
    act(() => vi.advanceTimersByTime(1000));
    expect(result.current.rouletteOpacities).toEqual([0, 0]);
  });

  it("handleWinnerFaded decrements tracks and completes exactly once", async () => {
    const parameters = makeParameters([makeGroup(true, 1)]);
    const { result } = renderAnimation(parameters);

    await act(async () => {
      await result.current.handleWinnerFaded();
    });

    expect(parameters.decrementAvailableTrack).toHaveBeenCalledTimes(1);
    expect(parameters.onComplete).toHaveBeenCalledTimes(1);
    expect(parameters.showToast).not.toHaveBeenCalled();

    await act(async () => {
      await result.current.handleWinnerFaded();
    });

    expect(parameters.decrementAvailableTrack).toHaveBeenCalledTimes(1);
    expect(parameters.onComplete).toHaveBeenCalledTimes(1);
  });

  it("handleWinnerFaded skips the track decrement when told to skip", async () => {
    const parameters = makeParameters([makeGroup(true)], {
      shouldSkipAvailableTracksUpdate: true,
    });
    const { result } = renderAnimation(parameters);

    await act(async () => {
      await result.current.handleWinnerFaded();
    });

    expect(parameters.decrementAvailableTrack).not.toHaveBeenCalled();
    expect(parameters.onComplete).toHaveBeenCalledTimes(1);
  });

  it("handleWinnerFaded toasts when the track decrement fails but still completes", async () => {
    const parameters = makeParameters([makeGroup(true)], {
      decrementAvailableTrack: vi.fn(async () => {
        throw new Error("network down");
      }),
    });
    const { result } = renderAnimation(parameters);

    await act(async () => {
      await result.current.handleWinnerFaded();
      await Promise.resolve();
      await Promise.resolve();
    });

    expect(parameters.showToast).toHaveBeenCalledWith(
      expect.objectContaining({
        success: false,
        message: "Ошибка обновления свободных треков",
      })
    );
    expect(parameters.onComplete).toHaveBeenCalledTimes(1);
  });

  it("handleSingleRouletteComplete counts completions without throwing", () => {
    const { result } = renderAnimation(
      makeParameters([makeGroup(true), makeGroup(false)])
    );

    expect(() =>
      act(() => {
        result.current.handleSingleRouletteComplete();
        result.current.handleSingleRouletteComplete();
      })
    ).not.toThrow();
    expect(console.log).toHaveBeenCalledWith(
      expect.stringContaining("Всего: 2/2")
    );
  });
});
