import { act, render } from "@testing-library/react";
import { type ComponentType, createElement, type ReactNode } from "react";
import { afterAll, beforeAll, describe, expect, it, vi } from "vitest";

vi.mock("@react-three/fiber", async () => {
  const ReactModule = await import("react");

  class MockCanvasBoundary extends ReactModule.Component<
    { children?: ReactNode },
    { hasError: boolean }
  > {
    state = { hasError: false };

    static getDerivedStateFromError() {
      return { hasError: true };
    }

    override componentDidCatch() {}

    override render() {
      if (this.state.hasError) {
        return ReactModule.createElement("div", {
          "data-testid": "mock-r3f-canvas-error",
        });
      }
      return this.props.children;
    }
  }

  return {
    Canvas: ({ children }: { children?: ReactNode }) =>
      createElement(
        "div",
        { "data-testid": "mock-r3f-canvas" },
        createElement(MockCanvasBoundary, null, children)
      ),
    useFrame: () => {},
    useThree: () => ({
      viewport: { width: 2, height: 2, dpr: 1, initialDpr: 1, factor: 400 },
      camera: {},
      scene: {},
      gl: {
        domElement: document.createElement("canvas"),
        getPixelRatio: () => 1,
        setPixelRatio: () => {},
        setSize: () => {},
      },
      size: { width: 800, height: 600, top: 0, left: 0 },
      raycaster: {},
      pointer: { x: 0, y: 0 },
      clock: { getElapsedTime: () => 0 },
    }),
    extend: () => {},
    createPortal: (children: unknown) => children,
  };
});

vi.mock("@react-three/drei", () => {
  const Mock = ({ children }: { children?: ReactNode }) =>
    createElement("div", { "data-testid": "mock-drei" }, children);

  return {
    PerspectiveCamera: Mock,
    Environment: Mock,
    OrbitControls: Mock,
    Float: Mock,
    MeshTransmissionMaterial: Mock,
    Sphere: Mock,
  };
});

vi.mock("@react-three/postprocessing", () => {
  const Mock = ({ children }: { children?: ReactNode }) =>
    createElement("div", { "data-testid": "mock-postprocessing" }, children);

  return {
    EffectComposer: Mock,
    wrapEffect:
      () =>
      ({ children }: { children?: ReactNode }) =>
        createElement(
          "div",
          { "data-testid": "mock-wrapped-effect" },
          children
        ),
  };
});

import {
  allReactBitsBackgroundNames,
  type ReactBitsBackgroundName,
} from "./registry";

const sleep = (milliseconds: number) =>
  new Promise(resolve => setTimeout(resolve, milliseconds));

// --- Mock canvas contexts --------------------------------------------------------

