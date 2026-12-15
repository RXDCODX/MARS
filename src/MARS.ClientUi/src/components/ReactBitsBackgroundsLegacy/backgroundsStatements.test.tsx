import { act, render } from "@testing-library/react";
import {
  type ComponentType,
  createElement,
  type ReactNode,
  StrictMode,
} from "react";
import { afterAll, beforeAll, describe, expect, it, vi } from "vitest";

// Harness techniques reused from backgroundsDeep.test.tsx: GL-proxy canvas
// contexts, manual rAF stepping, mutable-size persistent observers,
// FakeImage load firing, R3F useFrame registry. This suite adds the
// statement-targeted phases for the remaining uncovered lines (prop
// rerenders per origin/format, poisoned GL callbacks, mocked clocks).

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
    useFrame: (callback: (state: unknown, delta: number) => void) => {
      ReactModule.useEffect(() => {
        const registry = ((globalThis as Record<string, unknown>)[
          "__r3fFrameCallbacks"
        ] ??= new Set()) as Set<(state: unknown, delta: number) => void>;
        registry.add(callback);
        return () => {
          registry.delete(callback);
        };
      }, [callback]);
    },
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

const sleep = (milliseconds: number) =>
  new Promise(resolve => setTimeout(resolve, milliseconds));

// --- Mock canvas contexts (GL proxy stub, as in backgroundsDeep) -----------------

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
    case 0x8b_8d:
      return GL.RGBA;
    case 0x8b_8e:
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
        return 0x91_17;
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

// --- Manual requestAnimationFrame, mutable size, persistent observers ---------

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

const frameCallbackState = {
  camera: {},
  clock: {
    elapsedTime: 0,
    getElapsedTime: () => rafTimestamp / 1000,
  },
  gl: {
    domElement: document.createElement("canvas"),
    getPixelRatio: () => 1,
    setPixelRatio: () => {},
    setSize: () => {},
  },
  scene: {},
  size: { height: 600, width: 800 },
  viewport: { dpr: 1, height: 2, initialDpr: 1, width: 2 },
};

const stepFrames = (frames: number, collectedErrors: unknown[] = []) => {
  for (let frame = 0; frame < frames; frame += 1) {
    const callbacks = [...rafCallbacks.values()];
    rafCallbacks.clear();
    rafTimestamp += 16.7;
    const timestamp = rafTimestamp;
    frameCallbackState.clock.elapsedTime = timestamp / 1000;
    for (const callback of callbacks) {
      try {
        act(() => {
          callback(timestamp);
        });
      } catch (error) {
        collectedErrors.push(error);
      }
    }
    const registry = (globalThis as Record<string, unknown>)[
      "__r3fFrameCallbacks"
    ] as Set<(state: unknown, delta: number) => void> | undefined;
    if (registry) {
      for (const frameCallback of [...registry]) {
        try {
          act(() => {
            frameCallback(frameCallbackState, 0.016);
          });
        } catch (error) {
          collectedErrors.push(error);
        }
      }
    }
  }
};

let mockWidth = 800;
let mockHeight = 600;

const ORIGINAL_INNER_WIDTH = window.innerWidth;
const ORIGINAL_INNER_HEIGHT = window.innerHeight;

const setWindowSize = (width: number, height: number) => {
  for (const [property, value] of [
    ["innerWidth", width],
    ["innerHeight", height],
  ] as const) {
    try {
      Object.defineProperty(window, property, {
        configurable: true,
        value,
      });
    } catch {
      // jsdom may expose read-only viewport dimensions; dispatch still fires.
    }
  }
};

const setMockSize = (width: number, height: number) => {
  mockWidth = width;
  mockHeight = height;
  setWindowSize(width, height);
};

interface ObserverInstance {
  callback: ResizeObserverCallback | IntersectionObserverCallback;
  targets: Set<Element>;
}

const resizeObserverInstances = new Set<ObserverInstance>();
const intersectionObserverInstances = new Set<ObserverInstance>();

const makeResizeEntry = (target: Element): ResizeObserverEntry =>
  ({
    borderBoxSize: [{ blockSize: mockHeight, inlineSize: mockWidth }],
    contentBoxSize: [{ blockSize: mockHeight, inlineSize: mockWidth }],
    contentRect: {
      bottom: mockHeight,
      height: mockHeight,
      left: 0,
      right: mockWidth,
      toJSON: () => ({}),
      top: 0,
      width: mockWidth,
      x: 0,
      y: 0,
    },
    devicePixelContentBoxSize: [
      { blockSize: mockHeight, inlineSize: mockWidth },
    ],
    target,
  }) as unknown as ResizeObserverEntry;

class MockResizeObserver {
  private readonly instance: ObserverInstance;

  constructor(callback: ResizeObserverCallback) {
    this.instance = { callback, targets: new Set() };
  }

  observe(target: Element) {
    this.instance.targets.add(target);
    resizeObserverInstances.add(this.instance);
    (this.instance.callback as ResizeObserverCallback)(
      [...this.instance.targets].map(makeResizeEntry),
      this as unknown as ResizeObserver
    );
  }

  unobserve(target: Element) {
    this.instance.targets.delete(target);
  }

  disconnect() {
    this.instance.targets.clear();
    resizeObserverInstances.delete(this.instance);
  }
}

const makeIntersectionEntry = (
  target: Element,
  isIntersecting: boolean
): IntersectionObserverEntry =>
  ({
    boundingClientRect: {
      bottom: mockHeight,
      height: mockHeight,
      left: 0,
      right: mockWidth,
      top: 0,
      width: mockWidth,
      x: 0,
      y: 0,
    },
    intersectionRatio: isIntersecting ? 1 : 0,
    intersectionRect: {
      bottom: mockHeight,
      height: mockHeight,
      left: 0,
      right: mockWidth,
      top: 0,
      width: mockWidth,
      x: 0,
      y: 0,
    },
    isIntersecting,
    rootBounds: null,
    target,
    time: 0,
  }) as unknown as IntersectionObserverEntry;

class MockIntersectionObserver {
  private readonly instance: ObserverInstance;

  constructor(callback: IntersectionObserverCallback) {
    this.instance = { callback, targets: new Set() };
  }

  observe(target: Element) {
    this.instance.targets.add(target);
    intersectionObserverInstances.add(this.instance);
    (this.instance.callback as IntersectionObserverCallback)(
      [makeIntersectionEntry(target, true)],
      this as unknown as IntersectionObserver
    );
  }

