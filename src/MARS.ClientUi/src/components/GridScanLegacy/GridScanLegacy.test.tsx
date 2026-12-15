import { render } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import GridScanLegacy from "./GridScanLegacy";

describe("GridScanLegacy", () => {
  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it("монтируется и рисует кадры на canvas-заглушке", () => {
    const gradient = { addColorStop: vi.fn() };
    const context = new Proxy(
      {},
      {
        get: (_target, prop) => {
          if (prop === "createLinearGradient") return () => gradient;
          if (prop === "canvas") return {};
          return vi.fn();
        },
        set: () => true,
      }
    );
    vi.spyOn(HTMLCanvasElement.prototype, "getContext").mockReturnValue(
      context as never
    );
    vi.useFakeTimers();
    const rafCallbacks: FrameRequestCallback[] = [];
    vi.stubGlobal("requestAnimationFrame", (cb: FrameRequestCallback) => {
      rafCallbacks.push(cb);
      return rafCallbacks.length;
    });
    vi.stubGlobal("cancelAnimationFrame", vi.fn());

    const { container, unmount } = render(<GridScanLegacy />);
    expect(container.querySelector("canvas")).toBeTruthy();
    const step = rafCallbacks.shift();
    step?.(16);
    vi.advanceTimersByTime(100);
    unmount();
  });
});