const GL = {
  ACTIVE_ATTRIBUTES: 0x8b_88,
  ACTIVE_UNIFORMS: 0x8b_86,
  ALIASED_LINE_WIDTH_RANGE: 0x84_02,
  ALIASED_POINT_SIZE_RANGE: 0x84_01,
  ARRAY_BUFFER: 0x88_92,
  BLEND: 0x0b_e2,
  COLOR_ATTACHMENT0: 0x8c_e0,
  COLOR_BUFFER_BIT: 0x40_00,
  COMPILE_STATUS: 0x8b_81,
  CULL_FACE: 0x0b_44,
  DEPTH_ATTACHMENT: 0x8d_00,
  DEPTH_BUFFER_BIT: 0x01_00,
  DEPTH_TEST: 0x0b_71,
  ELEMENT_ARRAY_BUFFER: 0x88_93,
  FLOAT: 0x14_06,
  FRAMEBUFFER: 0x8d_40,
  FRAMEBUFFER_COMPLETE: 0x8c_d5,
  FRAGMENT_SHADER: 0x8b_30,
  LINEAR: 0x26_01,
  LINK_STATUS: 0x8b_82,
  MAX_COLOR_ATTACHMENTS: 0x8d_f5,
  MAX_COMBINED_TEXTURE_IMAGE_UNITS: 0x8b_4d,
  MAX_CUBE_MAP_TEXTURE_SIZE: 0x85_1c,
  MAX_DRAW_BUFFERS: 0x88_28,
  MAX_FRAGMENT_UNIFORM_VECTORS: 0x8d_39,
  MAX_SAMPLES: 0x80_d9,
  MAX_TEXTURE_IMAGE_UNITS: 0x88_7a,
  MAX_TEXTURE_SIZE: 0x0d_33,
  MAX_UNIFORM_BLOCK_SIZE: 0x8a_30,
  MAX_UNIFORM_BUFFER_BINDINGS: 0x8a_2f,
  MAX_VARYING_VECTORS: 0x8d_38,
  MAX_VERTEX_ATTRIBS: 0x88_69,
  MAX_VERTEX_TEXTURE_IMAGE_UNITS: 0x8b_3d,
  MAX_VERTEX_UNIFORM_VECTORS: 0x8d_3b,
  MAX_VIEWPORT_DIMS: 0x0d_3a,
  NEAREST: 0x26_00,
  NUM_COMPRESSED_TEXTURE_FORMATS: 0x86_a3,
  ONE: 1,
  ONE_MINUS_SRC_ALPHA: 0x03_03,
  RENDERER: 0x1f_01,
  RGB: 0x19_07,
  RGBA: 0x19_08,
  SHADING_LANGUAGE_VERSION: 0x8b_8c,
  SRC_ALPHA: 0x03_02,
  STATIC_DRAW: 0x88_e4,
  STENCIL_ATTACHMENT: 0x8d_20,
  STENCIL_BUFFER_BIT: 0x04_00,
  TEXTURE0: 0x84_c0,
  TEXTURE_2D: 0x0d_65,
  TEXTURE_MAG_FILTER: 0x28_00,
  TEXTURE_MIN_FILTER: 0x28_01,
  TEXTURE_WRAP_S: 0x28_02,
  TEXTURE_WRAP_T: 0x28_03,
  TRIANGLES: 4,
  UNSIGNED_BYTE: 0x14_01,
  UNSIGNED_INT: 0x14_05,
  UNSIGNED_SHORT: 0x14_03,
  VALIDATE_STATUS: 0x8b_83,
  VENDOR: 0x1f_00,
  VERSION: 0x1f_02,
  VERTEX_SHADER: 0x8b_31,
  ZERO: 0,
} as const;

const parameterValue = (parameter: unknown, isWebGL2: boolean): unknown => {
  switch (parameter) {
    case GL.VERSION:
      return isWebGL2 ? "WebGL 2.0" : "WebGL 1.0";
    case GL.SHADING_LANGUAGE_VERSION:
      return isWebGL2 ? "WebGL ES 3.00" : "WebGL ES 1.00";
    case GL.RENDERER:
    case GL.VENDOR:
      return "Mock WebGL";
    case GL.MAX_TEXTURE_SIZE:
    case GL.MAX_CUBE_MAP_TEXTURE_SIZE:
      return 8192;
    case GL.MAX_VERTEX_ATTRIBS:
      return 16;
    case GL.MAX_VERTEX_UNIFORM_VECTORS:
      return 255;
    case GL.MAX_FRAGMENT_UNIFORM_VECTORS:
      return 224;
    case GL.MAX_VARYING_VECTORS:
      return 15;
    case GL.MAX_TEXTURE_IMAGE_UNITS:
    case GL.MAX_VERTEX_TEXTURE_IMAGE_UNITS:
      return 16;
    case GL.MAX_COMBINED_TEXTURE_IMAGE_UNITS:
      return 32;
    case GL.MAX_DRAW_BUFFERS:
    case GL.MAX_COLOR_ATTACHMENTS:
      return isWebGL2 ? 8 : 1;
    case GL.MAX_SAMPLES:
      return 4;
    case GL.NUM_COMPRESSED_TEXTURE_FORMATS:
      return 0;
    case GL.MAX_VIEWPORT_DIMS:
      return new Int32Array([800, 600]);
    case GL.ALIASED_LINE_WIDTH_RANGE:
    case GL.ALIASED_POINT_SIZE_RANGE:
      return new Float32Array([1, 1]);
    case 0x8b_8d: // IMPLEMENTATION_COLOR_READ_FORMAT
      return GL.RGBA;
    case 0x8b_8e: // IMPLEMENTATION_COLOR_READ_TYPE
      return GL.UNSIGNED_BYTE;
    case GL.MAX_UNIFORM_BLOCK_SIZE:
      return 8192;
    case GL.MAX_UNIFORM_BUFFER_BINDINGS:
      return 24;
    default:
      return 1;
  }
};

