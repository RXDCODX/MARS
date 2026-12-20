import { fireEvent, render } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

const oglMocks = vi.hoisted(() => ({
  render: vi.fn(),
  setSize: vi.fn(),
  loseContext: vi.fn(),
  rendererName: "ANGLE (NVIDIA GeForce RTX 4070 SUPER Direct3D11)",
}));

vi.mock("ogl", () => {
  const canvas = document.createElement("canvas");
  canvas.width = 800;
  canvas.height = 600;
  class Renderer {
    gl = {
      canvas,
      RENDERER: 0x1f01,
      clearColor: vi.fn(),
      getParameter: vi.fn(() => oglMocks.rendererName),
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
    delete document.documentElement.dataset.softwareRendering;
    oglMocks.render.mockClear();
    oglMocks.setSize.mockClear();
    oglMocks.loseContext.mockClear();
    oglMocks.rendererName = "ANGLE (NVIDIA GeForce RTX 4070 SUPER Direct3D11)";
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
    const canvas = container.querySelector("canvas");
    expect(canvas).toBeTruthy();
    // Canvas растягивается на весь viewport, а не остаётся 960×540 в углу.
    expect(canvas?.style.width).toBe("100%");
    expect(canvas?.style.height).toBe("100%");

    rafCallbacks.shift()?.(16);
    rafCallbacks.shift()?.(32);
    expect(oglMocks.render).toHaveBeenCalled();
    expect(oglMocks.render.mock.calls.length).toBeLessThan(2);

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

  it("в software-WebGL рисует один статичный кадр высокого разрешения и не крутит rAF", () => {
    oglMocks.rendererName =
      "ANGLE (Google, Vulkan 1.3.0 (SwiftShader Device (Subzero)), SwiftShader driver)";
    vi.spyOn(HTMLElement.prototype, "offsetWidth", "get").mockReturnValue(1920);
    vi.spyOn(HTMLElement.prototype, "offsetHeight", "get").mockReturnValue(
      1080
    );
    const raf = vi.fn();
    vi.stubGlobal("requestAnimationFrame", raf);

    const { container, unmount } = render(<LiquidChrome />);
    expect(container.querySelector("canvas")?.style.width).toBe("100%");
    expect(document.documentElement.dataset.softwareRendering).toBe("true");
    expect(oglMocks.setSize).toHaveBeenCalledWith(1920, 1080);
    expect(oglMocks.render).toHaveBeenCalledTimes(1);
    expect(raf).not.toHaveBeenCalled();

    fireEvent(window, new Event("resize"));
    expect(oglMocks.render).toHaveBeenCalledTimes(2);

    unmount();
    expect(document.documentElement.dataset.softwareRendering).toBeUndefined();
  });
});
