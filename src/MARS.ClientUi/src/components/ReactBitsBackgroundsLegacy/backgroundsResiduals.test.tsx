import { act, render } from "@testing-library/react";
import { type ComponentType, createElement, type ReactNode } from "react";
import { afterAll, beforeAll, describe, expect, it, vi } from "vitest";

// Harness techniques reused from backgroundsDeep.test.tsx: GL-proxy canvas
// contexts, manual rAF stepping, mutable-size persistent observers,
// FakeImage load firing, R3F useFrame registry. This suite only adds the
// residual per-component phases (see uncovered.txt lines for these files).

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

// --- Component-specific residual phases ------------------------------------------------

const liquidEtherRun = async (harness: TestHarness) => {
  const { driver } = harness;
  // autoResumeDelay 0 + no hover: AutoDriver.update reaches setNormalized;
  // isViscous reaches the Viscous.update pass in Simulation.update.
  driver.frames(40);
  driver.dispatch(window, "mousemove", OUTSIDE);
  driver.frames(10);
  // User takeover path (setCoords) + touch drivers.
  driver.dispatch(window, "mousemove", INSIDE);
  driver.frames(10);
  driver.dispatch(window, "touchstart", INSIDE);
  driver.dispatch(window, "touchmove", { x: 500, y: 350 });
  driver.frames(6);
  driver.dispatch(window, "touchend", INSIDE);
  driver.dispatch(document, "mouseleave");
  driver.frames(20);
  // Prop changes re-apply sim options (viscous/iterations/dt branches).
  harness.rerender({
    isViscous: true,
    viscous: 12,
    iterationsViscous: 6,
    iterationsPoisson: 6,
    dt: 0.02,
    autoDemo: true,
    autoResumeDelay: 0,
    autoRampDuration: 0,
  });
  driver.frames(30);
  harness.rerender({
    isViscous: false,
    iterationsViscous: 4,
    iterationsPoisson: 4,
    autoDemo: false,
    autoResumeDelay: 0,
  });
  driver.frames(15);
  await runMouseMatrix(harness);
  // Matrix hovered inside; leave again so the auto driver can resume.
  driver.dispatch(document, "mouseleave");
  driver.dispatch(window, "touchend", INSIDE);
  driver.frames(25);
};

const prismaticRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  // onPointer is bound on the container; onVis (empty) on document.
  for (const coords of [INSIDE, { x: 0, y: 0 }, OUTSIDE, { x: 799, y: 599 }]) {
    driver.dispatch(wrapperOf(harness), "pointermove", coords);
    driver.dispatch(canvasOf(harness), "pointermove", coords);
    driver.frames(4);
  }
  driver.dispatch(document, "visibilitychange");
  setVisibilityState("hidden");
  driver.dispatch(document, "visibilitychange");
  driver.frames(5);
  setVisibilityState("visible");
  driver.dispatch(document, "visibilitychange");
  driver.frames(5);
  // hexToRgb01 branches: 3-char, 6-char, 8-char, invalid, padded, no-#.
  harness.rerender({
    colors: ["#abc", "#112233", "#11223344", "oops", " #AABBCC ", "aabbcc"],
    rayCount: 12,
    offset: { x: 10, y: 20 },
  });
  driver.frames(8);
  driver.dispatch(wrapperOf(harness), "pointermove", INSIDE);
  driver.frames(4);
  harness.rerender({ colors: [] });
  driver.frames(6);
  harness.rerender({
    colors: ["#123456"],
    intensity: 3,
    speed: 2,
    animationType: "hover",
    distort: 1,
    paused: true,
    rayCount: 0,
  });
  driver.frames(8);
  harness.rerender({ paused: false, animationType: "rotate" });
  driver.frames(6);
  await runMouseMatrix(harness);
};

const dotGridRun = async (harness: TestHarness) => {
  const { driver } = harness;
  // Path2D stub is installed in installEnvironmentMocks, so draw() runs.
  driver.frames(12);
  driver.dispatch(window, "mousemove", INSIDE);
  await driver.flush(70); // DotGrid throttle window is 50ms
  driver.dispatch(window, "mousemove", { x: 500, y: 400 });
  driver.frames(8);
  driver.dispatch(window, "click", INSIDE);
  driver.frames(10);
  // Rerender replaces the draw effect (cleanup at line 177 runs).
  harness.rerender({
    baseColor: "#FF0000",
    activeColor: "#00FF00",
    proximity: 200,
    dotSize: 10,
    gap: 20,
  });
  driver.frames(10);
  driver.dispatch(window, "mousemove", INSIDE);
  driver.frames(6);
  harness.rerender({ baseColor: "#5227FF", activeColor: "#5227FF" });
  driver.frames(8);
  driver.resizePhase(1024, 768, 6);
  driver.resizePhase(480, 320, 6);
  driver.frames(6);
  await runMouseMatrix(harness);
};

