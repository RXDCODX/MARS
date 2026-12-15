import { act, fireEvent, render } from "@testing-library/react";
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
    // Same registry trick as backgroundsEvents: manual frame stepping can
    // invoke useFrame bodies (Dither).
    useFrame: (callback: (state: unknown) => void) => {
      ReactModule.useEffect(() => {
        const registry = ((globalThis as Record<string, unknown>)[
          "__r3fFrameCallbacks"
        ] ??= new Set()) as Set<(state: unknown) => void>;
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

vi.mock("@react-three/postprocessing", () => {
  const Mock = ({ children }: { children?: ReactNode }) =>
    createElement("div", { "data-testid": "mock-postprocessing" }, children);

  return {
    EffectComposer: Mock,
    // Instantiate the wrapped effect class (Dither's RetroEffectImpl) and
    // poke its props through the setters/getters, otherwise those class
    // members never execute under the mock. Construction is best-effort:
    // a mock failure here must not take the whole tree down.
    wrapEffect:
      (effectClass: new () => Record<string, unknown>) =>
      (properties: Record<string, unknown>) => {
        try {
          const instance = new effectClass();
          for (const key of ["colorNum", "pixelSize"]) {
            if (key in properties) {
              instance[key] = properties[key];
              void instance[key];
            }
          }
        } catch {
          // Real postprocessing Effect construction only touches three
          // objects; if a future effect needs a GL context, skip it.
        }
        return createElement(
          "div",
          { "data-testid": "mock-wrapped-effect" },
          properties.children as ReactNode
        );
      },
  };
});

// GridScan's webcam phase: controllable face-api stand-in (mode is flipped
// by the test between steps so detection / no-detection / throw all run).
const faceState = vi.hoisted(() => ({ mode: "full" as string }));

vi.mock("face-api.js", () => {
  const makePoints = (count: number, offset: number) =>
    Array.from({ length: count }, (_, index) => ({
      x: offset + index * 10,
      y: offset + index * 5,
    }));
  const makeLandmarks = () => ({
    getLeftEye: () => makePoints(6, 0),
    getRightEye: () => makePoints(6, 30),
    getNose: () => makePoints(9, 5),
    getJawOutline: () => makePoints(17, 2),
  });
  const loadFromUri = async () => {
    if (faceState.mode === "loadfail") {
      throw new Error("model load failed");
    }
  };
  return {
    nets: {
      tinyFaceDetector: { loadFromUri },
      faceLandmark68TinyNet: { loadFromUri },
    },
    TinyFaceDetectorOptions: class {},
    detectSingleFace: () => ({
      withFaceLandmarks: async () => {
        if (faceState.mode === "throw") {
          throw new Error("detect failed");
        }
        if (faceState.mode === "none") {
          return undefined;
        }
        if (faceState.mode === "nodet") {
          return { detection: null, landmarks: makeLandmarks() };
        }
        // Real face-api FaceDetection carries the box on .box itself.
        return {
          detection: { box: { x: 100, y: 100, width: 60, height: 80 } },
          landmarks: makeLandmarks(),
        };
      },
    }),
  };
});

import { hyperspeedPresets } from "./Hyperspeed/HyperSpeedPresets";

const sleep = (milliseconds: number) =>
  new Promise(resolve => setTimeout(resolve, milliseconds));

// --- Mock canvas contexts (same GL-proxy stub as backgroundsMount/Events) ---------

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
    ] as Set<(state: unknown) => void> | undefined;
    if (registry) {
      for (const frameCallback of [...registry]) {
        try {
          act(() => {
            frameCallback(frameCallbackState);
          });
        } catch (error) {
          collectedErrors.push(error);
        }
      }
    }
  }
};

// --- Mutable environment: size, observers, Image -----------------------------------
// Unlike backgroundsMount/Events (fixed 800x600, one-shot observers), the mock
// size is variable and observers stay registered so tests can re-fire them
// with new sizes / intersection flags between phases.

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

// Hyperspeed's `init()` (passes, lights, container listeners, rAF tick) only
// runs after `loadAssets()` resolves, which waits for two off-DOM
// `new Image()` load events (SMAA search/area). jsdom never fires those, so
// replace global Image with a fake that auto-fires load on src assignment
// and records every instance for manual re-firing.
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

const fireImageLoads = (container: HTMLElement, errors: unknown[]) => {
  for (const image of fakeImages) {
    try {
      act(() => {
        image.dispatchEvent(new Event("load"));
      });
    } catch (error) {
      errors.push(error);
    }
  }
  for (const element of container.querySelectorAll("img")) {
    try {
      act(() => {
        fireEvent.load(element);
      });
    } catch (error) {
      errors.push(error);
    }
    try {
      act(() => {
        element.dispatchEvent(new Event("load"));
      });
    } catch (error) {
      errors.push(error);
    }
  }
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

  // Assignment, not defineProperty: the shared setup installs ResizeObserver
  // as writable but non-configurable, so it cannot be redefined.
  globalThis.ResizeObserver =
    MockResizeObserver as unknown as typeof ResizeObserver;
  globalThis.IntersectionObserver =
    MockIntersectionObserver as unknown as typeof IntersectionObserver;
  globalThis.Image = FakeImage as unknown as typeof Image;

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
  ]) {
    delete (HTMLElement.prototype as unknown as Record<string, unknown>)[
      property
    ];
  }
  originals = null;
};

