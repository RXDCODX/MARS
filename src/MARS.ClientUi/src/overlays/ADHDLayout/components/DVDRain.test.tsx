import { act, render } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { DVDLogos } from "./DVDLogos";
import { RainEffect } from "./RainEffect";

const stubCanvas = () => {
  const gradient = { addColorStop: vi.fn() };
  const context = new Proxy(
    {},
    {
      get: (_target, prop) => {
        if (prop === "createLinearGradient") return () => gradient;
        return vi.fn();
      },
      set: () => true,
    }
  );
  vi.spyOn(HTMLCanvasElement.prototype, "getContext").mockReturnValue(
    context as never
  );
  vi.stubGlobal(
    "Path2D",
    class Path2DStub {
      constructor(public d?: string) {}
    }
  );
  const rafCallbacks: FrameRequestCallback[] = [];
  vi.stubGlobal("requestAnimationFrame", (cb: FrameRequestCallback) => {
    rafCallbacks.push(cb);
    return rafCallbacks.length;
  });
  vi.stubGlobal("cancelAnimationFrame", vi.fn());
  return {
    step: (frames: number) => {
      for (let i = 0; i < frames; i += 1) {
        const cb = rafCallbacks.shift();
        if (!cb) break;
        act(() => cb(16 * i));
      }
    },
  };
};

describe("DVDLogos / RainEffect", () => {
  afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it("DVDLogos монтируется, анимирует кадры, реагирует на resize и чистится", () => {
    const { step } = stubCanvas();
    const { container, unmount } = render(<DVDLogos count={5} />);
    expect(container.querySelector("canvas")).toBeTruthy();

    step(30);
    act(() => {
      window.dispatchEvent(new Event("resize"));
    });
    step(5);
    unmount();
  });

  it("DVDLogos с count за пределами clamp", () => {
    const { step } = stubCanvas();
    const { unmount } = render(<DVDLogos count={999} />);
    step(10);
    unmount();
  });

  it("RainEffect монтируется, анимирует, реагирует на resize и чистится", () => {
    const { step } = stubCanvas();
    const { container, unmount } = render(<RainEffect />);
    expect(container.querySelector("canvas")).toBeTruthy();

    step(10);
    act(() => {
      window.dispatchEvent(new Event("resize"));
    });
    step(3);
    unmount();
  });
});