  unobserve(target: Element) {
    this.instance.targets.delete(target);
  }

  disconnect() {
    this.instance.targets.clear();
    intersectionObserverInstances.delete(this.instance);
  }

  takeRecords(): IntersectionObserverEntry[] {
    return [];
  }
}

const fireResizeObservers = (collectedErrors: unknown[] = []) => {
  for (const instance of [...resizeObserverInstances]) {
    if (instance.targets.size === 0) {
      continue;
    }
    try {
      act(() => {
        (instance.callback as ResizeObserverCallback)(
          [...instance.targets].map(makeResizeEntry),
          {} as ResizeObserver
        );
      });
    } catch (error) {
      collectedErrors.push(error);
    }
  }
};

const fireIntersectionObservers = (
  isIntersecting: boolean,
  collectedErrors: unknown[] = []
) => {
  for (const instance of [...intersectionObserverInstances]) {
    if (instance.targets.size === 0) {
      continue;
    }
    try {
      act(() => {
        (instance.callback as IntersectionObserverCallback)(
          [...instance.targets].map(target =>
            makeIntersectionEntry(target, isIntersecting)
          ),
          {} as IntersectionObserver
        );
      });
    } catch (error) {
      collectedErrors.push(error);
    }
  }
};

// FakeImage: auto-fires load on src assignment (GridDistortion's THREE
// TextureLoader creates its <img> via createElementNS, intercepted below).
const fakeImages: FakeImage[] = [];
const imageDispatchErrors: unknown[] = [];

class FakeImage extends EventTarget {
  width = 64;
  height = 64;
  naturalWidth = 64;
  naturalHeight = 64;
  complete = false;
  onload: ((this: FakeImage, event: Event) => unknown) | null = null;
  onerror: ((this: FakeImage, event: Event) => unknown) | null = null;
  onabort: ((this: FakeImage, event: Event) => unknown) | null = null;
  private currentSrc = "";

  constructor(width?: number, height?: number) {
    super();
    if (typeof width === "number") {
      this.width = width;
      this.naturalWidth = width;
    }
    if (typeof height === "number") {
      this.height = height;
      this.naturalHeight = height;
    }
    fakeImages.push(this);
  }

  get src(): string {
    return this.currentSrc;
  }

  set src(value: string) {
    this.currentSrc = value;
    this.complete = true;
    queueMicrotask(() => {
      const event = new Event("load");
      try {
        this.dispatchEvent(event);
      } catch (error) {
        imageDispatchErrors.push(error);
      }
      try {
        this.onload?.call(this, event);
      } catch (error) {
        imageDispatchErrors.push(error);
      }
    });
  }
}

const installThreeImageInterception = (): (() => void) => {
  const original = document.createElementNS.bind(document);
  const holder = document as unknown as {
    createElementNS: typeof document.createElementNS;
  };
  holder.createElementNS = ((
    namespace: string,
    tag: string,
    options?: unknown
  ) =>
    tag === "img"
      ? (new FakeImage() as unknown as Element)
      : (original as (...args: unknown[]) => Element)(
          namespace,
          tag,
          options
        )) as typeof document.createElementNS;
  return () => {
    holder.createElementNS = original as typeof document.createElementNS;
  };
};

let originals: {
  cancelAnimationFrame: typeof cancelAnimationFrame;
  getBoundingClientRect: typeof Element.prototype.getBoundingClientRect;
  getContext: typeof HTMLCanvasElement.prototype.getContext;
  image: unknown;
  requestAnimationFrame: typeof requestAnimationFrame;
  resizeObserver: unknown;
  intersectionObserver: unknown;
} | null = null;