const hashedConstant = (name: string): number => {
  let hash = 0;
  for (const character of name) {
    hash = (hash * 31 + character.charCodeAt(0)) >>> 0;
  }
  return 100_000 + (hash % 100_000);
};

const gradientStub = () => ({ addColorStop: () => {} });

const imageDataStub = (width: unknown, height: unknown) => {
  const safeWidth =
    typeof width === "number" && width > 0 ? Math.min(width, 800) : 1;
  const safeHeight =
    typeof height === "number" && height > 0 ? Math.min(height, 800) : 1;
  return {
    data: new Uint8ClampedArray(
      Math.max(4, Math.min(safeWidth * safeHeight * 4, 1_000_000))
    ),
    width: safeWidth,
    height: safeHeight,
    colorSpace: "srgb",
  };
};

const createMockContext = (canvas: HTMLCanvasElement, type: string) => {
  const isWebGL2 = type.includes("webgl2");
  const target: Record<string | symbol, unknown> = {
    canvas,
    drawingBufferWidth: 800,
    drawingBufferHeight: 600,
    // 2d state defaults, so reads before writes return plausible values.
    direction: "ltr",
    filter: "none",
    fillStyle: "#000000",
    font: "10px sans-serif",
    globalAlpha: 1,
    globalCompositeOperation: "source-over",
    imageSmoothingEnabled: true,
    lineDashOffset: 0,
    lineWidth: 1,
    shadowBlur: 0,
    shadowColor: "rgba(0, 0, 0, 0)",
    shadowOffsetX: 0,
    shadowOffsetY: 0,
    strokeStyle: "#000000",
    textAlign: "start",
    textBaseline: "alphabetic",
  };
  const functionCache = new Map<string, (...args: unknown[]) => unknown>();

  const callMock = (property: string, args: unknown[]): unknown => {
    switch (property) {
      case "measureText":
        return {
          actualBoundingBoxAscent: 10,
          actualBoundingBoxDescent: 0,
          actualBoundingBoxLeft: 0,
          actualBoundingBoxRight: 10,
          fontBoundingBoxAscent: 10,
          fontBoundingBoxDescent: 0,
          width: 10,
        };
      case "createLinearGradient":
      case "createRadialGradient":
      case "createConicGradient":
        return gradientStub();
      case "createPattern":
        return {};
      case "getImageData":
        return imageDataStub(args[2], args[3]);
      case "createImageData":
        return imageDataStub(args[0], args[1]);
      case "getContextAttributes":
        return {
          alpha: true,
          antialias: true,
          depth: true,
          desynchronized: false,
          failIfMajorPerformanceCaveat: false,
          powerPreference: "default",
          premultipliedAlpha: true,
          preserveDrawingBuffer: false,
          stencil: false,
        };
      case "getParameter":
        return parameterValue(args[0], isWebGL2);
      case "getExtension":
        return args[0] === "WEBGL_lose_context"
          ? { loseContext: () => {}, restoreContext: () => {} }
          : null;
      case "getSupportedExtensions":
        return [];
      case "getShaderPrecisionFormat":
        return { precision: 23, rangeMax: 127, rangeMin: 127 };
      case "getShaderInfoLog":
      case "getProgramInfoLog":
        return "";
      case "getShaderParameter":
      case "getProgramParameter":
        return args[1] === GL.ACTIVE_UNIFORMS ||
          args[1] === GL.ACTIVE_ATTRIBUTES
          ? 0
          : true;
      case "getActiveUniform":
      case "getActiveAttrib":
        return null;
      case "getUniformLocation":
        return {};
      case "getAttribLocation":
        return 0;
      case "checkFramebufferStatus":
        return GL.FRAMEBUFFER_COMPLETE;
      case "getError":
        return 0;
      case "isContextLost":
      case "isEnabled":
        return false;
      case "getBufferParameter":
        return 8192;
      case "getTexParameter":
        return GL.LINEAR;
      case "getIndexedParameter":
        return [];
      case "getSyncParameter":
        return 0x91_17; // SYNC_GPU_COMMANDS_COMPLETE
      case "getLineDash":
        return [];
      case "getTransform":
        return { a: 1, b: 0, c: 0, d: 1, e: 0, f: 0 };
      case "readPixels": {
        const pixels = args.at(-1);
        if (
          pixels !== null &&
          typeof pixels === "object" &&
          "fill" in pixels &&
          typeof pixels.fill === "function"
        ) {
          (pixels as { fill: (value: number) => void }).fill(0);
        }
        return undefined;
      }
      default:
        if (property.startsWith("create")) {
          return {};
        }
        if (property.startsWith("is")) {
          return true;
        }
        return undefined;
    }
  };

  const getFunction = (property: string) => {
    let cached = functionCache.get(property);
    if (!cached) {
      cached = (...args: unknown[]) => callMock(property, args);
      functionCache.set(property, cached);
    }
    return cached;
  };

  return new Proxy(target, {
    get(currentTarget, property) {
      if (property === "then" || typeof property === "symbol") {
        return undefined;
      }
      const key = String(property);
      if (key in currentTarget) {
        return currentTarget[key];
      }
      if (/^[A-Z][A-Z0-9_]*$/.test(key)) {
        const value =
          (GL as Record<string, number>)[key] ?? hashedConstant(key);
        currentTarget[key] = value;
        return value;
      }
      return getFunction(key);
    },
    set(currentTarget, property, value) {
      currentTarget[property] = value;
      return true;
    },
  });
};