const gridDistortionRun = async (harness: TestHarness) => {
  const { driver } = harness;
  await driver.flush(30); // FakeImage microtask fires TextureLoader load
  driver.frames(12);
  for (const coords of [INSIDE, { x: 100, y: 500 }, OUTSIDE]) {
    driver.dispatch(wrapperOf(harness), "mousemove", coords);
    driver.dispatch(canvasOf(harness), "mousemove", coords);
    driver.frames(4);
  }
  driver.dispatch(wrapperOf(harness), "mouseleave");
  driver.frames(6);
  driver.resizePhase(1024, 768, 6);
  await driver.flush(20);
  driver.frames(6);
  await runMouseMatrix(harness);
};

const rippleGridRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  for (const coords of [INSIDE, { x: 0, y: 0 }, OUTSIDE]) {
    driver.dispatch(wrapperOf(harness), "mousemove", coords);
    driver.frames(4);
  }
  driver.dispatch(wrapperOf(harness), "mouseenter");
  driver.frames(4);
  driver.dispatch(wrapperOf(harness), "mousemove", { x: 600, y: 200 });
  driver.frames(3);
  driver.dispatch(wrapperOf(harness), "mouseleave");
  driver.frames(4);
  harness.rerender({
    mouseInteraction: true,
    mouseInteractionRadius: 2,
    gridColor: "#FF0000",
  });
  driver.frames(8);
  driver.dispatch(wrapperOf(harness), "mouseenter");
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  driver.frames(4);
  driver.dispatch(wrapperOf(harness), "mouseleave");
  driver.frames(4);
  harness.rerender({ mouseInteraction: false });
  driver.frames(6);
  harness.rerender({ mouseInteraction: true });
  driver.frames(6);
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  driver.frames(4);
  await runMouseMatrix(harness);
};

const genericMouseRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  for (const coords of [INSIDE, { x: 0, y: 0 }, { x: 799, y: 599 }, OUTSIDE]) {
    onAll(harness, "mousemove", coords);
    onAll(harness, "pointermove", coords);
    driver.frames(4);
  }
  for (const type of ["mouseenter", "mouseleave", "pointerleave"]) {
    onAll(harness, type);
    driver.frames(2);
  }
  await runMouseMatrix(harness);
};

const lightRaysRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  // handleMouseMove is bound on globalThis when followMouse is on.
  for (const coords of [INSIDE, { x: 0, y: 0 }, OUTSIDE]) {
    driver.dispatch(window, "mousemove", coords);
    driver.dispatch(document.body, "mousemove", coords);
    driver.frames(4);
  }
  harness.rerender({ followMouse: false });
  driver.frames(6);
  driver.dispatch(window, "mousemove", INSIDE);
  driver.frames(4);
  harness.rerender({ followMouse: true, mouseInfluence: 1 });
  driver.frames(8);
  driver.dispatch(window, "mousemove", INSIDE);
  driver.frames(4);
  await runMouseMatrix(harness);
};

const plasmaRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  for (const coords of [INSIDE, { x: 50, y: 50 }, OUTSIDE]) {
    driver.dispatch(wrapperOf(harness), "mousemove", coords);
    driver.dispatch(canvasOf(harness), "mousemove", coords);
    driver.frames(4);
  }
  harness.rerender({ mouseInteractive: false });
  driver.frames(6);
  harness.rerender({ mouseInteractive: true, color: "#FF0000" });
  driver.frames(8);
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  driver.frames(4);
  await runMouseMatrix(harness);
};

const simpleToggleRun =
  (offProps: object, onPropsAgain: object) => async (harness: TestHarness) => {
    const { driver } = harness;
    driver.frames(8);
    for (const coords of [INSIDE, { x: 0, y: 0 }, OUTSIDE]) {
      driver.dispatch(wrapperOf(harness), "mousemove", coords);
      driver.dispatch(canvasOf(harness), "mousemove", coords);
      driver.frames(4);
    }
    driver.dispatch(wrapperOf(harness), "mouseenter");
    driver.dispatch(wrapperOf(harness), "mouseleave");
    driver.frames(4);
    harness.rerender(offProps);
    driver.frames(6);
    driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
    driver.frames(3);
    harness.rerender(onPropsAgain);
    driver.frames(8);
    driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
    driver.dispatch(canvasOf(harness), "mousemove", INSIDE);
    driver.dispatch(wrapperOf(harness), "mouseleave");
    driver.frames(4);
    await runMouseMatrix(harness);
  };

const gradientBlindsRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  for (const coords of [INSIDE, { x: 0, y: 0 }, OUTSIDE]) {
    driver.dispatch(canvasOf(harness), "pointermove", coords);
    driver.frames(4);
  }
  harness.rerender({ mouseDampening: 0 });
  driver.frames(8);
  driver.dispatch(canvasOf(harness), "pointermove", INSIDE);
  driver.frames(4);
  harness.rerender({ mouseDampening: 0.8 });
  driver.frames(8);
  driver.dispatch(canvasOf(harness), "pointermove", { x: 600, y: 100 });
  driver.frames(4);
  await runMouseMatrix(harness);
};

const pixelBlastRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  for (const coords of [INSIDE, { x: 100, y: 100 }, OUTSIDE]) {
    driver.dispatch(canvasOf(harness), "pointermove", coords);
    driver.dispatch(canvasOf(harness), "pointerdown", coords);
    driver.frames(4);
  }
  // liquidRadius writes go through the touch texture setter (line 687).
  harness.rerender({
    liquid: true,
    noiseAmount: 0.5,
    variant: "triangle",
    liquidRadius: 2.5,
  });
  driver.frames(8);
  driver.dispatch(canvasOf(harness), "pointermove", INSIDE);
  driver.dispatch(canvasOf(harness), "pointerdown", INSIDE);
  driver.frames(4);
  harness.rerender({
    liquid: true,
    noiseAmount: 0.5,
    variant: "diamond",
    liquidRadius: 0.5,
    color: "#00FF00",
  });
  driver.frames(8);
  driver.dispatch(canvasOf(harness), "pointermove", INSIDE);
  driver.frames(4);
  await runMouseMatrix(harness);
};

const r3fFrameRun = async (harness: TestHarness) => {
  // Silk/Beams bodies are useFrame callbacks registered in the mock registry.
  harness.driver.frames(30);
  await runMouseMatrix(harness);
};

const gridMotionRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(6);
  for (const coords of [INSIDE, { x: 0, y: 0 }, OUTSIDE]) {
    driver.dispatch(window, "mousemove", coords);
    driver.dispatch(document.body, "mousemove", coords);
    driver.frames(4);
  }
  await driver.flush(80);
  driver.frames(10);
  await runMouseMatrix(harness);
};

const liquidChromeRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  for (const coords of [INSIDE, { x: 0, y: 0 }, OUTSIDE]) {
    driver.dispatch(wrapperOf(harness), "mousemove", coords);
    driver.frames(3);
  }
  driver.dispatch(wrapperOf(harness), "touchmove", INSIDE);
  driver.frames(4);
  driver.dispatch(wrapperOf(harness), "touchmove", INSIDE, []);
  driver.frames(3);
  driver.dispatch(wrapperOf(harness), "touchmove", { x: 600, y: 200 });
  driver.frames(4);
  harness.rerender({ interactive: false });
  driver.frames(6);
  harness.rerender({ interactive: true, baseColor: "#FF0000" });
  driver.frames(8);
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  driver.dispatch(wrapperOf(harness), "touchmove", INSIDE);
  driver.frames(4);
  await runMouseMatrix(harness);
};

const pixelSnowRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  // Debounced (100ms) resize handler: resize + real-timer flush at sizes.
  driver.resizePhase(1024, 768, 3);
  await driver.flush(180);
  driver.frames(6);
  driver.resizePhase(480, 320, 3);
  await driver.flush(180);
  driver.frames(6);
  driver.dispatch(window, "resize");
  await driver.flush(180);
  driver.frames(6);
  driver.fireIO(false);
  driver.frames(4);
  driver.fireIO(true);
  driver.frames(6);
  await runMouseMatrix(harness);
};

const colorBendsRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  for (const coords of [INSIDE, { x: 0, y: 0 }, OUTSIDE]) {
    driver.dispatch(wrapperOf(harness), "pointermove", coords);
    driver.dispatch(canvasOf(harness), "pointermove", coords);
    driver.frames(4);
  }
  harness.rerender({ colors: ["#FF0000", "#00FF00"] });
  driver.frames(8);
  driver.dispatch(wrapperOf(harness), "pointermove", INSIDE);
  driver.frames(4);
  harness.rerender({ transparent: true, colors: ["#12345", "#abc"] });
  driver.frames(8);
  driver.dispatch(wrapperOf(harness), "pointermove", INSIDE);
  driver.frames(4);
  await runMouseMatrix(harness);
};

const faultyTerminalRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  for (const coords of [INSIDE, { x: 0, y: 0 }, OUTSIDE]) {
    driver.dispatch(wrapperOf(harness), "mousemove", coords);
    driver.dispatch(canvasOf(harness), "mousemove", coords);
    driver.frames(4);
  }
  // tint 3-char branch runs hexToRgb's map callback on mount + rerenders.
  harness.rerender({ tint: "#a1b2c3" });
  driver.frames(8);
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  driver.frames(4);
  harness.rerender({ tint: "#abcd" });
  driver.frames(8);
  driver.dispatch(wrapperOf(harness), "mousemove", INSIDE);
  driver.frames(4);
  await runMouseMatrix(harness);
};

const canvasMouseRun = async (harness: TestHarness) => {
  // LineWaves/Radar/SoftAurora bind mousemove on gl.canvas when enabled.
  const { driver } = harness;
  driver.frames(8);
  for (const coords of [INSIDE, { x: 0, y: 0 }, OUTSIDE]) {
    driver.dispatch(canvasOf(harness), "mousemove", coords);
    driver.dispatch(wrapperOf(harness), "mousemove", coords);
    driver.frames(4);
  }
  driver.dispatch(canvasOf(harness), "mouseleave");
  driver.frames(4);
  harness.rerender({ enableMouseInteraction: false });
  driver.frames(6);
  harness.rerender({ enableMouseInteraction: true });
  driver.frames(8);
  driver.dispatch(canvasOf(harness), "mousemove", INSIDE);
  driver.dispatch(canvasOf(harness), "mouseleave");
  driver.frames(4);
  await runMouseMatrix(harness);
};

// --- Suite --------------------------------------------------------------------------------