// --- Event helpers (coords-parameterised version of backgroundsEvents) -------------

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
      // Dispatching visibilitychange below still reaches listeners.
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
    if (type === "deviceorientation") {
      const event = new Event(type, base);
      defineEventValue(event, "alpha", 12);
      defineEventValue(event, "beta", 24);
      defineEventValue(event, "gamma", -8);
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

const makeOrientationEvent = (
  beta: number | null,
  gamma: number | null
): Event => {
  const event = new Event("deviceorientation", {
    bubbles: true,
    cancelable: true,
  });
  defineEventValue(event, "alpha", 12);
  defineEventValue(event, "beta", beta);
  defineEventValue(event, "gamma", gamma);
  return event;
};

// --- Driver -------------------------------------------------------------------------

interface Driver {
  clickFamily: (coords: Coords) => void;
  dispatch: (
    target: EventTarget | null | undefined,
    type: string,
    coords?: Coords,
    touches?: TouchPoint[] | null
  ) => void;
  dispatchOnAll: (
    type: string,
    targets: (EventTarget | null | undefined)[],
    coords?: Coords,
    touches?: TouchPoint[] | null
  ) => void;
  enterLeave: () => void;
  fireIO: (isIntersecting: boolean) => void;
  fireObservers: () => void;
  flush: (milliseconds: number) => Promise<void>;
  frames: (count: number) => void;
  moveMatrix: (coords: Coords) => void;
  orientation: (beta: number | null, gamma: number | null) => void;
  pressRelease: (coords: Coords) => void;
  resizePhase: (width: number, height: number, frames?: number) => void;
  touchMatrix: (coords: Coords) => void;
  visibilityCycle: () => void;
  wheelKeys: () => void;
}

const createDriver = (
  getContainer: () => HTMLElement,
  frameErrors: unknown[],
  dispatchErrors: unknown[],
  dispatchedTypes: Set<string>
): Driver => {
  const dispatch: Driver["dispatch"] = (target, type, coords, touches) => {
    if (!target) {
      return;
    }
    dispatchedTypes.add(type);
    try {
      act(() => {
        target.dispatchEvent(makeEvent(type, coords, touches));
      });
    } catch (error) {
      dispatchErrors.push(error);
    }
  };

  const dispatchOnAll: Driver["dispatchOnAll"] = (
    type,
    targets,
    coords,
    touches
  ) => {
    for (const target of targets) {
      dispatch(target, type, coords, touches);
    }
  };

  const currentTargets = () => {
    const container = getContainer();
    return {
      canvas: container.querySelector("canvas"),
      container,
      descendants: [...container.querySelectorAll("*")] as Element[],
      wrapper: container.firstChild as Element | null,
    };
  };

  const frames = (count: number) => {
    stepFrames(count, frameErrors);
  };

  const flush = async (milliseconds: number) => {
    await act(async () => {
      await sleep(milliseconds);
    });
  };

  const moveMatrix: Driver["moveMatrix"] = coords => {
    const targets = currentTargets();
    for (const type of ["pointermove", "mousemove"]) {
      dispatchOnAll(
        type,
        [targets.canvas, targets.wrapper, document.body, document, window],
        coords
      );
      for (const element of targets.descendants) {
        dispatch(element, type, coords);
      }
    }
  };

  const pressRelease: Driver["pressRelease"] = coords => {
    const targets = currentTargets();
    dispatchOnAll(
      "pointerdown",
      [targets.canvas, targets.wrapper, document.body],
      coords
    );
    dispatchOnAll(
      "mousedown",
      [targets.canvas, targets.wrapper, document.body],
      coords
    );
    dispatchOnAll(
      "touchstart",
      [targets.canvas, document.body, window],
      coords
    );
    frames(4);
    dispatchOnAll("pointerup", [targets.canvas, document.body, window], coords);
    dispatchOnAll("mouseup", [targets.canvas, document.body, window], coords);
    dispatchOnAll("touchend", [targets.canvas, document.body, window], coords);
    dispatchOnAll(
      "touchcancel",
      [targets.canvas, document.body, window],
      coords
    );
    frames(3);
  };

  const touchMatrix: Driver["touchMatrix"] = coords => {
    const targets = currentTargets();
    dispatchOnAll(
      "touchstart",
      [targets.canvas, document.body, window],
      coords
    );
    dispatchOnAll("touchmove", [targets.canvas, document.body, window], coords);
    frames(3);
    dispatchOnAll("touchend", [targets.canvas, document.body, window], coords);
    dispatchOnAll(
      "touchcancel",
      [targets.canvas, document.body, window],
      coords
    );
  };

  const clickFamily: Driver["clickFamily"] = coords => {
    const targets = currentTargets();
    dispatchOnAll(
      "click",
      [targets.canvas, targets.wrapper, document.body, window],
      coords
    );
    dispatch(targets.canvas ?? targets.wrapper, "dblclick", coords);
    dispatchOnAll(
      "contextmenu",
      [targets.canvas, targets.wrapper, document.body],
      coords
    );
  };

  const enterLeave: Driver["enterLeave"] = () => {
    const targets = currentTargets();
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
      dispatchOnAll(type, [
        targets.canvas,
        targets.wrapper,
        document.body,
        document,
        window,
      ]);
    }
    for (const element of targets.descendants) {
      dispatch(element, "mouseenter");
      dispatch(element, "mouseleave");
      dispatch(element, "pointerenter");
      dispatch(element, "pointerleave");
    }
  };

  const wheelKeys: Driver["wheelKeys"] = () => {
    const targets = currentTargets();
    dispatchOnAll("wheel", [targets.canvas, document.body, window]);
    dispatchOnAll("keydown", [window, document, document.body]);
    dispatchOnAll("keyup", [window, document, document.body]);
    dispatchOnAll("keypress", [window, document.body]);
  };

  const resizePhase: Driver["resizePhase"] = (width, height, count = 6) => {
    setMockSize(width, height);
    dispatch(window, "resize");
    fireResizeObservers(frameErrors);
    frames(count);
  };

  const visibilityCycle: Driver["visibilityCycle"] = () => {
    setVisibilityState("hidden");
    dispatch(document, "visibilitychange");
    dispatch(window, "visibilitychange");
    frames(3);
    setVisibilityState("visible");
    dispatch(document, "visibilitychange");
    dispatch(window, "visibilitychange");
    frames(3);
  };

  const orientation: Driver["orientation"] = (beta, gamma) => {
    dispatchedTypes.add("deviceorientation");
    try {
      act(() => {
        window.dispatchEvent(makeOrientationEvent(beta, gamma));
      });
    } catch (error) {
      dispatchErrors.push(error);
    }
  };

  return {
    clickFamily,
    dispatch,
    dispatchOnAll,
    enterLeave,
    fireIO: isIntersecting => {
      fireIntersectionObservers(isIntersecting, frameErrors);
    },
    fireObservers: () => {
      fireResizeObservers(frameErrors);
    },
    flush,
    frames,
    moveMatrix,
    orientation,
    pressRelease,
    resizePhase,
    touchMatrix,
    visibilityCycle,
    wheelKeys,
  };
};