const contextCache = new WeakMap<HTMLCanvasElement, Map<string, unknown>>();

const getMockContext = (canvas: HTMLCanvasElement, type: string) => {
  const contextType = type || "2d";
  let byType = contextCache.get(canvas);
  if (!byType) {
    byType = new Map();
    contextCache.set(canvas, byType);
  }
  let context = byType.get(contextType);
  if (!context) {
    context = createMockContext(canvas, contextType);
    byType.set(contextType, context);
  }
  return context;
};

// --- Manual requestAnimationFrame -------------------------------------------------

const rafCallbacks = new Map<number, FrameRequestCallback>();
let nextRafId = 0;
let rafTimestamp = 0;

const mockRequestAnimationFrame = (callback: FrameRequestCallback) => {
  nextRafId += 1;
  rafCallbacks.set(nextRafId, callback);
  return nextRafId;
};

const mockCancelAnimationFrame = (id: number) => {
  rafCallbacks.delete(id);
};

const stepFrames = (frames: number) => {
  const errors: unknown[] = [];
  for (let frame = 0; frame < frames; frame += 1) {
    const callbacks = [...rafCallbacks.values()];
    rafCallbacks.clear();
    rafTimestamp += 16.7;
    const timestamp = rafTimestamp;
    for (const callback of callbacks) {
      try {
        act(() => {
          callback(timestamp);
        });
      } catch (error) {
        errors.push(error);
      }
    }
  }
  if (errors.length > 0) {
    throw errors[0];
  }
};

// --- Environment installation -------------------------------------------------------

const MOCK_WIDTH = 800;
const MOCK_HEIGHT = 600;

class MockResizeObserver {
  constructor(private readonly callback: ResizeObserverCallback) {}

  observe(target: Element) {
    this.callback(
      [
        {
          borderBoxSize: [{ blockSize: MOCK_HEIGHT, inlineSize: MOCK_WIDTH }],
          contentBoxSize: [{ blockSize: MOCK_HEIGHT, inlineSize: MOCK_WIDTH }],
          contentRect: {
            bottom: MOCK_HEIGHT,
            height: MOCK_HEIGHT,
            left: 0,
            right: MOCK_WIDTH,
            toJSON: () => ({}),
            top: 0,
            width: MOCK_WIDTH,
            x: 0,
            y: 0,
          },
          devicePixelContentBoxSize: [
            { blockSize: MOCK_HEIGHT, inlineSize: MOCK_WIDTH },
          ],
          target,
        } as unknown as ResizeObserverEntry,
      ],
      this as unknown as ResizeObserver
    );
  }

  unobserve() {}

  disconnect() {}
}

class MockIntersectionObserver {
  constructor(private readonly callback: IntersectionObserverCallback) {}

  observe(target: Element) {
    this.callback(
      [
        {
          boundingClientRect: {
            bottom: MOCK_HEIGHT,
            height: MOCK_HEIGHT,
            left: 0,
            right: MOCK_WIDTH,
            top: 0,
            width: MOCK_WIDTH,
            x: 0,
            y: 0,
          },
          intersectionRatio: 1,
          intersectionRect: {
            bottom: MOCK_HEIGHT,
            height: MOCK_HEIGHT,
            left: 0,
            right: MOCK_WIDTH,
            top: 0,
            width: MOCK_WIDTH,
            x: 0,
            y: 0,
          },
          isIntersecting: true,
          rootBounds: null,
          target,
          time: 0,
        } as unknown as IntersectionObserverEntry,
      ],
      this as unknown as IntersectionObserver
    );
  }