describe("ReactBitsBackgroundsLegacy residuals", () => {
  beforeAll(() => {
    installEnvironmentMocks();
    setMockSize(800, 600);
  });

  afterAll(() => {
    setWindowSize(ORIGINAL_INNER_WIDTH, ORIGINAL_INNER_HEIGHT);
    setVisibilityState("visible");
    restoreEnvironmentMocks();
    console.log(
      `[backgroundsResiduals] mounted=${JSON.stringify(mountedBackgrounds)} ` +
        `handlerErrors=${JSON.stringify(handlerErrorBackgrounds)} ` +
        `imageErrors=${imageDispatchErrors.length} ` +
        `skipped=${JSON.stringify(skippedBackgrounds)} ` +
        `failed=${JSON.stringify(failedBackgrounds)}`
    );
  });

  it("residual: LiquidEther", async context => {
    await executeComponentTest(
      context,
      "LiquidEther",
      () => import("./LiquidEther/LiquidEther"),
      {
        isViscous: true,
        iterationsViscous: 8,
        iterationsPoisson: 8,
        autoDemo: true,
        autoResumeDelay: 0,
        autoRampDuration: 0,
      },
      liquidEtherRun
    );
  });

  it("residual: PrismaticBurst", async context => {
    await executeComponentTest(
      context,
      "PrismaticBurst",
      () => import("./PrismaticBurst/PrismaticBurst"),
      {
        colors: ["#abc", "#112233", "#11223344", "oops"],
        rayCount: 8,
      },
      prismaticRun
    );
  });

  it("residual: DotGrid", async context => {
    await executeComponentTest(
      context,
      "DotGrid",
      () => import("./DotGrid/DotGrid"),
      {},
      dotGridRun
    );
  });

  it("residual: GridDistortion", async context => {
    await executeComponentTest(
      context,
      "GridDistortion",
      () => import("./GridDistortion/GridDistortion"),
      { imageSrc: "/grid-test.jpg", grid: 10 },
      gridDistortionRun,
      installThreeImageInterception
    );
  });

  it("residual: RippleGrid", async context => {
    await executeComponentTest(
      context,
      "RippleGrid",
      () => import("./RippleGrid/RippleGrid"),
      { mouseInteraction: true },
      rippleGridRun
    );
  });

  it("residual: LightRays", async context => {
    await executeComponentTest(
      context,
      "LightRays",
      () => import("./LightRays/LightRays"),
      { followMouse: true },
      lightRaysRun
    );
  });

  it("residual: Plasma", async context => {
    await executeComponentTest(
      context,
      "Plasma",
      () => import("./Plasma/Plasma"),
      { mouseInteractive: true },
      plasmaRun
    );
  });

  it("residual: Balatro", async context => {
    await executeComponentTest(
      context,
      "Balatro",
      () => import("./Balatro/Balatro"),
      { mouseInteraction: true },
      simpleToggleRun(
        { mouseInteraction: false },
        {
          mouseInteraction: true,
          color1: "#FF0000",
          color2: "#00FF00",
          color3: "#0000FF",
        }
      )
    );
  });

  it("residual: GradientBlinds", async context => {
    await executeComponentTest(
      context,
      "GradientBlinds",
      () => import("./GradientBlinds/GradientBlinds"),
      {},
      gradientBlindsRun
    );
  });

  it("residual: Iridescence", async context => {
    await executeComponentTest(
      context,
      "Iridescence",
      () => import("./Iridescence/Iridescence"),
      { mouseReact: true },
      simpleToggleRun(
        { mouseReact: false },
        { mouseReact: true, color: [1, 0, 0] }
      )
    );
  });

  it("residual: PixelBlast", async context => {
    await executeComponentTest(
      context,
      "PixelBlast",
      () => import("./PixelBlast/PixelBlast"),
      { liquid: true, noiseAmount: 0.5, variant: "circle" },
      pixelBlastRun
    );
  });

  it("residual: Silk", async context => {
    await executeComponentTest(
      context,
      "Silk",
      () => import("./Silk/Silk"),
      {},
      r3fFrameRun
    );
  });

  it("residual: Beams", async context => {
    await executeComponentTest(
      context,
      "Beams",
      () => import("./Beams/Beams"),
      {},
      r3fFrameRun
    );
  });

  it("residual: GridMotion", async context => {
    await executeComponentTest(
      context,
      "GridMotion",
      () => import("./GridMotion/GridMotion"),
      {},
      gridMotionRun
    );
  });

  it("residual: LiquidChrome", async context => {
    await executeComponentTest(
      context,
      "LiquidChrome",
      () => import("./LiquidChrome/LiquidChrome"),
      { interactive: true },
      liquidChromeRun
    );
  });

  it("residual: PixelSnow", async context => {
    await executeComponentTest(
      context,
      "PixelSnow",
      () => import("./PixelSnow/PixelSnow"),
      {},
      pixelSnowRun
    );
  });

  it("residual: Threads", async context => {
    await executeComponentTest(
      context,
      "Threads",
      () => import("./Threads/Threads"),
      { enableMouseInteraction: true },
      genericMouseRun
    );
  });

  it("residual: ColorBends", async context => {
    await executeComponentTest(
      context,
      "ColorBends",
      () => import("./ColorBends/ColorBends"),
      { colors: ["#abc", "#112233", "aabbcc"] },
      colorBendsRun
    );
  });

  it("residual: FaultyTerminal", async context => {
    await executeComponentTest(
      context,
      "FaultyTerminal",
      () => import("./FaultyTerminal/FaultyTerminal"),
      { tint: "#abc" },
      faultyTerminalRun
    );
  });

  it("residual: Particles", async context => {
    await executeComponentTest(
      context,
      "Particles",
      () => import("./Particles/Particles"),
      {
        moveParticlesOnHover: true,
        particleColors: ["#abc"],
        particleCount: 60,
      },
      simpleToggleRun(
        { moveParticlesOnHover: false, particleColors: ["#112233"] },
        { moveParticlesOnHover: true, particleColors: ["#a1b2c3"] }
      )
    );
  });

  it("residual: Galaxy", async context => {
    await executeComponentTest(
      context,
      "Galaxy",
      () => import("./Galaxy/Galaxy"),
      { mouseInteraction: true },
      simpleToggleRun({ mouseInteraction: false }, { mouseInteraction: true })
    );
  });

  it("residual: LineWaves", async context => {
    await executeComponentTest(
      context,
      "LineWaves",
      () => import("./LineWaves/LineWaves"),
      { enableMouseInteraction: true },
      canvasMouseRun
    );
  });

  it("residual: Radar", async context => {
    await executeComponentTest(
      context,
      "Radar",
      () => import("./Radar/Radar"),
      { enableMouseInteraction: true },
      canvasMouseRun
    );
  });

  it("residual: SoftAurora", async context => {
    await executeComponentTest(
      context,
      "SoftAurora",
      () => import("./SoftAurora/SoftAurora"),
      { enableMouseInteraction: true },
      canvasMouseRun
    );
  });

  it("residual: EvilEye", async context => {
    await executeComponentTest(
      context,
      "EvilEye",
      () => import("./EvilEye/EvilEye"),
      {},
      genericMouseRun
    );
  });
});

// Ревью M1: ошибки обработчиков/кадров не должны глотать молча — бакет обязан быть пустым.
describe("harness error buckets (backgroundsResiduals.test.tsx)", () => {
  it("no handler errors escaped", () => {
    expect(handlerErrorBackgrounds).toEqual([]);
  });
});