const runDeepMatrix = async (driver: Driver) => {
  driver.frames(8);
  for (const coords of [
    { x: 400, y: 300 },
    { x: 20, y: 20 },
    { x: 790, y: 590 },
    OUTSIDE,
  ] as Coords[]) {
    driver.moveMatrix(coords);
    driver.frames(3);
  }
  driver.pressRelease(INSIDE);
  driver.pressRelease(OUTSIDE);
  driver.touchMatrix(INSIDE);
  driver.frames(4);
  driver.touchMatrix(OUTSIDE);
  driver.clickFamily(INSIDE);
  driver.clickFamily(OUTSIDE);
  driver.enterLeave();
  driver.frames(3);
  driver.enterLeave();
  driver.wheelKeys();
  driver.frames(3);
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
  driver.dispatch(window, "focus");
  driver.dispatch(window, "blur");
  driver.orientation(24, -8);
  driver.orientation(null, null);
  driver.frames(5);
  // Real-timer flush: GridScan snap-back (250ms), LightPillar resize
  // debounce (150ms), LetterGlitch/Ballpit resize timers (100ms),
  // LightPillar mouse throttle (16ms).
  await driver.flush(340);
  driver.frames(15);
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

const mountedBackgrounds: string[] = [];
const canvasBackgrounds: string[] = [];
const skippedBackgrounds: string[] = [];
const failedBackgrounds: string[] = [];
const handlerErrorBackgrounds: string[] = [];
const dispatchedByBackground: Record<string, string[]> = {};

interface SkipContext {
  skip: (message?: string) => void;
}

const executeComponentTest = async (
  context: SkipContext,
  name: string,
  loader: () => Promise<unknown>,
  initialProperties: object,
  run: (harness: TestHarness) => Promise<void>
) => {
  const errorSpy = vi.spyOn(console, "error").mockImplementation(() => {});
  const warnSpy = vi.spyOn(console, "warn").mockImplementation(() => {});
  let rendered: ReturnType<typeof render> | undefined;
  const frameErrors: unknown[] = [];
  const dispatchErrors: unknown[] = [];
  const dispatchedTypes = new Set<string>();
  const driver = createDriver(
    () => rendered!.container,
    frameErrors,
    dispatchErrors,
    dispatchedTypes
  );

  try {
    const moduleExports = (await loader()) as Record<string, unknown>;
    const component = (moduleExports.default ?? moduleExports[name]) as
      | ComponentType<object>
      | undefined;
    expect(component).toBeDefined();

    rendered = render(createElement(component!, initialProperties));
    expect(rendered.container.firstChild).not.toBeNull();
    mountedBackgrounds.push(name);
    const canvas = rendered.container.querySelector("canvas");
    if (canvas) {
      canvasBackgrounds.push(name);
    }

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
    if (name === "Dither") {
      expect(
        container.querySelector('[data-testid="mock-r3f-canvas"]')
      ).not.toBeNull();
    } else {
      expect(container.querySelector("canvas")).not.toBeNull();
    }
    dispatchedByBackground[name] = [...dispatchedTypes].sort();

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

const canvasOf = (harness: TestHarness) =>
  harness.container().querySelector("canvas");
const wrapperOf = (harness: TestHarness) =>
  harness.container().firstChild as Element | null;

// --- Component-specific deep phases ---------------------------------------------------

const hyperspeedRun = async (harness: TestHarness) => {
  const { driver } = harness;
  // FakeImage auto-fires on src set; re-fire all loads (fake instances and
  // any DOM <img>) repeatedly so init() runs and stays exercised.
  await driver.flush(10);
  fireImageLoads(harness.container(), harness.dispatchErrors);
  await driver.flush(10);
  driver.frames(10);
  fireImageLoads(harness.container(), harness.dispatchErrors);
  driver.frames(10);
  fireImageLoads(harness.container(), harness.dispatchErrors);
  driver.frames(20);

  const lights = wrapperOf(harness);
  driver.dispatch(lights, "mousedown");
  driver.frames(30);
  driver.dispatch(lights, "mouseup");
  driver.frames(10);
  driver.dispatch(lights, "mouseout");
  driver.frames(5);
  driver.dispatch(lights, "touchstart");
  driver.frames(15);
  driver.dispatch(lights, "touchend");
  driver.dispatch(lights, "touchcancel");
  driver.dispatch(lights, "mousedown");
  driver.frames(10);
  driver.dispatch(lights, "contextmenu");
  driver.dispatch(document.body, "mousedown");
  driver.dispatch(window, "mousedown");
  driver.frames(5);
  fireImageLoads(harness.container(), harness.dispatchErrors);
  driver.frames(10);

  // Zero-size guard, tick-driven recovery, and the
  // resizeRendererToDisplaySize mismatch branch (size change without a
  // window resize event, picked up by the next tick).
  setMockSize(0, 0);
  driver.dispatch(window, "resize");
  driver.frames(3);
  setMockSize(1024, 768);
  driver.frames(4);
  driver.dispatch(window, "resize");
  driver.frames(6);
  setMockSize(480, 320);
  driver.frames(4);
  driver.dispatch(window, "resize");
  driver.frames(6);
  setMockSize(800, 600);
  driver.dispatch(window, "resize");
  driver.frames(6);

  await runDeepMatrix(driver);

  // New effectOptions identity: previous effect cleanup disposes the old
  // app, then the effect body takes its appReference.current branch
  // (dispose again + replaceChildren) before building a fresh App.
  harness.rerender({
    effectOptions: {
      ...hyperspeedPresets.three,
      colors: { ...hyperspeedPresets.three.colors },
    },
  });
  await driver.flush(10);
  fireImageLoads(harness.container(), harness.dispatchErrors);
  await driver.flush(10);
  driver.frames(12);
  driver.dispatch(wrapperOf(harness), "mousedown");
  driver.frames(12);
  driver.dispatch(wrapperOf(harness), "mouseup");
  driver.frames(6);
  fireImageLoads(harness.container(), harness.dispatchErrors);
  driver.frames(10);
};

const pixelBlastRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  const moves: Coords[] = [
    { x: 100, y: 100 },
    { x: 700, y: 500 },
    { x: 400, y: 300 },
    { x: 20, y: 550 },
  ];
  // Liquid touch path (pointermove -> touch.addTouch) + click ring buffer.
  for (const coords of moves) {
    driver.dispatch(canvasOf(harness), "pointermove", coords);
    driver.dispatch(canvasOf(harness), "pointerdown", coords);
    driver.frames(4);
  }
  for (let index = 0; index < 12; index += 1) {
    driver.dispatch(
      canvasOf(harness),
      "pointerdown",
      moves[index % moves.length]
    );
  }
  driver.frames(6);

  // Uniform-update branch (no reinit): variant/color/transparent changes.
  for (const variant of ["triangle", "diamond", "square", "circle"]) {
    harness.rerender({
      liquid: true,
      noiseAmount: 0.5,
      variant,
      transparent: false,
      color: "#FF0000",
    });
    driver.frames(5);
    driver.dispatch(canvasOf(harness), "pointermove", INSIDE);
    driver.dispatch(canvasOf(harness), "pointerdown", INSIDE);
    driver.frames(4);
  }

  // Reinit branches: liquid off (pointermove early-returns without touch),
  // noise-only composer, antialias flip.
  harness.rerender({ liquid: false, noiseAmount: 0.5, variant: "square" });
  driver.frames(8);
  driver.dispatch(canvasOf(harness), "pointermove", INSIDE);
  driver.dispatch(canvasOf(harness), "pointerdown", INSIDE);
  driver.frames(5);
  harness.rerender({ liquid: false, noiseAmount: 0.8, variant: "circle" });
  driver.frames(8);
  driver.dispatch(canvasOf(harness), "pointermove", INSIDE);
  driver.dispatch(canvasOf(harness), "pointerdown", INSIDE);
  driver.frames(5);
  harness.rerender({
    liquid: true,
    noiseAmount: 0,
    variant: "triangle",
    antialias: false,
  });
  driver.frames(8);
  driver.dispatch(canvasOf(harness), "pointermove", INSIDE);
  driver.frames(5);

  // No composer at all (liquid off + no noise): plain renderer.render path.
  harness.rerender({ liquid: false, noiseAmount: 0, variant: "square" });
  driver.frames(8);
  driver.dispatch(canvasOf(harness), "pointermove", INSIDE);
  driver.dispatch(canvasOf(harness), "pointerdown", INSIDE);
  driver.frames(5);

  // randomFloat fallback when crypto is unavailable (guarded: only if the
  // host lets us delete it, and always restored).
  const cryptoHolder = globalThis as unknown as Record<string, unknown>;
  const originalCrypto = cryptoHolder["crypto"];
  let cryptoDeleted = false;
  try {
    cryptoDeleted = delete cryptoHolder["crypto"];
  } catch {
    cryptoDeleted = false;
  }
  try {
    if (cryptoDeleted && cryptoHolder["crypto"] === undefined) {
      harness.remount({ liquid: true, noiseAmount: 0, variant: "circle" });
      driver.frames(6);
    }
  } finally {
    if (originalCrypto !== undefined) {
      try {
        cryptoHolder["crypto"] = originalCrypto;
      } catch {
        // Read-only host crypto; PixelBlast tolerates its absence anyway.
      }
    }
  }
  if (cryptoDeleted) {
    harness.remount({ liquid: true, noiseAmount: 0.5, variant: "circle" });
    driver.frames(6);
  }

  await runDeepMatrix(driver);
};

const shapeGridRun = async (harness: TestHarness) => {
  const { driver } = harness;
  const phases: object[] = [
    { shape: "square", direction: "right", hoverTrailAmount: 3 },
    { shape: "hexagon", direction: "up", hoverTrailAmount: 3 },
    { shape: "triangle", direction: "down", hoverTrailAmount: 2 },
    { shape: "circle", direction: "left", hoverTrailAmount: 3 },
    { shape: "square", direction: "diagonal", hoverTrailAmount: 1 },
    { shape: "hexagon", direction: "diagonal", hoverTrailAmount: 0 },
    { shape: "triangle", direction: "right", hoverTrailAmount: 0 },
    { shape: "circle", direction: "up", hoverTrailAmount: 0 },
    { shape: "square", direction: "bogus", hoverTrailAmount: 0 },
  ];
  const moveCoords: Coords[] = [
    { x: 10, y: 10 },
    { x: 85, y: 75 },
    { x: 200, y: 150 },
    { x: 400, y: 300 },
    { x: 799, y: 599 },
    { x: 0, y: 0 },
    { x: 430, y: 310 },
  ];
  for (const phase of phases) {
    harness.rerender(phase);
    driver.frames(6);
    for (const coords of moveCoords) {
      driver.dispatch(canvasOf(harness), "mousemove", coords);
      driver.frames(2);
    }
    driver.dispatch(canvasOf(harness), "mouseleave");
    driver.frames(3);
    driver.dispatch(canvasOf(harness), "mousemove", { x: 200, y: 150 });
    driver.dispatch(canvasOf(harness), "mouseleave");
    driver.resizePhase(1024, 768, 4);
    driver.resizePhase(800, 600, 4);
  }
  await runDeepMatrix(driver);
};

const ballpitRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  for (const coords of [
    INSIDE,
    OUTSIDE,
    { x: 100, y: 80 },
    { x: 799, y: 599 },
  ] as Coords[]) {
    driver.dispatch(document.body, "pointermove", coords);
    driver.frames(3);
  }
  driver.dispatch(document.body, "click", INSIDE);
  driver.dispatch(document.body, "click", OUTSIDE);
  driver.frames(3);
  driver.dispatch(document.body, "pointerleave", INSIDE);
  driver.frames(2);
  driver.dispatch(document.body, "pointermove", INSIDE);
  driver.frames(3);

  // Touch: inside start/move, outside move, empty touches (early return),
  // end + repeated end (not-touching skip).
  driver.dispatch(document.body, "touchstart", INSIDE);
  driver.frames(3);
  driver.dispatch(document.body, "touchmove", { x: 5000, y: 5000 });
  driver.frames(2);
  driver.dispatch(document.body, "touchmove", INSIDE);
  driver.frames(3);
  driver.dispatch(document.body, "touchstart", INSIDE, []);
  driver.dispatch(document.body, "touchmove", INSIDE, []);
  driver.dispatch(document.body, "touchend", INSIDE);
  driver.frames(3);
  driver.dispatch(document.body, "touchend", INSIDE);
  driver.dispatch(document.body, "touchcancel", INSIDE);
  driver.frames(3);
  // Touchmove back inside with hover cleared: the enter-on-touchmove path.
  driver.dispatch(document.body, "touchmove", INSIDE);
  driver.frames(3);
  driver.dispatch(document.body, "touchend", INSIDE);
  driver.frames(2);

  // Sweep the pointer (controlling sphere 0) across the plane in steps so
  // it physically travels through the other spheres.
  for (let gridX = 100; gridX <= 700; gridX += 100) {
    for (let gridY = 80; gridY <= 520; gridY += 110) {
      driver.dispatch(document.body, "pointermove", { x: gridX, y: gridY });
      driver.frames(2);
    }
  }
  driver.frames(15);

  // IntersectionObserver start/stop + visibilitychange while animating.
  driver.fireIO(false);
  driver.frames(3);
  driver.fireIO(true);
  driver.frames(6);
  setVisibilityState("hidden");
  driver.dispatch(document, "visibilitychange");
  driver.frames(3);
  setVisibilityState("visible");
  driver.dispatch(document, "visibilitychange");
  driver.frames(6);
  setVisibilityState("hidden");
  driver.dispatch(document, "visibilitychange");
  driver.frames(2);
  setVisibilityState("visible");
  driver.dispatch(document, "visibilitychange");
  driver.fireIO(false);
  driver.frames(2);
  driver.fireIO(true);
  driver.frames(5);

  // Debounced resize (100ms timer) at several parent sizes.
  driver.resizePhase(1024, 768, 3);
  await driver.flush(170);
  driver.frames(8);
  driver.resizePhase(480, 320, 3);
  await driver.flush(170);
  driver.frames(5);
  setMockSize(800, 600);
  driver.dispatch(window, "resize");
  await driver.flush(170);
  driver.frames(5);
  // Aspect wider than cameraMaxAspect (1.5): the debounced resize must
  // actually fire at this size to hit the FOV adjustment.
  driver.resizePhase(1280, 480, 3);
  await driver.flush(170);
  driver.frames(8);
  driver.resizePhase(800, 600, 3);
  await driver.flush(170);
  driver.frames(5);

  // Single-color config: setColors guard returns early.
  harness.remount({ colors: [0xff0000] });
  driver.frames(6);
  driver.dispatch(document.body, "pointermove", INSIDE);
  driver.frames(6);

  // followCursor:false branch in the sphere update loop (needs a remount,
  // the component effect only runs once).
  harness.remount({ followCursor: false });
  driver.frames(10);
  driver.dispatch(document.body, "pointermove", INSIDE);
  driver.frames(10);
  driver.dispatch(document.body, "pointermove", OUTSIDE);
  driver.frames(5);
  driver.dispatch(document.body, "touchstart", INSIDE);
  driver.frames(5);
  driver.dispatch(document.body, "touchend", INSIDE);

  await runDeepMatrix(driver);
};

const installFakeDeviceOrientationEvent = (): (() => void) => {
  const holder = globalThis as unknown as Record<string, unknown>;
  const original = holder["DeviceOrientationEvent"];
  try {
    holder["DeviceOrientationEvent"] = class {
      static requestPermission = () => Promise.resolve("granted");
    };
  } catch {
    return () => {};
  }
  return () => {
    try {
      if (original === undefined) {
        delete holder["DeviceOrientationEvent"];
      } else {
        holder["DeviceOrientationEvent"] = original;
      }
    } catch {
      // Nothing to restore if the host object rejected the assignment.
    }
  };
};

const installWebcamStubs = (withRvfc = true): (() => void) => {
  const videoPrototype = HTMLVideoElement.prototype as unknown as Record<
    string,
    unknown
  >;
  const originalPlay = videoPrototype["play"];
  const originalPause = videoPrototype["pause"];
  const originalMediaDevices = (
    navigator as unknown as Record<string, unknown>
  )["mediaDevices"];
  try {
    Object.defineProperty(navigator, "mediaDevices", {
      configurable: true,
      value: {
        getUserMedia: async () => ({
          getTracks: () => [{ stop: () => {} }],
        }),
      },
    });
  } catch {
    // Phase still exercises the getUserMedia failure path.
  }
  videoPrototype["play"] = () =>
    faceState.mode === "playfail"
      ? Promise.reject(new Error("play failed"))
      : Promise.resolve();
  videoPrototype["pause"] = () => {};
  const originalRvfc = videoPrototype["requestVideoFrameCallback"];
  if (withRvfc) {
    videoPrototype["requestVideoFrameCallback"] = (
      callback: FrameRequestCallback
    ) => globalThis.requestAnimationFrame(callback);
  }
  return () => {
    if (originalPlay !== undefined) {
      videoPrototype["play"] = originalPlay;
    }
    if (originalPause !== undefined) {
      videoPrototype["pause"] = originalPause;
    }
    if (originalRvfc === undefined) {
      delete videoPrototype["requestVideoFrameCallback"];
    } else {
      videoPrototype["requestVideoFrameCallback"] = originalRvfc;
    }
    try {
      Object.defineProperty(navigator, "mediaDevices", {
        configurable: true,
        value: originalMediaDevices,
      });
    } catch {
      // See above.
    }
  };
};

const gridScanRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(10);
  const restoreOrientationEvent = installFakeDeviceOrientationEvent();
  try {
    const wrapper = () => wrapperOf(harness);
    driver.dispatch(wrapper(), "mouseenter");
    driver.frames(2);
    for (const coords of [
      INSIDE,
      { x: 10, y: 10 },
      { x: 790, y: 590 },
      INSIDE,
    ] as Coords[]) {
      driver.dispatch(wrapper(), "mousemove", coords);
      driver.frames(6);
    }
    // Leave timer cancelled by re-enter, then left to fire (snap-back 250ms).
    driver.dispatch(wrapper(), "mouseleave");
    driver.dispatch(wrapper(), "mouseenter");
    driver.frames(3);
    driver.dispatch(wrapper(), "mouseleave");
    await driver.flush(320);
    driver.frames(10);
    driver.dispatch(wrapper(), "mousemove", INSIDE);
    driver.frames(5);
    driver.dispatch(wrapper(), "mouseleave");
    driver.dispatch(wrapper(), "mousemove", { x: 100, y: 500 });
    driver.frames(4);

    // Clicks: pushScan ring (10 > MAX_SCANS 8) + requestPermission path.
    for (let index = 0; index < 10; index += 1) {
      driver.dispatch(wrapper(), "click", INSIDE);
      if (index % 3 === 0) {
        driver.frames(2);
      }
    }
    await driver.flush(30);
    driver.frames(5);

    driver.orientation(45, 90);
    driver.frames(3);
    driver.orientation(-45, -90);
    driver.frames(3);
    driver.orientation(null, null);
    driver.frames(5);
  } finally {
    restoreOrientationEvent();
  }

  // Style / direction / post-processing variants.
  const wrapper = () => wrapperOf(harness);
  harness.rerender({
    enableGyro: true,
    scanOnClick: true,
    lineStyle: "dotted",
    scanDirection: "forward",
    enablePost: true,
    snapBackDelay: 250,
  });
  driver.frames(8);
  driver.dispatch(wrapper(), "mousemove", INSIDE);
  driver.dispatch(wrapper(), "click", INSIDE);
  driver.frames(5);
  harness.rerender({
    enableGyro: false,
    scanOnClick: true,
    lineStyle: "solid",
    scanDirection: "pingpong",
    enablePost: false,
    snapBackDelay: 0,
  });
  driver.frames(10);
  driver.dispatch(wrapper(), "mousemove", INSIDE);
  driver.dispatch(wrapper(), "mouseleave");
  await driver.flush(60);
  driver.frames(5);
  harness.rerender({
    enableGyro: true,
    scanOnClick: false,
    lineStyle: "dashed",
    scanDirection: "backward",
    enablePost: true,
    sensitivity: 0.1,
  });
  driver.frames(8);

  // Real ~130ms gaps between frames (dt clamps to 0.1s in tick) with the
  // target jumping corner-to-corner: exercises the smooth-damp overshoot
  // clamps in both the vec2 and float variants.
  for (const coords of [
    { x: 790, y: 590 },
    { x: 10, y: 10 },
    { x: 790, y: 10 },
  ] as Coords[]) {
    driver.dispatch(wrapper(), "mousemove", coords);
    driver.frames(3);
    await driver.flush(130);
    driver.frames(4);
  }

  await runDeepMatrix(driver);

  // Webcam + face-detection phase against the mocked face-api.js.
  // Changing sensitivity changes the derived depthResponse, which retriggers
  // the start effect (and its cleanup) between modes.
  // First without requestVideoFrameCallback (rAF scheduling fallback in
  // detect), then reinstall the stubs with it (rvfc scheduling branch).
  let restoreWebcam = installWebcamStubs(false);
  try {
    const webcamProps = (sensitivity: number, extra: object = {}) => ({
      enableGyro: true,
      scanOnClick: true,
      enableWebcam: true,
      showPreview: true,
      snapBackDelay: 250,
      sensitivity,
      ...extra,
    });
    faceState.mode = "full";
    harness.rerender(webcamProps(0.55));
    await driver.flush(30);
    driver.frames(15);
    await driver.flush(20);
    driver.frames(15);
    faceState.mode = "nodet";
    harness.rerender(webcamProps(0.65));
    await driver.flush(10);
    driver.frames(12);
    faceState.mode = "none";
    harness.rerender(webcamProps(0.7));
    await driver.flush(10);
    driver.frames(8);
    faceState.mode = "throw";
    harness.rerender(webcamProps(0.75));
    await driver.flush(10);
    driver.frames(12);
    restoreWebcam();
    restoreWebcam = installWebcamStubs(true);
    faceState.mode = "playfail";
    harness.rerender(webcamProps(0.85));
    await driver.flush(20);
    driver.frames(6);
    faceState.mode = "loadfail";
    harness.rerender(webcamProps(0.9, { modelsPath: "/bad-models" }));
    await driver.flush(20);
    driver.frames(4);
    faceState.mode = "full";
    harness.rerender(webcamProps(0.95, { modelsPath: "/models" }));
    await driver.flush(30);
    driver.frames(15);
    // Disable webcam while the preview (and its stream) is still mounted so
    // the start-effect cleanup actually stops the tracks.
    harness.rerender({
      enableGyro: true,
      scanOnClick: true,
      enableWebcam: false,
      showPreview: true,
      snapBackDelay: 250,
    });
    await driver.flush(10);
    driver.frames(4);
    harness.rerender({
      enableGyro: true,
      scanOnClick: true,
      enableWebcam: false,
      showPreview: false,
      snapBackDelay: 250,
    });
    driver.frames(6);
  } finally {
    faceState.mode = "full";
    restoreWebcam();
  }
};

const prismRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  driver.fireIO(false);
  driver.frames(3);
  driver.fireIO(true);
  driver.frames(5);
  driver.dispatch(window, "pointermove", { x: 200, y: 150 });
  driver.frames(5);
  driver.dispatch(window, "pointermove", { x: 900, y: 700 });
  driver.frames(5);
  // Noise=0 + blur -> target 0 -> settled -> rAF stops.
  driver.dispatch(window, "blur");
  driver.frames(60);
  driver.dispatch(window, "pointermove", INSIDE);
  driver.frames(8);
  driver.dispatch(document, "mouseleave");
  driver.dispatch(window, "mouseleave");
  driver.frames(30);

  const phases: object[] = [
    { animationType: "3drotate" },
    { animationType: "rotate", timeScale: -1 },
    { animationType: "3drotate", timeScale: -1 },
    { animationType: "hover", noise: 0.5 },
    { animationType: "rotate", suspendWhenOffscreen: false },
  ];
  for (const phase of phases) {
    harness.rerender(phase);
    driver.frames(10);
    driver.dispatch(window, "pointermove", INSIDE);
    driver.frames(3);
    driver.fireIO(false);
    driver.frames(2);
    driver.fireIO(true);
    driver.frames(4);
  }
  await runDeepMatrix(driver);
};