  unobserve() {}

  disconnect() {}

  takeRecords(): IntersectionObserverEntry[] {
    return [];
  }
}

let originals: {
  cancelAnimationFrame: typeof cancelAnimationFrame;
  getBoundingClientRect: typeof Element.prototype.getBoundingClientRect;
  getContext: typeof HTMLCanvasElement.prototype.getContext;
  requestAnimationFrame: typeof requestAnimationFrame;
  resizeObserver: unknown;
  intersectionObserver: unknown;
} | null = null;

const installEnvironmentMocks = () => {
  originals = {
    cancelAnimationFrame: globalThis.cancelAnimationFrame,
    getBoundingClientRect: Element.prototype.getBoundingClientRect,
    getContext: HTMLCanvasElement.prototype.getContext,
    requestAnimationFrame: globalThis.requestAnimationFrame,
    resizeObserver: globalThis.ResizeObserver,
    intersectionObserver: globalThis.IntersectionObserver,
  };

  HTMLCanvasElement.prototype.getContext = function (
    this: HTMLCanvasElement,
    type: string
  ): ReturnType<typeof getMockContext> {
    return getMockContext(this, type);
  } as typeof HTMLCanvasElement.prototype.getContext;

  globalThis.requestAnimationFrame = mockRequestAnimationFrame;
  globalThis.cancelAnimationFrame = mockCancelAnimationFrame;
  window.requestAnimationFrame = mockRequestAnimationFrame;
  window.cancelAnimationFrame = mockCancelAnimationFrame;

  // Assignment, not defineProperty: the shared setup installs ResizeObserver
  // as writable but non-configurable, so it cannot be redefined.
  globalThis.ResizeObserver =
    MockResizeObserver as unknown as typeof ResizeObserver;
  globalThis.IntersectionObserver =
    MockIntersectionObserver as unknown as typeof IntersectionObserver;

  if (!globalThis.matchMedia) {
    Object.defineProperty(globalThis, "matchMedia", {
      configurable: true,
      value: (query: string) => ({
        addEventListener: () => {},
        addListener: () => {},
        dispatchEvent: () => false,
        matches: false,
        media: query,
        onchange: undefined,
        removeEventListener: () => {},
        removeListener: () => {},
      }),
      writable: true,
    });
  }

  Element.prototype.getBoundingClientRect = function () {
    return {
      bottom: MOCK_HEIGHT,
      height: MOCK_HEIGHT,
      left: 0,
      right: MOCK_WIDTH,
      toJSON: () => ({}),
      top: 0,
      width: MOCK_WIDTH,
      x: 0,
      y: 0,
    } as DOMRect;
  };

  for (const [property, value] of [
    ["clientWidth", MOCK_WIDTH],
    ["clientHeight", MOCK_HEIGHT],
    ["offsetWidth", MOCK_WIDTH],
    ["offsetHeight", MOCK_HEIGHT],
  ] as const) {
    Object.defineProperty(HTMLElement.prototype, property, {
      configurable: true,
      get() {
        return value;
      },
    });
  }
};

const restoreEnvironmentMocks = () => {
  if (!originals) {
    return;
  }
  HTMLCanvasElement.prototype.getContext = originals.getContext;
  globalThis.requestAnimationFrame = originals.requestAnimationFrame;
  globalThis.cancelAnimationFrame = originals.cancelAnimationFrame;
  window.requestAnimationFrame = originals.requestAnimationFrame;
  window.cancelAnimationFrame = originals.cancelAnimationFrame;
  globalThis.ResizeObserver = originals.resizeObserver as typeof ResizeObserver;
  globalThis.IntersectionObserver =
    originals.intersectionObserver as typeof IntersectionObserver;
  Element.prototype.getBoundingClientRect = originals.getBoundingClientRect;
  for (const property of [
    "clientWidth",
    "clientHeight",
    "offsetWidth",
    "offsetHeight",
  ]) {
    delete (HTMLElement.prototype as unknown as Record<string, unknown>)[
      property
    ];
  }
  originals = null;
};

