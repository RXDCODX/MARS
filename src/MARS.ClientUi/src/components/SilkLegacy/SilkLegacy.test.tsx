import { render } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import SilkLegacy from "./SilkLegacy";

describe("SilkLegacy", () => {
  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it("монтируется и рисует кадры на canvas-заглушке, включая короткий hex", () => {
    const gradient = { addColorStop: vi.fn() };
    const context = new Proxy(
      {},
      {
        get: (_target, prop) => {
          if (prop === "createLinearGradient") return () => gradient;
          if (prop === "createRadialGradient") return () => gradient;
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

    const { container, unmount } = render(<SilkLegacy color="#abc" />);
    expect(container.querySelector("canvas")).toBeTruthy();
    rafCallbacks.shift()?.(16);
    rafCallbacks.shift()?.(32);
    vi.advanceTimersByTime(100);
    unmount();
  });
});
