import { fireEvent, render } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const oglMocks = vi.hoisted(() => ({
  render: vi.fn(),
  setSize: vi.fn(),
  loseContext: vi.fn(),
}));

vi.mock("ogl", () => {
  const canvas = document.createElement("canvas");
  canvas.width = 800;
  canvas.height = 600;
  class Renderer {
    gl = {
      canvas,
      clearColor: vi.fn(),
      getExtension: () => ({ loseContext: oglMocks.loseContext }),
    };
    render = oglMocks.render;
    setSize = oglMocks.setSize;
  }
  class Triangle {}
  class Program {
    uniforms: Record<string, { value: unknown }>;
    constructor(
      _gl: unknown,
      options: { uniforms: Record<string, { value: unknown }> }
    ) {
      this.uniforms = options.uniforms;
    }
  }
  class Mesh {
    constructor(_gl: unknown, _options: unknown) {}
  }
  return { Renderer, Triangle, Program, Mesh };
});

import { LiquidChrome } from "./LiquidChrome";

describe("LiquidChrome", () => {
  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it("монтируется, реагирует на resize/mouse/touch и чистится при unmount", () => {
    vi.useFakeTimers();
    const rafCallbacks: FrameRequestCallback[] = [];
    vi.stubGlobal("requestAnimationFrame", (cb: FrameRequestCallback) => {
      rafCallbacks.push(cb);
      return rafCallbacks.length;
    });
    vi.stubGlobal("cancelAnimationFrame", vi.fn());

    const { container, unmount } = render(<LiquidChrome />);
    expect(container.querySelector("canvas")).toBeTruthy();

    rafCallbacks.shift()?.(16);
    rafCallbacks.shift()?.(32);
    expect(oglMocks.render).toHaveBeenCalled();

    fireEvent(window, new Event("resize"));
    fireEvent.mouseMove(container.firstElementChild as HTMLElement, {
      clientX: 10,
      clientY: 20,
    });
    fireEvent.touchMove(container.firstElementChild as HTMLElement, {
      touches: [{ clientX: 30, clientY: 40 }],
    });

    unmount();
    expect(oglMocks.loseContext).toHaveBeenCalled();
  });
});