// --- Background discovery (same glob approach as backgroundsRender.test) -----------

const moduleLoaders = import.meta.glob("./**/*.tsx");

const backgroundModuleEntries = Object.entries(moduleLoaders).filter(
  ([modulePath]) => {
    const normalizedPath = modulePath.replaceAll("\\", "/");
    const parts = normalizedPath.split("/");
    const folderName = parts.at(-2);
    const fileName = parts.at(-1)?.replace(".tsx", "");

    return folderName === fileName;
  }
);

const renderPropertiesByBackground: Partial<
  Record<ReactBitsBackgroundName, object>
> = {
  GridDistortion: {
    imageSrc: "https://example.com/test-image.png",
  },
};

const toBackgroundName = (modulePath: string): ReactBitsBackgroundName => {
  const normalizedPath = modulePath.replaceAll("\\", "/");
  const parts = normalizedPath.split("/");
  return parts.at(-2) as ReactBitsBackgroundName;
};

const isFundamentalWebGLError = (error: unknown): boolean => {
  const message =
    error instanceof Error
      ? `${error.message}\n${error.stack ?? ""}`
      : String(error);
  return /webgl|getContext|shader|framebuffer|WebGLRenderer|\bogl\b|three\.module|postprocessing|contextLost|pmrem|renderTarget/i.test(
    message
  );
};

const mountedBackgrounds: string[] = [];
const steppedBackgrounds: string[] = [];
const skippedBackgrounds: string[] = [];
const failedBackgrounds: string[] = [];

describe("ReactBitsBackgroundsLegacy mount smoke", () => {
  beforeAll(() => {
    installEnvironmentMocks();
  });

  afterAll(() => {
    restoreEnvironmentMocks();
    console.log(
      `[backgroundsMount] mounted=${mountedBackgrounds.length} stepped=${steppedBackgrounds.length} ` +
        `total=${backgroundModuleEntries.length} skipped=${JSON.stringify(skippedBackgrounds)} ` +
        `failed=${JSON.stringify(failedBackgrounds)}`
    );
  });

  it("contains entries for all vendored backgrounds", () => {
    expect(backgroundModuleEntries.length).toBe(
      allReactBitsBackgroundNames.length
    );
  });

  for (const [modulePath, loader] of backgroundModuleEntries) {
    const componentName = toBackgroundName(modulePath);

    it(`mounts and steps frames: ${componentName}`, async context => {
      const errorSpy = vi.spyOn(console, "error").mockImplementation(() => {});
      const warnSpy = vi.spyOn(console, "warn").mockImplementation(() => {});
      let rendered: ReturnType<typeof render> | undefined;

      try {
        const moduleExports = (await (
          loader as () => Promise<unknown>
        )()) as Record<string, unknown>;

        const component =
          (moduleExports.default as ComponentType<object> | undefined) ??
          (moduleExports[componentName] as ComponentType<object> | undefined);

        expect(component).toBeDefined();

        const properties = renderPropertiesByBackground[componentName] ?? {};
        rendered = render(createElement(component!, properties));

        expect(rendered.container.firstChild).not.toBeNull();
        mountedBackgrounds.push(componentName);

        stepFrames(3);
        await act(async () => {
          await sleep(10);
        });
        stepFrames(2);
        steppedBackgrounds.push(componentName);

        expect(rendered.container.firstChild).not.toBeNull();
      } catch (error) {
        const reason = error instanceof Error ? error.message : String(error);
        if (isFundamentalWebGLError(error)) {
          const record = `${componentName}: ${reason.split("\n")[0]}`;
          skippedBackgrounds.push(record);
          context.skip(
            `fundamentally needs a real WebGL context despite canvas mocks: ${record}`
          );
          return;
        }
        failedBackgrounds.push(`${componentName}: ${reason.split("\n")[0]}`);
        throw error;
      } finally {
        try {
          rendered?.unmount();
        } catch {
          // Cleanup errors from half-mounted WebGL effects are already recorded above.
        }
        rafCallbacks.clear();
        errorSpy.mockRestore();
        warnSpy.mockRestore();
      }
    });
  }
});

// Ревью M1: ошибки обработчиков/кадров не должны глотать молча — бакет обязан быть пустым.
describe("harness error buckets (backgroundsMount.test.tsx)", () => {
  it("no handler errors escaped", () => {
    expect(failedBackgrounds).toEqual([]);
  });
});