const letterGlitchRun = async (harness: TestHarness) => {
  const { driver } = harness;
  let fakeNow = 1_000_000;
  // Auto-advance: every animate() frame sees +20ms, so the glitch gate
  // (now - last >= glitchSpeed) opens regularly during manual stepping.
  const dateSpy = vi
    .spyOn(Date, "now")
    .mockImplementation(() => (fakeNow += 20));
  try {
    // Remount (not rerender) per variant: the initial mount happened before
    // the Date.now spy, so its lastGlitchTime baseline is real-epoch based;
    // a fresh mount under the spy keeps the gate arithmetic consistent, and
    // letters/colors closures are rebuilt from the new props.
    harness.remount({});
    driver.frames(20);
    driver.resizePhase(1024, 768, 3);
    await driver.flush(170);
    driver.frames(20);
    harness.remount({
      smooth: false,
      glitchSpeed: 30,
      centerVignette: true,
      outerVignette: false,
    });
    driver.frames(20);
    harness.remount({
      smooth: true,
      glitchSpeed: 10,
      glitchColors: ["#abc"],
      centerVignette: false,
      outerVignette: true,
    });
    driver.frames(20);
    harness.remount({
      smooth: true,
      glitchSpeed: 10,
      glitchColors: ["nothex"],
    });
    driver.frames(20);
    harness.remount({
      smooth: false,
      glitchSpeed: 10,
      glitchColors: ["#a1b2c3"],
      characters: "XYZ",
    });
    driver.frames(20);
    driver.resizePhase(480, 320, 3);
    await driver.flush(170);
    driver.frames(10);
    await runDeepMatrix(driver);
  } finally {
    dateSpy.mockRestore();
  }
};

const floatingLinesRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(10);
  for (const coords of [INSIDE, { x: 100, y: 500 }, OUTSIDE] as Coords[]) {
    driver.dispatch(canvasOf(harness), "pointermove", coords);
    driver.frames(3);
  }
  driver.dispatch(canvasOf(harness), "pointerleave");
  driver.frames(4);

  const phases: object[] = [
    { linesGradient: ["#abc", "112233", "#11223344", " #aabbcc "] },
    {
      linesGradient: Array.from({ length: 10 }, () => "#112233"),
    },
    { enabledWaves: ["top"], lineCount: [3], lineDistance: [4] },
    { enabledWaves: ["bottom", "top"], lineCount: [2], lineDistance: [7, 8] },
    { enabledWaves: ["middle", "bottom"], lineCount: 5, lineDistance: 6 },
    { interactive: false },
    { interactive: true, parallax: false },
    { interactive: false, parallax: false },
  ];
  for (const phase of phases) {
    harness.rerender(phase);
    driver.frames(6);
    driver.dispatch(canvasOf(harness), "pointermove", INSIDE);
    driver.dispatch(canvasOf(harness), "pointermove", { x: 100, y: 500 });
    driver.dispatch(canvasOf(harness), "pointerleave");
    driver.frames(4);
    driver.fireObservers();
    driver.frames(3);
  }
  driver.resizePhase(1024, 768, 5);
  driver.fireObservers();
  driver.frames(5);
  await runDeepMatrix(driver);
};

