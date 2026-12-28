import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { useCooldownRemaining } from "./useCooldownRemaining";

describe("useCooldownRemaining", () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date("2026-12-28T10:00:00Z"));
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it("тикает раз в секунду и останавливается на нуле", () => {
    const clearIntervalSpy = vi.spyOn(globalThis, "clearInterval");
    const deadline = Date.now() + 2500;
    const { result } = renderHook(() => useCooldownRemaining(deadline));

    expect(result.current).toBe(3);

    act(() => {
      vi.advanceTimersByTime(1000);
    });
    expect(result.current).toBe(2);

    act(() => {
      vi.advanceTimersByTime(2000);
    });
    expect(result.current).toBe(0);
    expect(clearIntervalSpy).toHaveBeenCalled();

    const callsAfterStop = clearIntervalSpy.mock.calls.length;
    act(() => {
      vi.advanceTimersByTime(5000);
    });
    expect(clearIntervalSpy.mock.calls.length).toBe(callsAfterStop);
  });

  it("очищает таймер при размонтировании", () => {
    const clearIntervalSpy = vi.spyOn(globalThis, "clearInterval");
    const { result, unmount } = renderHook(() =>
      useCooldownRemaining(Date.now() + 10_000)
    );

    expect(result.current).toBe(10);
    unmount();

    expect(clearIntervalSpy).toHaveBeenCalled();
  });
});