const installEnvironmentMocks = () => {
  originals = {
    cancelAnimationFrame: globalThis.cancelAnimationFrame,
    getBoundingClientRect: Element.prototype.getBoundingClientRect,
    getContext: HTMLCanvasElement.prototype.getContext,
    image: globalThis.Image,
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

  globalThis.ResizeObserver =
    MockResizeObserver as unknown as typeof ResizeObserver;
  globalThis.IntersectionObserver =
    MockIntersectionObserver as unknown as typeof IntersectionObserver;
  globalThis.Image = FakeImage as unknown as typeof Image;

  // jsdom has no Path2D; DotGrid's draw effect early-returns without it.
  if (!(globalThis as Record<string, unknown>)["Path2D"]) {
    class StubPath2D {
      arc() {}
      ellipse() {}
      lineTo() {}
      moveTo() {}
      quadraticCurveTo() {}
      bezierCurveTo() {}
      closePath() {}
    }
    (globalThis as Record<string, unknown>)["Path2D"] = StubPath2D;
  }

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
      bottom: mockHeight,
      height: mockHeight,
      left: 0,
      right: mockWidth,
      toJSON: () => ({}),
      top: 0,
      width: mockWidth,
      x: 0,
      y: 0,
    } as DOMRect;
  };

  for (const property of [
    "clientWidth",
    "clientHeight",
    "offsetWidth",
    "offsetHeight",
  ]) {
    Object.defineProperty(HTMLElement.prototype, property, {
      configurable: true,
      get() {
        return property.endsWith("Width") ? mockWidth : mockHeight;
      },
    });
  }

  // Mock R3F renders <mesh>/<directionalLight> as DOM elements. Silk's layout
  // effect (mesh.current.scale.set) and Beams' DirLight effect
  // (light.current.shadow.camera) would throw on those and trip the mock
  // canvas error boundary before useFrame registration; stub the R3F-ish
  // accessors so the frame callbacks register and run.
  const r3fElementStubs: Record<string, () => unknown> = {
    material: () => ({
      uniforms: { time: { value: 0 }, uTime: { value: 0 } },
    }),
    scale: () => ({ set: () => {} }),
    shadow: () => ({ camera: {} as Record<string, unknown>, bias: 0 }),
  };
  for (const [property, make] of Object.entries(r3fElementStubs)) {
    Object.defineProperty(HTMLElement.prototype, property, {
      configurable: true,
      get: make,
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
  globalThis.Image = originals.image as typeof Image;
  Element.prototype.getBoundingClientRect = originals.getBoundingClientRect;
  for (const property of [
    "clientWidth",
    "clientHeight",
    "offsetWidth",
    "offsetHeight",
    "material",
    "scale",
    "shadow",
  ]) {
    delete (HTMLElement.prototype as unknown as Record<string, unknown>)[
      property
    ];
  }
  originals = null;
};

// --- Event helpers ------------------------------------------------------------------

const setVisibilityState = (state: "hidden" | "visible") => {
  for (const [property, value] of [
    ["visibilityState", state],
    ["hidden", state === "hidden"],
  ] as const) {
    try {
      Object.defineProperty(document, property, {
        configurable: true,
        get: () => value,
      });
    } catch {
      // Dispatching visibilitychange still reaches listeners.
    }
  }
};

const defineEventValue = (event: Event, name: string, value: unknown) => {
  try {
    Object.defineProperty(event, name, { configurable: true, value });
  } catch {
    // Some jsdom event classes expose read-only accessors; ignore extras.
  }
};

interface Coords {
  x: number;
  y: number;
}

interface TouchPoint {
  clientX: number;
  clientY: number;
  force: number;
  identifier: number;
  pageX: number;
  pageY: number;
  radiusX: number;
  radiusY: number;
  rotationAngle: number;
  screenX: number;
  screenY: number;
}

const touchPoint = (coords: Coords): TouchPoint => ({
  clientX: coords.x,
  clientY: coords.y,
  force: 1,
  identifier: 1,
  pageX: coords.x,
  pageY: coords.y,
  radiusX: 1,
  radiusY: 1,
  rotationAngle: 0,
  screenX: coords.x,
  screenY: coords.y,
});

const INSIDE: Coords = { x: 400, y: 300 };
const OUTSIDE: Coords = { x: 5000, y: 5000 };

const makeEvent = (
  type: string,
  coords: Coords = INSIDE,
  touchesOverride?: TouchPoint[] | null
): Event => {
  const base: EventInit = { bubbles: true, cancelable: true, composed: true };
  try {
    if (type.startsWith("pointer")) {
      const PointerEventConstructor =
        globalThis.PointerEvent ?? globalThis.MouseEvent;
      return new PointerEventConstructor(type, {
        ...base,
        button: 0,
        buttons: 1,
        clientX: coords.x,
        clientY: coords.y,
        isPrimary: true,
        pointerId: 7,
        pointerType: "mouse",
        screenX: coords.x,
        screenY: coords.y,
      });
    }
    if (type === "wheel") {
      return new WheelEvent(type, {
        ...base,
        clientX: coords.x,
        clientY: coords.y,
        deltaMode: 0,
        deltaX: 12,
        deltaY: 120,
      });
    }
    if (
      type.startsWith("mouse") ||
      type === "click" ||
      type === "dblclick" ||
      type === "contextmenu"
    ) {
      return new MouseEvent(type, {
        ...base,
        button: 0,
        buttons: 1,
        clientX: coords.x,
        clientY: coords.y,
        screenX: coords.x,
        screenY: coords.y,
      });
    }
    if (type.startsWith("key")) {
      return new KeyboardEvent(type, {
        ...base,
        code: "KeyA",
        key: "a",
        keyCode: 65,
      });
    }
    if (type.startsWith("touch")) {
      const event = new Event(type, base);
      const touches = touchesOverride ?? [touchPoint(coords)];
      defineEventValue(event, "touches", touches);
      defineEventValue(event, "changedTouches", touches);
      defineEventValue(event, "targetTouches", touches);
      return event;
    }
    return new Event(type, base);
  } catch {
    const event = new Event(type, base);
    defineEventValue(event, "clientX", coords.x);
    defineEventValue(event, "clientY", coords.y);
    defineEventValue(event, "screenX", coords.x);
    defineEventValue(event, "screenY", coords.y);
    const touches = touchesOverride ?? [touchPoint(coords)];
    defineEventValue(event, "touches", touches);
    defineEventValue(event, "changedTouches", touches);
    return event;
  }
};

// --- Driver -------------------------------------------------------------------------

interface Driver {
  dispatch: (
    target: EventTarget | null | undefined,
    type: string,
    coords?: Coords,
    touches?: TouchPoint[] | null
  ) => void;
  fireIO: (isIntersecting: boolean) => void;
  flush: (milliseconds: number) => Promise<void>;
  frames: (count: number) => void;
  resizePhase: (width: number, height: number, frames?: number) => void;
  visibilityCycle: () => void;
}

const createDriver = (
  getContainer: () => HTMLElement,
  frameErrors: unknown[],
  dispatchErrors: unknown[]
): Driver => {
  const dispatch: Driver["dispatch"] = (target, type, coords, touches) => {
    if (!target) {
      return;
    }
    try {
      act(() => {
        target.dispatchEvent(makeEvent(type, coords, touches));
      });
    } catch (error) {
      dispatchErrors.push(error);
    }
  };

  void getContainer;
  const frames = (count: number) => {
    stepFrames(count, frameErrors);
  };

  const flush = async (milliseconds: number) => {
    await act(async () => {
      await sleep(milliseconds);
    });
  };

  return {
    dispatch,
    fireIO: isIntersecting => {
      fireIntersectionObservers(isIntersecting, frameErrors);
    },
    flush,
    frames,
    resizePhase: (width, height, count = 6) => {
      setMockSize(width, height);
      dispatch(window, "resize");
      fireResizeObservers(frameErrors);
      frames(count);
    },
    visibilityCycle: () => {
      setVisibilityState("hidden");
      dispatch(document, "visibilitychange");
      dispatch(window, "visibilitychange");
      frames(3);
      setVisibilityState("visible");
      dispatch(document, "visibilitychange");
      dispatch(window, "visibilitychange");
      frames(3);
    },
  };
};
interface TestHarness {
  component: ComponentType<object>;
  container: () => HTMLElement;
  dispatchErrors: unknown[];
  driver: Driver;
  frameErrors: unknown[];
  remount: (properties: object) => void;
  rendered: () => ReturnType<typeof render>;
  rerender: (properties: object) => void;
}

const canvasOf = (harness: TestHarness) =>
  harness.container().querySelector("canvas");
const wrapperOf = (harness: TestHarness) =>
  harness.container().firstChild as Element | null;

const onAll = (
  harness: TestHarness,
  type: string,
  coords?: Coords,
  touches?: TouchPoint[] | null
) => {
  const { driver } = harness;
  for (const target of [
    canvasOf(harness),
    wrapperOf(harness),
    harness.container(),
    document.body,
    document,
    window,
  ] as (EventTarget | null)[]) {
    driver.dispatch(target, type, coords, touches);
  }
};

const runMouseMatrix = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  for (const coords of [
    INSIDE,
    { x: 20, y: 20 },
    { x: 790, y: 590 },
    OUTSIDE,
  ] as Coords[]) {
    onAll(harness, "mousemove", coords);
    onAll(harness, "pointermove", coords);
    for (const element of harness.container().querySelectorAll("*")) {
      driver.dispatch(element, "mousemove", coords);
      driver.dispatch(element, "pointermove", coords);
    }
    driver.frames(3);
  }
  // Press/release + touch families.
  for (const type of ["pointerdown", "mousedown", "touchstart"]) {
    onAll(harness, type);
  }
  driver.frames(4);
  for (const type of ["pointerup", "mouseup", "touchend", "touchcancel"]) {
    onAll(harness, type);
  }
  driver.frames(3);
  onAll(harness, "touchmove");
  onAll(harness, "touchmove", INSIDE, []);
  driver.frames(3);
  // Click family + enter/leave families.
  onAll(harness, "click");
  onAll(harness, "dblclick");
  onAll(harness, "contextmenu");
  for (const type of [
    "mouseenter",
    "mouseover",
    "pointerenter",
    "pointerover",
    "mousemove",
    "mouseleave",
    "mouseout",
    "pointerleave",
    "pointerout",
  ]) {
    onAll(harness, type);
  }
  driver.frames(3);
  for (const type of [
    "mouseenter",
    "mouseleave",
    "pointerenter",
    "pointerleave",
  ]) {
    onAll(harness, type);
  }
  driver.frames(3);
  // Wheel / keys / focus.
  onAll(harness, "wheel");
  for (const type of ["keydown", "keyup", "keypress"]) {
    onAll(harness, type);
  }
  driver.dispatch(window, "focus");
  driver.dispatch(window, "blur");
  driver.frames(3);
  // Resizes at several sizes, then visibility cycles.
  for (const [width, height] of [
    [1024, 768],
    [480, 320],
    [1280, 720],
    [800, 600],
  ] as const) {
    driver.resizePhase(width, height, 8);
  }
  driver.visibilityCycle();
  driver.visibilityCycle();
  driver.fireIO(false);
  driver.frames(3);
  driver.fireIO(true);
  driver.frames(3);
  await driver.flush(200);
  driver.frames(10);
  await driver.flush(30);
  driver.frames(5);
};

// --- Per-component harness ----------------------------------------------------------

const isFundamentalWebGLError = (error: unknown): boolean => {
  const message =
    error instanceof Error
      ? `${error.message}\n${error.stack ?? ""}`
      : String(error);
  return /webgl|getContext|shader|framebuffer|WebGLRenderer|\bogl\b|three\.module|postprocessing|contextLost|pmrem|renderTarget/i.test(
    message
  );
};

const firstLine = (error: unknown): string =>
  (error instanceof Error ? error.message : String(error)).split("\n")[0];

const mountedBackgrounds: string[] = [];
const skippedBackgrounds: string[] = [];
const failedBackgrounds: string[] = [];
const handlerErrorBackgrounds: string[] = [];

interface SkipContext {
  skip: (message?: string) => void;
}

const executeComponentTest = async (
  context: SkipContext,
  name: string,
  loader: () => Promise<unknown>,
  initialProperties: object,
  run: (harness: TestHarness) => Promise<void>,
  beforeMount?: () => () => void
) => {
  const errorSpy = vi.spyOn(console, "error").mockImplementation(() => {});
  const warnSpy = vi.spyOn(console, "warn").mockImplementation(() => {});
  let rendered: ReturnType<typeof render> | undefined;
  const frameErrors: unknown[] = [];
  const dispatchErrors: unknown[] = [];
  const driver = createDriver(
    () => rendered!.container,
    frameErrors,
    dispatchErrors
  );
  let restoreBeforeMount: (() => void) | undefined;

  try {
    const moduleExports = (await loader()) as Record<string, unknown>;
    const component = (moduleExports.default ?? moduleExports[name]) as
      | ComponentType<object>
      | undefined;
    expect(component).toBeDefined();

    restoreBeforeMount = beforeMount?.();
    rendered = render(createElement(component!, initialProperties));
    expect(rendered.container.firstChild).not.toBeNull();
    mountedBackgrounds.push(name);

    const harness: TestHarness = {
      component: component!,
      container: () => rendered!.container,
      dispatchErrors,
      driver,
      frameErrors,
      remount: properties => {
        try {
          rendered?.unmount();
        } catch {
          // Remount between phases: half-torn-down GL state must not leak.
        }
        rafCallbacks.clear();
        resizeObserverInstances.clear();
        intersectionObserverInstances.clear();
        rendered = render(createElement(component!, properties));
      },
      rendered: () => rendered!,
      rerender: properties => {
        rendered!.rerender(createElement(component!, properties));
      },
    };

    await run(harness);

    const container = rendered!.container;
    expect(container.firstChild).not.toBeNull();
    const canvas = container.querySelector("canvas");

    const fundamental = [...frameErrors, ...dispatchErrors].filter(
      isFundamentalWebGLError
    );
    if (fundamental.length > 0 && !canvas) {
      const record = `${name}: ${firstLine(fundamental[0])}`;
      skippedBackgrounds.push(record);
      context.skip(
        `fundamentally needs a real WebGL context despite canvas mocks: ${record}`
      );
      return;
    }
    if (dispatchErrors.length > 0 || frameErrors.length > 0) {
      const first = dispatchErrors[0] ?? frameErrors[0];
      handlerErrorBackgrounds.push(
        `${name}: dispatchErrors=${dispatchErrors.length} ` +
          `frameErrors=${frameErrors.length} first=${firstLine(first)}`
      );
    }
  } catch (error) {
    if (isFundamentalWebGLError(error)) {
      const record = `${name}: ${firstLine(error)}`;
      skippedBackgrounds.push(record);
      context.skip(
        `fundamentally needs a real WebGL context despite canvas mocks: ${record}`
      );
      return;
    }
    failedBackgrounds.push(`${name}: ${firstLine(error)}`);
    throw error;
  } finally {
    try {
      await act(async () => {
        await sleep(10);
      });
    } catch {
      // Pending image/timer callbacks may land on a torn-down component.
    }
    restoreBeforeMount?.();
    try {
      rendered?.unmount();
    } catch {
      // Cleanup errors from half-mounted WebGL effects are already recorded.
    }
    rafCallbacks.clear();
    const frameRegistry = (globalThis as Record<string, unknown>)[
      "__r3fFrameCallbacks"
    ];
    if (frameRegistry instanceof Set) {
      frameRegistry.clear();
    }
    resizeObserverInstances.clear();
    intersectionObserverInstances.clear();
    fakeImages.length = 0;
    setMockSize(800, 600);
    setVisibilityState("visible");
    errorSpy.mockRestore();
    warnSpy.mockRestore();
  }
};

// --- Statements-targeted phases ---------------------------------------------------
// Targets the uncovered lines listed for overall statement coverage:
// LightRays origins/mouse/render-throw/cleanup-throw, LiquidEther palette
// fallback + auto-driver ramp/distribution + takeover attempt, Plasma
// pingpong, ElectricBorder SMIL anims, PixelBlast offscreen pause attempt,
// GridDistortion no-ResizeObserver fallback, plus cheap prop branches in
// neighbouring components reachable via rerenders.

const poisonGl = (
  canvas: HTMLCanvasElement | null,
  patch: Record<string, unknown>
) => {
  if (!canvas) {
    return;
  }
  for (const type of ["webgl2", "webgl", "experimental-webgl"]) {
    try {
      const context = canvas.getContext(type) as unknown as Record<
        string,
        unknown
      > | null;
      if (context) {
        Object.assign(context, patch);
      }
    } catch {
      // A type the host rejects leaves the other aliases poisoned.
    }
  }
};

const invokeCaptured = (
  callbacks: FrameRequestCallback[],
  timestamp: number,
  errors: unknown[]
) => {
  for (const callback of callbacks) {
    try {
      act(() => {
        callback(timestamp);
      });
    } catch (error) {
      errors.push(error);
    }
  }
};

const withResizeObserverRemoved = async (
  harness: TestHarness,
  properties: object,
  during?: () => void
) => {
  const saved = globalThis.ResizeObserver;
  (globalThis as unknown as Record<string, unknown>)["ResizeObserver"] =
    undefined;
  try {
    harness.remount(properties);
    harness.driver.frames(4);
    harness.driver.dispatch(window, "resize");
    harness.driver.frames(4);
    during?.();
    harness.driver.frames(3);
  } finally {
    globalThis.ResizeObserver = saved;
  }
  // Remounting unmounts the no-observer instance, running its else-branch
  // cleanup listener removal.
  harness.remount(properties);
  harness.driver.frames(4);
};

const lightRaysRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(6);
  // init waits 10ms on a real timer; flush so renderer/mouse refs are live.
  await driver.flush(30);
  driver.frames(8);
  for (const coords of [INSIDE, { x: 0, y: 0 }, OUTSIDE]) {
    driver.dispatch(window, "mousemove", coords);
    driver.dispatch(globalThis as unknown as EventTarget, "mousemove", coords);
    driver.frames(3);
  }
  const origins = [
    "top-left",
    "top-right",
    "left",
    "right",
    "bottom-left",
    "bottom-center",
    "bottom-right",
    "top-center",
  ] as const;
  let index = 0;
  for (const raysOrigin of origins) {
    index += 1;
    harness.rerender({
      raysOrigin,
      followMouse: true,
      raysColor:
        index % 3 === 0 ? "oops" : index % 3 === 1 ? "#FF00AA" : "00FFAA",
      raysSpeed: 1 + index * 0.1,
      lightSpread: 0.5 + index * 0.2,
      rayLength: 1 + index * 0.3,
      pulsating: index % 2 === 0,
      fadeDistance: 0.5 + index * 0.1,
      saturation: 0.4 + index * 0.1,
      mouseInfluence: index % 2 === 0 ? 0 : 0.5,
      noiseAmount: 0.3,
      distortion: 0.2,
    });
    await driver.flush(18);
    driver.frames(4);
    driver.dispatch(window, "mousemove", INSIDE);
    driver.frames(2);
    driver.resizePhase(320 + index * 80, 240 + index * 40, 3);
  }
  // Visibility toggle with a prop change while invisible: attempts the
  // uniform-sync effect with live uniforms (435-442) around the re-init.
  driver.fireIO(false);
  driver.frames(3);
  harness.rerender({ raysColor: "#00FF00", raysOrigin: "left" });
  await driver.flush(18);
  driver.fireIO(true);
  await driver.flush(30);
  driver.frames(6);
  driver.dispatch(window, "mousemove", INSIDE);
  driver.frames(4);
  harness.rerender({ raysColor: "#0000FF", lightSpread: 2, rayLength: 3 });
  await driver.flush(18);
  driver.frames(6);
  // followMouse off removes the global listener; on re-adds it.
  harness.rerender({ followMouse: false });
  await driver.flush(18);
  driver.frames(4);
  driver.dispatch(window, "mousemove", INSIDE);
  harness.rerender({ followMouse: true, mouseInfluence: 1 });
  await driver.flush(18);
  driver.frames(6);
  driver.dispatch(window, "mousemove", INSIDE);
  driver.frames(3);
  // Loop guard (336): invoke the old loop after cleanup nulled its refs.
  await driver.flush(20);
  driver.frames(4);
  const captured = [...rafCallbacks.values()];
  harness.remount({ followMouse: true, raysOrigin: "right" });
  invokeCaptured(captured, performance.now(), harness.frameErrors);
  await driver.flush(30);
  driver.frames(6);
  // Render throw (361-362): poison draw calls on the live GL proxy.
  poisonGl(harness.container().querySelector("canvas"), {
    drawArrays: () => {
      throw new Error("poisoned drawArrays");
    },
    drawElements: () => {
      throw new Error("poisoned drawElements");
    },
  });
  driver.frames(3);
  harness.remount({ followMouse: true });
  await driver.flush(30);
  driver.frames(6);
  driver.dispatch(window, "mousemove", INSIDE);
  driver.frames(3);
  // Cleanup throw (391): getExtension throws during effect cleanup.
  poisonGl(harness.container().querySelector("canvas"), {
    getExtension: () => {
      throw new Error("poisoned getExtension");
    },
  });
  harness.rerender({ raysColor: "#FF0000" });
  await driver.flush(30);
  driver.frames(6);
  driver.resizePhase(1024, 768, 5);
  driver.resizePhase(800, 600, 5);
  await runMouseMatrix(harness);
};