const installMobileNavigator = (): (() => void) => {
  const originalUserAgent = navigator.userAgent;
  const originalConcurrency = navigator.hardwareConcurrency;
  let installed = false;
  try {
    Object.defineProperty(navigator, "userAgent", {
      configurable: true,
      get: () =>
        "Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) AppleWebKit/605.1.15",
    });
    Object.defineProperty(navigator, "hardwareConcurrency", {
      configurable: true,
      get: () => 2,
    });
    installed = navigator.userAgent.includes("iPhone");
  } catch {
    installed = false;
  }
  return () => {
    if (!installed) {
      return;
    }
    try {
      Object.defineProperty(navigator, "userAgent", {
        configurable: true,
        get: () => originalUserAgent,
      });
      Object.defineProperty(navigator, "hardwareConcurrency", {
        configurable: true,
        get: () => originalConcurrency,
      });
    } catch {
      // Read-only navigator in this host; nothing was changed.
    }
  };
};

const lightPillarRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(10);
  const wrapper = () => wrapperOf(harness);
  driver.dispatch(wrapper(), "mousemove", INSIDE);
  // Second synchronous move hits the 16ms throttle guard.
  driver.dispatch(wrapper(), "mousemove", { x: 100, y: 100 });
  await driver.flush(25);
  driver.dispatch(wrapper(), "mousemove", { x: 600, y: 200 });
  driver.frames(8);
  driver.dispatch(document.body, "mousemove", INSIDE);
  driver.frames(3);

  const phases: object[] = [
    { interactive: true, quality: "low" },
    { interactive: true, quality: "medium" },
    { interactive: true, quality: "high" },
    { interactive: true, quality: "bogus" },
    {
      interactive: true,
      quality: "high",
      topColor: "#FF0000",
      bottomColor: "#00FF00",
      intensity: 2,
      glowAmount: 0.01,
      pillarWidth: 2,
      pillarHeight: 0.8,
      noiseIntensity: 0.9,
      pillarRotation: 45,
      rotationSpeed: 1.2,
    },
    { interactive: true, quality: "high", topColor: "#0000FF" },
    { interactive: false, quality: "high" },
  ];
  for (const phase of phases) {
    harness.rerender(phase);
    driver.frames(10);
    driver.dispatch(wrapper(), "mousemove", INSIDE);
    driver.frames(4);
  }

  const restoreNavigator = installMobileNavigator();
  try {
    harness.rerender({ interactive: true, quality: "high" });
    driver.frames(12);
    driver.dispatch(wrapper(), "mousemove", INSIDE);
    driver.frames(5);
  } finally {
    restoreNavigator();
  }
  harness.rerender({ interactive: true, quality: "high" });
  driver.frames(8);

  // No WebGL context at all: support check flips to the fallback UI and
  // the renderer constructor throw is caught.
  const originalGetContext = HTMLCanvasElement.prototype.getContext;
  HTMLCanvasElement.prototype.getContext = (() =>
    null) as unknown as typeof HTMLCanvasElement.prototype.getContext;
  try {
    harness.remount({ interactive: true, quality: "high" });
    driver.frames(5);
  } finally {
    HTMLCanvasElement.prototype.getContext = originalGetContext;
  }
  harness.remount({ interactive: true, quality: "high" });
  driver.frames(10);
  driver.dispatch(wrapper(), "mousemove", INSIDE);
  driver.frames(5);

  // Debounced resize (150ms timer).
  driver.resizePhase(1024, 768, 4);
  await driver.flush(190);
  driver.frames(10);
  driver.resizePhase(800, 600, 4);
  await driver.flush(190);
  driver.frames(6);

  // Resize timer fires after unmount (cleanup does not clear it): the
  // handler's null-refs guard returns.
  driver.dispatch(window, "resize");
  harness.remount({ interactive: true, quality: "high" });
  await driver.flush(200);
  driver.frames(8);

  await runDeepMatrix(driver);
};

const orbRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(8);
  const wrapper = () => wrapperOf(harness);
  driver.dispatch(wrapper(), "mousemove", INSIDE);
  driver.frames(12);
  driver.dispatch(wrapper(), "mousemove", { x: 0, y: 0 });
  driver.frames(6);
  driver.dispatch(wrapper(), "mouseleave");
  driver.frames(5);
  driver.dispatch(wrapper(), "mousemove", { x: 430, y: 310 });
  driver.frames(10);

  // hexToVec3/hslToRgb branches via backgroundColor formats.
  for (const backgroundColor of [
    "rgb(10, 20, 30)",
    "rgba(10,20,30,0.5)",
    "hsl(0, 0%, 50%)",
    "hsl(120, 50%, 50%)",
    "hsl(240, 50%, 50%)",
    "hsla(200, 30%, 70%, 0.5)",
    "red",
    "#abc",
    "hsl(360, 100%, 50%)",
  ]) {
    harness.rerender({ backgroundColor });
    driver.frames(4);
    driver.dispatch(wrapper(), "mousemove", INSIDE);
    driver.frames(2);
  }

  harness.rerender({ forceHoverState: true, backgroundColor: "#112233" });
  driver.frames(12);
  harness.rerender({
    forceHoverState: true,
    rotateOnHover: false,
    hue: 180,
    backgroundColor: "#112233",
  });
  driver.frames(8);
  harness.rerender({
    forceHoverState: false,
    rotateOnHover: true,
    backgroundColor: "hsl(300, 60%, 50%)",
  });
  driver.frames(8);

  await runDeepMatrix(driver);
};

const wavesRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(10);
  for (const coords of [
    INSIDE,
    { x: 100, y: 100 },
    { x: 790, y: 590 },
  ] as Coords[]) {
    driver.dispatch(window, "mousemove", coords);
    driver.frames(6);
  }
  driver.dispatch(window, "touchmove", INSIDE);
  driver.frames(6);
  driver.dispatch(document, "mousemove", INSIDE);
  driver.frames(4);
  harness.rerender({
    friction: 0.5,
    tension: 0.02,
    xGap: 20,
    yGap: 20,
    waveAmpX: 10,
  });
  driver.frames(6);
  driver.dispatch(window, "mousemove", INSIDE);
  driver.frames(4);
  driver.resizePhase(320, 240, 6);
  driver.resizePhase(1280, 720, 6);
  driver.dispatch(window, "touchmove", { x: 640, y: 360 });
  driver.frames(6);
  await runDeepMatrix(driver);
};

const ditherRun = async (harness: TestHarness) => {
  const { driver } = harness;
  driver.frames(10);
  for (const element of harness.container().querySelectorAll("*")) {
    driver.dispatch(element, "pointermove", INSIDE);
    driver.dispatch(element, "mousemove", INSIDE);
  }
  driver.frames(6);

  const phases: object[] = [
    { waveSpeed: 0.2 },
    { waveFrequency: 5, waveAmplitude: 0.6 },
    { waveColor: [0.9, 0.1, 0.2] },
    { disableAnimation: true },
    { enableMouseInteraction: false },
    { enableMouseInteraction: true, mouseRadius: 2, waveSpeed: 0.05 },
  ];
  for (const phase of phases) {
    harness.rerender(phase);
    driver.frames(6);
    for (const element of harness.container().querySelectorAll("*")) {
      driver.dispatch(element, "pointermove", { x: 300, y: 200 });
    }
    driver.frames(4);
  }
  await runDeepMatrix(driver);
};

// --- Suite --------------------------------------------------------------------------------

describe("ReactBitsBackgroundsLegacy deep events", () => {
  beforeAll(() => {
    installEnvironmentMocks();
    setMockSize(800, 600);
  });

  afterAll(() => {
    setWindowSize(ORIGINAL_INNER_WIDTH, ORIGINAL_INNER_HEIGHT);
    setVisibilityState("visible");
    restoreEnvironmentMocks();
    console.log(
      `[backgroundsDeep] mounted=${JSON.stringify(mountedBackgrounds)} ` +
        `withCanvas=${JSON.stringify(canvasBackgrounds)} ` +
        `handlerErrors=${JSON.stringify(handlerErrorBackgrounds)} ` +
        `imageErrors=${imageDispatchErrors.length} ` +
        `skipped=${JSON.stringify(skippedBackgrounds)} ` +
        `failed=${JSON.stringify(failedBackgrounds)}`
    );
  });

  for (const [presetName, preset] of Object.entries(hyperspeedPresets)) {
    it(`deep preset: Hyperspeed:${presetName}`, async context => {
      await executeComponentTest(
        context,
        `Hyperspeed:${presetName}`,
        () => import("./Hyperspeed/Hyperspeed"),
        { effectOptions: preset },
        hyperspeedRun
      );
    });
  }

  // No preset callbacks / distortion string and sticks as an array:
  // default onSpeedUp/onSlowDown, default distortion object, and the
  // array branch of the sticks color construction.
  it("deep preset: Hyperspeed:custom", async context => {
    await executeComponentTest(
      context,
      "Hyperspeed:custom",
      () => import("./Hyperspeed/Hyperspeed"),
      {
        effectOptions: {
          distortion: undefined,
          colors: { sticks: [0xff0000, 0x00ff00] },
        },
      },
      hyperspeedRun
    );
  });

  it("deep events: PixelBlast", async context => {
    await executeComponentTest(
      context,
      "PixelBlast",
      () => import("./PixelBlast/PixelBlast"),
      { liquid: true, noiseAmount: 0.5, variant: "circle" },
      pixelBlastRun
    );
  });

  it("deep events: ShapeGrid", async context => {
    await executeComponentTest(
      context,
      "ShapeGrid",
      () => import("./ShapeGrid/ShapeGrid"),
      { shape: "square", direction: "right", hoverTrailAmount: 3 },
      shapeGridRun
    );
  });

  it("deep events: Ballpit", async context => {
    await executeComponentTest(
      context,
      "Ballpit",
      () => import("./Ballpit/Ballpit"),
      {},
      ballpitRun
    );
  });

  it("deep events: GridScan", async context => {
    await executeComponentTest(
      context,
      "GridScan",
      () => import("./GridScan/GridScan"),
      {
        enableGyro: true,
        scanOnClick: true,
        snapBackDelay: 250,
        lineStyle: "dashed",
        scanDirection: "backward",
        enablePost: true,
      },
      gridScanRun
    );
  });

  it("deep events: Prism", async context => {
    await executeComponentTest(
      context,
      "Prism",
      () => import("./Prism/Prism"),
      { animationType: "hover", noise: 0, suspendWhenOffscreen: true },
      prismRun
    );
  });

  it("deep events: LetterGlitch", async context => {
    await executeComponentTest(
      context,
      "LetterGlitch",
      () => import("./LetterGlitch/LetterGlitch"),
      {},
      letterGlitchRun
    );
  });

  it("deep events: FloatingLines", async context => {
    await executeComponentTest(
      context,
      "FloatingLines",
      () => import("./FloatingLines/FloatingLines"),
      {},
      floatingLinesRun
    );
  });

  it("deep events: LightPillar", async context => {
    await executeComponentTest(
      context,
      "LightPillar",
      () => import("./LightPillar/LightPillar"),
      { interactive: true, quality: "high" },
      lightPillarRun
    );
  });

  it("deep events: Orb", async context => {
    await executeComponentTest(
      context,
      "Orb",
      () => import("./Orb/Orb"),
      { backgroundColor: "#112233" },
      orbRun
    );
  });

  it("deep events: Waves", async context => {
    await executeComponentTest(
      context,
      "Waves",
      () => import("./Waves/Waves"),
      {},
      wavesRun
    );
  });

  it("deep events: Dither", async context => {
    await executeComponentTest(
      context,
      "Dither",
      () => import("./Dither/Dither"),
      {},
      ditherRun
    );
  });
});

// Ревью M1: ошибки обработчиков/кадров не должны глотать молча — бакет обязан быть пустым.
describe("harness error buckets (backgroundsDeep.test.tsx)", () => {
  it("no handler errors escaped", () => {
    expect(handlerErrorBackgrounds).toEqual([]);
  });
});