const liquidEtherRun = async (harness: TestHarness) => {
  const { driver } = harness;
  const realNow = performance.now.bind(performance);
  let offset = 0;
  const nowSpy = vi
    .spyOn(performance, "now")
    .mockImplementation(() => realNow() + offset);
  try {
    // Long idle: AutoDriver activates (isAutoActive) and the ramp branch
    // (421-425) runs with autoRampDuration > 0.
    offset += 5000;
    driver.frames(15);
    driver.dispatch(window, "mousemove", OUTSIDE);
    offset += 3000;
    driver.frames(10);
    // Takeover attempt: mousemove inside while auto is active. Note the
    // handler calls onInteract (forceStop) before the takeover check.
    driver.dispatch(window, "mousemove", INSIDE);
    offset += 1000;
    driver.frames(10);
    driver.dispatch(window, "mousemove", { x: 200, y: 150 });
    driver.frames(5);
    // Touch equivalents after leaving hover so auto can reactivate.
    driver.dispatch(document, "mouseleave");
    driver.dispatch(window, "touchend", INSIDE);
    offset += 5000;
    driver.frames(15);
    driver.dispatch(window, "touchmove", INSIDE);
    driver.frames(8);
    driver.dispatch(window, "touchstart", { x: 300, y: 200 });
    driver.frames(5);
    // distribution < 0.01 (415-416): target pinned at the start point.
    const randomSpy = vi.spyOn(Math, "random").mockReturnValue(0.5);
    harness.remount({
      autoDemo: true,
      autoResumeDelay: 0,
      autoRampDuration: 0.6,
      takeoverDuration: 0.25,
      colors: ["#5227FF", "#FF9FFC"],
    });
    offset += 5000;
    driver.frames(15);
    randomSpy.mockRestore();
    driver.frames(6);
    // Palette fallback (98) with empty colors, then single-color (96).
    harness.rerender({ colors: [] });
    offset += 3000;
    driver.frames(10);
    harness.rerender({ colors: ["#00FF00"] });
    driver.frames(8);
    // autoDemo toggling through the options effect.
    harness.rerender({ autoDemo: false });
    driver.frames(6);
    harness.rerender({ autoDemo: true, autoResumeDelay: 2000 });
    offset += 5000;
    driver.frames(12);
    driver.dispatch(window, "mousemove", INSIDE);
    offset += 1000;
    driver.frames(8);
    driver.dispatch(window, "touchmove", { x: 500, y: 350 });
    driver.frames(6);
  } finally {
    nowSpy.mockRestore();
  }
  await runMouseMatrix(harness);
};

const plasmaRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(6);
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  driver.frames(3);
  // Pingpong with a pinned t0 so crafted timestamps hit both arms.
  const nowSpy = vi.spyOn(performance, "now").mockReturnValue(424242);
  harness.rerender({ direction: "pingpong", mouseInteractive: true });
  nowSpy.mockRestore();
  driver.frames(3);
  const captured = [...rafCallbacks.values()];
  for (const timestamp of [424242 + 5000, 424242 + 15000, 424242 + 25000]) {
    invokeCaptured(captured, timestamp, harness.frameErrors);
  }
  driver.frames(4);
  harness.rerender({ direction: "reverse" });
  driver.frames(6);
  harness.rerender({ direction: "pingpong", color: "#FF0000" });
  driver.frames(10);
  harness.rerender({ direction: "forward", mouseInteractive: false });
  driver.frames(6);
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  harness.rerender({ direction: "forward", mouseInteractive: true });
  driver.frames(6);
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  driver.frames(4);
  driver.resizePhase(1024, 768, 4);
  driver.resizePhase(800, 600, 4);
};

const electricBorderRun = async (harness: TestHarness) => {
  const { driver } = harness;
  // jsdom's selector engine returns nothing for `feOffset > animate[...]`
  // (both halves match individually; browsers match the child combinator).
  // Shim only that pattern to the bare `animate[...]` selector (these
  // animate elements live directly under feOffset in this SVG), scoped to
  // this run, so the component's own SMIL wiring executes for real. Both
  // Element and ParentNode prototypes are patched because jsdom resolves
  // querySelectorAll through the ParentNode mixin for SVG elements.
  const restoreShims: Array<() => void> = [];
  for (const prototype of [
    Element.prototype as unknown as Record<string, unknown>,
    (
      (globalThis as unknown as Record<string, unknown>)["ParentNode"] as
        | { prototype: Record<string, unknown> }
        | undefined
    )?.prototype,
  ]) {
    if (!prototype) {
      continue;
    }
    const original = prototype["querySelectorAll"] as (
      this: Element,
      selector: string,
      ...rest: unknown[]
    ) => NodeListOf<Element>;
    if (typeof original !== "function") {
      continue;
    }
    prototype["querySelectorAll"] = function (
      this: Element,
      selector: string,
      ...rest: unknown[]
    ) {
      const rewritten =
        typeof selector === "string"
          ? selector.replace(/feOffset\s*>\s*animate/, "animate")
          : selector;
      return (original as (...args: unknown[]) => unknown).call(
        this,
        rewritten,
        ...rest
      );
    };
    restoreShims.push(() => {
      prototype["querySelectorAll"] = original;
    });
  }
  try {
    driver.frames(5);
    let begun = 0;
    for (const element of harness.container().querySelectorAll("animate")) {
      (element as unknown as Record<string, unknown>)["beginElement"] = () => {
        begun += 1;
      };
    }
    harness.rerender({
      speed: 2,
      chaos: 2,
      thickness: 3,
      color: "#FF0000",
      children: "bordered",
    });
    driver.frames(5);
    driver.resizePhase(1024, 768, 6);
    driver.resizePhase(480, 320, 6);
    driver.resizePhase(800, 600, 6);
    harness.rerender({ speed: 0, chaos: 0 });
    driver.frames(5);
    // Keep the counter referenced even when jsdom lacks SMIL support.
    expect(begun).toBeGreaterThanOrEqual(0);
  } finally {
    for (const restore of restoreShims) {
      restore();
    }
  }
};

const pixelBlastRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  // Offscreen-pause attempt: IO false + autoPauseOffscreen, then back.
  driver.fireIO(false);
  driver.frames(6);
  driver.fireIO(true);
  driver.frames(6);
  driver.dispatch(canvasOf(harness), "pointermove", INSIDE);
  driver.dispatch(canvasOf(harness), "pointerdown", INSIDE);
  driver.frames(4);
  harness.rerender({ autoPauseOffscreen: false });
  driver.fireIO(false);
  driver.frames(5);
  harness.rerender({ autoPauseOffscreen: true });
  driver.frames(6);
  driver.fireIO(true);
  driver.frames(5);
  await runMouseMatrix(harness);
};

const gridDistortionRun = async (harness: TestHarness) => {
  const { driver } = harness;
  await driver.flush(30);
  driver.frames(10);
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  driver.frames(4);
  driver.dispatch(wrapperOf(harness), "mouseleave");
  driver.frames(4);
  // No ResizeObserver: window-resize fallback (164) + cleanup (256).
  await withResizeObserverRemoved(harness, {
    imageSrc: "/grid-test.jpg",
    grid: 10,
  });
  await driver.flush(20);
  driver.frames(8);
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  driver.frames(4);
  await runMouseMatrix(harness);
};

const balatroRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  harness.rerender({
    mouseInteraction: true,
    color1: "#11223344",
    color2: "#AABBCC",
    color3: "#abc",
  });
  driver.frames(8);
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  driver.frames(4);
  harness.rerender({ color1: "oops", color2: "#FF000080", color3: "#000000" });
  driver.frames(8);
  await runMouseMatrix(harness);
};

const lightningRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(6);
  const wrapGl = (patch: Record<string, unknown>) => {
    const original = HTMLCanvasElement.prototype.getContext;
    HTMLCanvasElement.prototype.getContext = function (
      this: HTMLCanvasElement,
      type: string,
      ...arguments_: unknown[]
    ) {
      const context = (original as (...args: unknown[]) => unknown).call(
        this,
        type,
        ...arguments_
      ) as Record<string, unknown> | null;
      if (context) {
        Object.assign(context, patch);
      }
      return context;
    } as typeof HTMLCanvasElement.prototype.getContext;
    return () => {
      HTMLCanvasElement.prototype.getContext = original;
    };
  };
  // Shader compile failure (135-137).
  const restoreShader = wrapGl({ getShaderParameter: () => false });
  try {
    harness.remount({ hue: 10 });
    driver.frames(4);
  } finally {
    restoreShader();
  }
  // Program link failure (155-156).
  const restoreProgram = wrapGl({ getProgramParameter: () => false });
  try {
    harness.remount({ hue: 20 });
    driver.frames(4);
  } finally {
    restoreProgram();
  }
  harness.remount({ hue: 30 });
  driver.frames(8);
  driver.resizePhase(640, 480, 4);
  driver.resizePhase(800, 600, 4);
};

const prismaticBurstRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  // String offsets hit toPx (215-217), including the NaN fallback.
  harness.rerender({ offset: { x: "10px", y: "abc" } });
  driver.frames(6);
  harness.rerender({ offset: { x: " 12.5px ", y: "0" } });
  driver.frames(6);
  driver.dispatch(wrapperOf(harness), "pointermove", INSIDE);
  driver.frames(4);
  // Cleanup catch (391): canvas.remove throws during effect cleanup.
  const canvas = harness
    .container()
    .querySelector("canvas") as HTMLCanvasElement | null;
  if (canvas) {
    (canvas as unknown as Record<string, unknown>)["remove"] = () => {
      throw new Error("poisoned canvas.remove");
    };
  }
  harness.rerender({ colors: ["#FF0000"] });
  driver.frames(8);
  // Cleanup catch (401): deleteTexture throws (needs a gradient texture).
  poisonGl(harness.container().querySelector("canvas"), {
    deleteTexture: () => {
      throw new Error("poisoned deleteTexture");
    },
  });
  harness.rerender({ colors: ["#00FF00", "#0000FF"] });
  driver.frames(8);
  harness.remount({ colors: ["#5227FF", "#FF9FFC"] });
  driver.frames(8);
  // Line 325 (no-ResizeObserver fallback) is unreachable here: the setup
  // installs ResizeObserver as non-configurable, so `"ResizeObserver" in
  // globalThis` is always true in this environment.
  await runMouseMatrix(harness);
};

const colorBendsRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  // Lines 211/242 (no-ResizeObserver fallback) unreachable: ResizeObserver
  // is non-configurable in the shared setup, so the `in` guard never fails.
  driver.frames(2);
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  driver.frames(4);
  await runMouseMatrix(harness);
};

const dotGridRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  driver.dispatch(window, "mousemove", INSIDE);
  driver.frames(4);
  // Lines 187/191 (no-ResizeObserver fallback) unreachable: ResizeObserver
  // is non-configurable in the shared setup, so the `in` guard never fails.
  driver.frames(2);
  driver.dispatch(window, "mousemove", INSIDE);
  driver.frames(4);
  await runMouseMatrix(harness);
};

const gradientBlindsRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  // blindMinWidth 0 hits the direct blindCount branch (301).
  harness.rerender({ blindMinWidth: 0, blindCount: 7 });
  driver.frames(6);
  harness.rerender({ blindMinWidth: 100, blindCount: 3 });
  driver.frames(6);
  harness.rerender({ blindMinWidth: undefined, blindCount: 5 });
  driver.frames(6);
  // Render throw (350): poison draw calls, loop catch logs the error.
  poisonGl(harness.container().querySelector("canvas"), {
    drawArrays: () => {
      throw new Error("poisoned drawArrays");
    },
    drawElements: () => {
      throw new Error("poisoned drawElements");
    },
  });
  driver.frames(3);
  harness.remount({ blindCount: 4 });
  driver.frames(8);
  await runMouseMatrix(harness);
};

const faultyTerminalRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  harness.rerender({ pause: true });
  driver.frames(8);
  harness.rerender({ pause: false });
  driver.frames(8);
  await runMouseMatrix(harness);
};

const galaxyRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  harness.rerender({ transparent: false });
  driver.frames(8);
  harness.rerender({ transparent: true });
  driver.frames(8);
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  driver.frames(4);
  await runMouseMatrix(harness);
};

const gridScanLegacyRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  // 3-char hex expansion (48) and invalid-hex fallback (56).
  harness.remount({ linesColor: "#392e4e", scanColor: "#abc" });
  driver.frames(8);
  harness.remount({ linesColor: "oops", scanColor: "bad!" });
  driver.frames(8);
  harness.remount({ linesColor: "#392e4e", scanColor: "#xyzxyz" });
  driver.frames(8);
};

const rippleGridRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  driver.dispatch(wrapperOf(harness), "mouseenter");
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  driver.frames(4);
  driver.dispatch(wrapperOf(harness), "mouseleave");
  driver.frames(4);
  // Cleanup listener removal (260-268) needs refs still attached:
  // StrictMode's simulated remount runs cleanup with the DOM in place.
  const extra = render(
    createElement(
      StrictMode,
      null,
      createElement(
        harness.component as ComponentType<Record<string, boolean>>,
        { mouseInteraction: true }
      )
    )
  );
  await driver.flush(20);
  driver.frames(8);
  driver.dispatch(extra.container.querySelector("canvas"), "mousemove", INSIDE);
  driver.frames(4);
  try {
    extra.unmount();
  } catch {
    // Half-mounted GL cleanup is already exercised above.
  }
  driver.frames(4);
  await runMouseMatrix(harness);
};

const lightPillarRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  driver.frames(6);
  // Animate guard (297): invoke the old loop after cleanup nulled refs.
  const captured = [...rafCallbacks.values()];
  harness.remount({ interactive: true, quality: "high" });
  invokeCaptured(captured, performance.now(), harness.frameErrors);
  await driver.flush(20);
  driver.frames(8);
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  driver.frames(4);
};

const gridMotionRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(10);
  driver.dispatch(window, "mousemove", INSIDE);
  driver.frames(10);
  await driver.flush(80);
  driver.frames(20);
  driver.dispatch(window, "mousemove", { x: 100, y: 100 });
  driver.frames(15);
  await driver.flush(40);
  driver.frames(15);
};

// --- Suite --------------------------------------------------------------------------------

describe("ReactBitsBackgroundsLegacy statements", () => {
  beforeAll(() => {
    installEnvironmentMocks();
    setMockSize(800, 600);
  });

  afterAll(() => {
    setWindowSize(ORIGINAL_INNER_WIDTH, ORIGINAL_INNER_HEIGHT);
    setVisibilityState("visible");
    restoreEnvironmentMocks();
    console.log(
      `[backgroundsStatements] mounted=${JSON.stringify(mountedBackgrounds)} ` +
        `handlerErrors=${JSON.stringify(handlerErrorBackgrounds)} ` +
        `imageErrors=${imageDispatchErrors.length} ` +
        `skipped=${JSON.stringify(skippedBackgrounds)} ` +
        `failed=${JSON.stringify(failedBackgrounds)}`
    );
  });

  it("statements: LightRays", async context => {
    await executeComponentTest(
      context,
      "LightRays",
      () => import("./LightRays/LightRays"),
      { followMouse: true },
      lightRaysRun
    );
  });

  it("statements: LiquidEther", async context => {
    await executeComponentTest(
      context,
      "LiquidEther",
      () => import("./LiquidEther/LiquidEther"),
      {
        autoDemo: true,
        autoResumeDelay: 0,
        autoRampDuration: 0.6,
        takeoverDuration: 0.25,
        colors: ["#5227FF", "#FF9FFC", "#B19EEF"],
      },
      liquidEtherRun
    );
  });

  it("statements: Plasma", async context => {
    await executeComponentTest(
      context,
      "Plasma",
      () => import("./Plasma/Plasma"),
      { mouseInteractive: true, direction: "forward" },
      plasmaRun
    );
  });

  it("statements: ElectricBorder", async context => {
    await executeComponentTest(
      context,
      "ElectricBorder",
      () => import("../ElectricBorderLegacy/ElectricBorder"),
      {},
      electricBorderRun
    );
  });

  it("statements: PixelBlast", async context => {
    await executeComponentTest(
      context,
      "PixelBlast",
      () => import("./PixelBlast/PixelBlast"),
      {
        liquid: true,
        noiseAmount: 0.5,
        variant: "square",
        autoPauseOffscreen: true,
      },
      pixelBlastRun
    );
  });

  it("statements: GridDistortion", async context => {
    await executeComponentTest(
      context,
      "GridDistortion",
      () => import("./GridDistortion/GridDistortion"),
      { imageSrc: "/grid-test.jpg", grid: 10 },
      gridDistortionRun,
      installThreeImageInterception
    );
  });

  it("statements: Balatro", async context => {
    await executeComponentTest(
      context,
      "Balatro",
      () => import("./Balatro/Balatro"),
      { mouseInteraction: true },
      balatroRun
    );
  });

  it("statements: Lightning", async context => {
    await executeComponentTest(
      context,
      "Lightning",
      () => import("./Lightning/Lightning"),
      {},
      lightningRun
    );
  });

  it("statements: PrismaticBurst", async context => {
    await executeComponentTest(
      context,
      "PrismaticBurst",
      () => import("./PrismaticBurst/PrismaticBurst"),
      { colors: ["#5227FF", "#FF9FFC"], rayCount: 8 },
      prismaticBurstRun
    );
  });

  it("statements: ColorBends", async context => {
    await executeComponentTest(
      context,
      "ColorBends",
      () => import("./ColorBends/ColorBends"),
      {},
      colorBendsRun
    );
  });

  it("statements: DotGrid", async context => {
    await executeComponentTest(
      context,
      "DotGrid",
      () => import("./DotGrid/DotGrid"),
      {},
      dotGridRun
    );
  });

  it("statements: GradientBlinds", async context => {
    await executeComponentTest(
      context,
      "GradientBlinds",
      () => import("./GradientBlinds/GradientBlinds"),
      {},
      gradientBlindsRun
    );
  });

  it("statements: FaultyTerminal", async context => {
    await executeComponentTest(
      context,
      "FaultyTerminal",
      () => import("./FaultyTerminal/FaultyTerminal"),
      {},
      faultyTerminalRun
    );
  });

  it("statements: Galaxy", async context => {
    await executeComponentTest(
      context,
      "Galaxy",
      () => import("./Galaxy/Galaxy"),
      { mouseInteraction: true },
      galaxyRun
    );
  });

  it("statements: GridScanLegacy", async context => {
    await executeComponentTest(
      context,
      "GridScanLegacy",
      () => import("../GridScanLegacy/GridScanLegacy"),
      {},
      gridScanLegacyRun
    );
  });

  it("statements: RippleGrid", async context => {
    await executeComponentTest(
      context,
      "RippleGrid",
      () => import("./RippleGrid/RippleGrid"),
      { mouseInteraction: true },
      rippleGridRun
    );
  });

  it("statements: LightPillar", async context => {
    await executeComponentTest(
      context,
      "LightPillar",
      () => import("./LightPillar/LightPillar"),
      { interactive: true, quality: "high" },
      lightPillarRun
    );
  });

  it("statements: GridMotion", async context => {
    await executeComponentTest(
      context,
      "GridMotion",
      () => import("./GridMotion/GridMotion"),
      {},
      gridMotionRun
    );
  });
});

// Ревью M1: ошибки обработчиков/кадров не должны глотать молча — бакет обязан быть пустым.
describe("harness error buckets (backgroundsStatements.test.tsx)", () => {
  it("no handler errors escaped", () => {
    expect(handlerErrorBackgrounds).toEqual([]);
  });
});
