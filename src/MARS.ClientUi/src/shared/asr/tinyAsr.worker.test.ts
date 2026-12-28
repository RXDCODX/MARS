/* eslint-disable @typescript-eslint/no-unused-vars -- сигнатуры фейкового wasm-модуля повторяют реальный ABI */
/* eslint-disable unicorn/no-top-level-assignment-in-function -- буфер сообщений и обработчик перехватываются в setupWorker */
import { gzipSync } from "node:zlib";

import { afterEach, describe, expect, it, vi } from "vitest";

import type { AsrLanguage } from "./types";
import type {
  MainToWorkerMessage,
  WorkerToMainMessage,
} from "./worker-protocol";

const DEFAULT_BASE = "https://assets.test/";
const EVENT_POINTER = 900_000;
const MEMORY_SIZE = 1 << 20;

const WASM_BYTES = new Uint8Array([0x00, 0x61, 0x73, 0x6d, 1, 2, 3, 4]);
const VAD_BYTES = new Uint8Array([1, 2]);
const MODEL_BYTES = new Uint8Array([3, 4]);

type Listener = (event: MessageEvent<MainToWorkerMessage>) => void;

interface FakeResponse {
  ok: boolean;
  status: number;
  headers: { get(name: string): string | undefined };
  body:
    | {
        getReader(): {
          read(): Promise<{ done: boolean; value?: Uint8Array }>;
        };
      }
    | undefined;
  arrayBuffer(): Promise<ArrayBuffer>;
}

type FetchRoute = FakeResponse | (() => FakeResponse | Promise<FakeResponse>);

interface FakeWasmHarness {
  memoryBuffer: ArrayBuffer;
  memory: { buffer: ArrayBuffer };
  exports: {
    memory: WebAssembly.Memory;
    tinyasr_alloc: ReturnType<typeof vi.fn>;
    tinyasr_dealloc: ReturnType<typeof vi.fn>;
    tinyasr_clock: ReturnType<typeof vi.fn>;
    tinyasr_load: ReturnType<typeof vi.fn>;
    tinyasr_session_new: ReturnType<typeof vi.fn>;
    tinyasr_session_push: ReturnType<typeof vi.fn>;
    tinyasr_session_finish: ReturnType<typeof vi.fn>;
    tinyasr_session_free: ReturnType<typeof vi.fn>;
  };
  writeString(pointer: number, value: string): number;
  writeBytes(pointer: number, bytes: Uint8Array): number;
  writeAtEnd(value: string): number;
  failAllocAt(relativeCall: number): void;
  allocCallCount(): number;
  moduleBytes: ArrayBuffer[];
  nowResult: number | undefined;
}

const toBytes = (data: string | ArrayBuffer | Uint8Array): Uint8Array => {
  if (typeof data === "string") return new TextEncoder().encode(data);
  if (data instanceof Uint8Array) return new Uint8Array(data);
  return new Uint8Array(data);
};

const concatBytes = (chunks: Uint8Array[]): Uint8Array => {
  const total = chunks.reduce((sum, chunk) => sum + chunk.byteLength, 0);
  const result = new Uint8Array(total);
  let offset = 0;
  for (const chunk of chunks) {
    result.set(chunk, offset);
    offset += chunk.byteLength;
  }
  return result;
};

const toArrayBuffer = (bytes: Uint8Array): ArrayBuffer =>
  bytes.buffer.slice(
    bytes.byteOffset,
    bytes.byteOffset + bytes.byteLength
  ) as ArrayBuffer;

function arrayResponse(
  data: string | ArrayBuffer | Uint8Array,
  options: {
    ok?: boolean;
    status?: number;
    contentLength?: string;
  } = {}
): FakeResponse {
  const bytes = toBytes(data);
  const buffer = toArrayBuffer(bytes);
  const headers: Record<string, string> = {};
  if (options.contentLength !== undefined) {
    headers["content-length"] = options.contentLength;
  }
  return {
    ok: options.ok ?? true,
    status: options.status ?? 200,
    headers: {
      get: name => headers[name.toLowerCase()],
    },
    body: undefined,
    arrayBuffer: async () => buffer.slice(0),
  };
}

function streamResponse(
  chunks: Array<Uint8Array | undefined>,
  options: { contentLength?: string } = {}
): FakeResponse {
  const bytes = concatBytes(
    chunks.filter((chunk): chunk is Uint8Array => chunk !== undefined)
  );
  const buffer = toArrayBuffer(bytes);
  let index = 0;
  const reader = {
    read: async (): Promise<{ done: boolean; value?: Uint8Array }> => {
      if (index >= chunks.length) return { done: true };
      const value = chunks[index];
      index += 1;
      return { done: false, value };
    },
  };
  return {
    ok: true,
    status: 200,
    headers: {
      get: name =>
        name.toLowerCase() === "content-length"
          ? options.contentLength
          : undefined,
    },
    body: { getReader: () => reader },
    arrayBuffer: async () => buffer.slice(0),
  };
}

const errorResponse = (status: number): FakeResponse =>
  arrayResponse("missing", { ok: false, status });

class FakeBlob {
  private readonly bytes: Uint8Array;

  constructor(parts: Array<Uint8Array | ArrayBuffer | string>) {
    this.bytes = concatBytes(
      parts.map(part =>
        typeof part === "string"
          ? new TextEncoder().encode(part)
          : toBytes(part)
      )
    );
  }

  stream(): ReadableStream<Uint8Array> {
    const bytes = this.bytes;
    return new ReadableStream<Uint8Array>({
      start(controller) {
        controller.enqueue(bytes);
        controller.close();
      },
    });
  }
}

function createFakeWasm(): FakeWasmHarness {
  const memoryBuffer = new ArrayBuffer(MEMORY_SIZE);
  const memory = { buffer: memoryBuffer };
  let nextPointer = 1024;
  let allocCalls = 0;
  const failedCalls = new Set<number>();
  const encoder = new TextEncoder();

  const harness: FakeWasmHarness = {
    memoryBuffer,
    memory,
    moduleBytes: [],
    nowResult: undefined,
    writeString(pointer, value) {
      const bytes = encoder.encode(value);
      new Uint8Array(memoryBuffer).set(bytes, pointer);
      new Uint8Array(memoryBuffer)[pointer + bytes.length] = 0;
      return pointer;
    },
    writeBytes(pointer, bytes) {
      new Uint8Array(memoryBuffer).set(bytes, pointer);
      return pointer;
    },
    writeAtEnd(value) {
      const bytes = encoder.encode(value);
      const pointer = memoryBuffer.byteLength - bytes.length;
      new Uint8Array(memoryBuffer).set(bytes, pointer);
      return pointer;
    },
    failAllocAt(relativeCall) {
      failedCalls.add(allocCalls + relativeCall);
    },
    allocCallCount: () => allocCalls,
    exports: {
      memory: memory as unknown as WebAssembly.Memory,
      tinyasr_alloc: vi.fn((size: number): number => {
        allocCalls += 1;
        if (failedCalls.has(allocCalls)) return 0;
        const pointer = nextPointer;
        nextPointer += Math.max(size, 16);
        return pointer;
      }),
      tinyasr_dealloc: vi.fn((_pointer: number, _size: number): void => {}),
      tinyasr_clock: vi.fn((): unknown => 123),
      tinyasr_load: vi.fn(
        (
          _asrPointer: number,
          _asrLength: number,
          _vadPointer: number,
          _vadLength: number,
          _errorPointer: number,
          _errorLength: number
        ): number => 777
      ),
      tinyasr_session_new: vi.fn(
        (
          _models: number,
          _languagePointer: number,
          _clock: unknown,
          _beam: number,
          _lowCpu: number,
          _errorPointer: number,
          _errorLength: number
        ): number => 888
      ),
      tinyasr_session_push: vi.fn(
        (_session: number, _pcmPointer: number, _samples: number): number => 0
      ),
      tinyasr_session_finish: vi.fn((_session: number): number => 0),
      tinyasr_session_free: vi.fn((_session: number): void => {}),
    },
  };
  return harness;
}

const readCStringAt = (buffer: ArrayBuffer, pointer: number): string => {
  const bytes = new Uint8Array(buffer);
  let end = pointer;
  while (end < bytes.length && bytes[end] !== 0) end += 1;
  return new TextDecoder().decode(bytes.subarray(pointer, end));
};

const readFloat32At = (
  buffer: ArrayBuffer,
  pointer: number,
  count: number
): Float32Array => new Float32Array(buffer, pointer, count);

let posted: WorkerToMainMessage[] = [];
let messageHandler: Listener | undefined;

const postedOfType = <T extends WorkerToMainMessage["type"]>(type: T) =>
  posted.filter(
    (message): message is Extract<WorkerToMainMessage, { type: T }> =>
      message.type === type
  );

const send = (message: MainToWorkerMessage): void => {
  if (!messageHandler) throw new Error("message handler is not registered");
  messageHandler({ data: message } as MessageEvent<MainToWorkerMessage>);
};

const waitForType = async (
  type: WorkerToMainMessage["type"],
  count = 1
): Promise<void> => {
  await vi.waitFor(() => {
    expect(postedOfType(type)).toHaveLength(count);
  });
};

const settle = (): Promise<void> =>
  new Promise(resolve => {
    setTimeout(resolve, 0);
  });

interface WorkerSetupOptions {
  baseUrl?: string;
  routes?: Record<string, FetchRoute>;
  validate?: (bytes: ArrayBuffer) => boolean;
  moduleError?: unknown;
  instanceError?: unknown;
}

interface WorkerSetup {
  wasm: FakeWasmHarness;
  fetchMock: ReturnType<typeof vi.fn>;
  routes: Map<string, FetchRoute>;
}

async function setupWorker(
  overrideRoutes: Record<string, FetchRoute> = {},
  options: WorkerSetupOptions = {}
): Promise<WorkerSetup> {
  posted = [];
  messageHandler = undefined;
  vi.stubGlobal(
    "postMessage",
    vi.fn((message: WorkerToMainMessage) => {
      posted.push(message);
    })
  );
  vi.stubGlobal(
    "addEventListener",
    vi.fn((type: string, listener: Listener) => {
      if (type === "message") messageHandler = listener;
    })
  );
  vi.stubGlobal("Blob", FakeBlob);

  const wasm = createFakeWasm();
  const moduleError = options.moduleError;
  const instanceError = options.instanceError;
  vi.stubGlobal("WebAssembly", {
    validate: vi.fn((candidate: ArrayBuffer) =>
      options.validate ? options.validate(candidate) : true
    ),
    Module: class {
      constructor(readonly bytes: ArrayBuffer) {
        if (moduleError !== undefined) throw moduleError;
        wasm.moduleBytes.push(bytes);
      }
    },
    Instance: class {
      readonly exports: unknown;

      constructor(_module: unknown, imports: unknown) {
        if (instanceError !== undefined) throw instanceError;
        const environment = (
          imports as { env?: { now?: () => number } } | undefined
        )?.env;
        if (environment?.now) wasm.nowResult = environment.now();
        this.exports = wasm.exports;
      }
    },
  });

  const baseUrl = options.baseUrl ?? DEFAULT_BASE;
  const routes = new Map<string, FetchRoute>([
    [`${baseUrl}tinyasr-relaxed.wasm`, arrayResponse(WASM_BYTES)],
    [`${baseUrl}tinyasr.wasm`, arrayResponse(WASM_BYTES)],
    [`${baseUrl}silero_vad.onnx.gz`, arrayResponse(VAD_BYTES)],
    [`${baseUrl}en-ru-uk.tzf.gz`, arrayResponse(MODEL_BYTES)],
    ...Object.entries(overrideRoutes),
  ]);
  const fetchMock = vi.fn(async (input: RequestInfo | URL) => {
    const url = String(input);
    const route = routes.get(url);
    if (!route) throw new Error(`Unexpected fetch: ${url}`);
    return typeof route === "function" ? route() : route;
  });
  vi.stubGlobal("fetch", fetchMock);

  vi.resetModules();
  await import("./tinyAsr.worker");
  expect(messageHandler).toBeTypeOf("function");
  return { wasm, fetchMock, routes };
}

const initWorker = async (assetsBaseUrl = DEFAULT_BASE): Promise<void> => {
  send({ type: "init", assetsBaseUrl });
  await waitForType("ready");
};

const startWorkerSession = async (
  language: AsrLanguage = "ru"
): Promise<void> => {
  const count = postedOfType("started").length;
  send({ type: "start", language });
  await waitForType("started", count + 1);
};

describe("tinyAsr.worker", () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it("initializes wasm and models, reports progress and normalizes base URL", async () => {
    const { wasm, fetchMock } = await setupWorker(
      {},
      {
        baseUrl: DEFAULT_BASE,
      }
    );
    fetchMock.mockClear();

    send({ type: "init", assetsBaseUrl: "https://assets.test" });
    await waitForType("ready");

    expect(fetchMock.mock.calls.map(([url]) => String(url))).toEqual([
      `${DEFAULT_BASE}tinyasr-relaxed.wasm`,
      `${DEFAULT_BASE}silero_vad.onnx.gz`,
      `${DEFAULT_BASE}en-ru-uk.tzf.gz`,
    ]);
    expect(postedOfType("progress")).toEqual([
      {
        type: "progress",
        progress: {
          phase: "wasm",
          loadedBytes: WASM_BYTES.length,
          totalBytes: WASM_BYTES.length,
        },
      },
      {
        type: "progress",
        progress: {
          phase: "vad",
          loadedBytes: VAD_BYTES.length,
          totalBytes: VAD_BYTES.length,
        },
      },
      {
        type: "progress",
        progress: {
          phase: "model",
          loadedBytes: MODEL_BYTES.length,
          totalBytes: MODEL_BYTES.length,
        },
      },
    ]);
    expect(wasm.nowResult).toBeTypeOf("number");
    expect(wasm.moduleBytes).toHaveLength(1);
    expect(new Uint8Array(wasm.moduleBytes[0])).toEqual(WASM_BYTES);

    const loadArguments = wasm.exports.tinyasr_load.mock.calls[0];
    expect(loadArguments).toHaveLength(6);
    const [
      asrPointer,
      asrLength,
      vadPointer,
      vadLength,
      errorPointer,
      errorLength,
    ] = loadArguments as [number, number, number, number, number, number];
    expect(asrLength).toBe(MODEL_BYTES.length);
    expect(vadLength).toBe(VAD_BYTES.length);
    expect(errorLength).toBe(256);
    expect(new Uint8Array(wasm.memoryBuffer, asrPointer, asrLength)).toEqual(
      MODEL_BYTES
    );
    expect(new Uint8Array(wasm.memoryBuffer, vadPointer, vadLength)).toEqual(
      VAD_BYTES
    );
    expect(wasm.exports.tinyasr_dealloc.mock.calls).toEqual([
      [asrPointer, MODEL_BYTES.length],
      [vadPointer, VAD_BYTES.length],
      [errorPointer, 256],
    ]);
    expect(posted.at(-1)).toEqual({ type: "ready" });
  });

  it("reports streaming progress and gunzips compressed model assets", async () => {
    const vadRaw = new Uint8Array([10, 20, 30]);
    const modelRaw = new Uint8Array([40, 50]);
    const vadGz = new Uint8Array(gzipSync(Buffer.from(vadRaw)));
    const modelGz = new Uint8Array(gzipSync(Buffer.from(modelRaw)));
    const wasmBytes = new Uint8Array([0x00, 0x61, 0x73, 0x6d, 9, 8]);
    const { wasm } = await setupWorker({
      [`${DEFAULT_BASE}tinyasr-relaxed.wasm`]: streamResponse(
        [wasmBytes.slice(0, 2), undefined, wasmBytes.slice(2)],
        { contentLength: String(wasmBytes.length) }
      ),
      [`${DEFAULT_BASE}silero_vad.onnx.gz`]: arrayResponse(vadGz, {
        contentLength: String(vadGz.length),
      }),
      [`${DEFAULT_BASE}en-ru-uk.tzf.gz`]: streamResponse(
        [modelGz.slice(0, 5), modelGz.slice(5)],
        { contentLength: String(modelGz.length) }
      ),
    });

    await initWorker();

    const wasmProgress = postedOfType("progress").filter(
      message => message.progress.phase === "wasm"
    );
    expect(wasmProgress.map(({ progress }) => progress)).toEqual([
      {
        phase: "wasm",
        loadedBytes: 2,
        totalBytes: wasmBytes.length,
      },
      {
        phase: "wasm",
        loadedBytes: wasmBytes.length,
        totalBytes: wasmBytes.length,
      },
    ]);
    const modelProgress = postedOfType("progress").filter(
      message => message.progress.phase === "model"
    );
    expect(modelProgress.map(({ progress }) => progress)).toEqual([
      {
        phase: "model",
        loadedBytes: 5,
        totalBytes: modelGz.length,
      },
      {
        phase: "model",
        loadedBytes: modelGz.length,
        totalBytes: modelGz.length,
      },
    ]);

    expect(new Uint8Array(wasm.moduleBytes[0])).toEqual(wasmBytes);
    const loadArguments = wasm.exports.tinyasr_load.mock.calls[0] as number[];
    const [asrPointer, asrLength, vadPointer, vadLength] = loadArguments;
    expect(asrLength).toBe(modelRaw.length);
    expect(vadLength).toBe(vadRaw.length);
    expect(new Uint8Array(wasm.memoryBuffer, asrPointer, asrLength)).toEqual(
      modelRaw
    );
    expect(new Uint8Array(wasm.memoryBuffer, vadPointer, vadLength)).toEqual(
      vadRaw
    );
    expect(posted.at(-1)).toEqual({ type: "ready" });
  });

  it("falls back to plain wasm when relaxed wasm is invalid", async () => {
    const relaxed = new Uint8Array([1]);
    const plain = new Uint8Array([2, 3]);
    const validate = vi.fn(() => false);
    const { wasm, fetchMock } = await setupWorker(
      {
        [`${DEFAULT_BASE}tinyasr-relaxed.wasm`]: arrayResponse(relaxed),
        [`${DEFAULT_BASE}tinyasr.wasm`]: arrayResponse(plain),
      },
      { validate }
    );

    await initWorker();

    expect(validate).toHaveBeenCalledTimes(1);
    expect(fetchMock.mock.calls.map(([url]) => String(url))).toEqual([
      `${DEFAULT_BASE}tinyasr-relaxed.wasm`,
      `${DEFAULT_BASE}tinyasr.wasm`,
      `${DEFAULT_BASE}silero_vad.onnx.gz`,
      `${DEFAULT_BASE}en-ru-uk.tzf.gz`,
    ]);
    expect(new Uint8Array(wasm.moduleBytes[0])).toEqual(plain);
    expect(posted.at(-1)).toEqual({ type: "ready" });
  });

  it("falls back to plain wasm when relaxed wasm fetch fails", async () => {
    const plain = new Uint8Array([4, 5, 6]);
    const { wasm, fetchMock } = await setupWorker({
      [`${DEFAULT_BASE}tinyasr-relaxed.wasm`]: () => {
        throw new Error("network down");
      },
      [`${DEFAULT_BASE}tinyasr.wasm`]: arrayResponse(plain),
    });

    await initWorker();

    expect(fetchMock.mock.calls.map(([url]) => String(url))).toEqual([
      `${DEFAULT_BASE}tinyasr-relaxed.wasm`,
      `${DEFAULT_BASE}tinyasr.wasm`,
      `${DEFAULT_BASE}silero_vad.onnx.gz`,
      `${DEFAULT_BASE}en-ru-uk.tzf.gz`,
    ]);
    expect(new Uint8Array(wasm.moduleBytes[0])).toEqual(plain);
    expect(posted.at(-1)).toEqual({ type: "ready" });
  });

  it("reports an asset error for HTTP failures and fallback file names", async () => {
    await setupWorker({
      [`${DEFAULT_BASE}tinyasr-relaxed.wasm`]: errorResponse(404),
      [`${DEFAULT_BASE}tinyasr.wasm`]: errorResponse(503),
    });

    send({ type: "init", assetsBaseUrl: DEFAULT_BASE });
    await waitForType("error");

    expect(postedOfType("error")[0]).toEqual({
      type: "error",
      code: "asset",
      message: "Файл «tinyasr.wasm» не найден (HTTP 503).",
    });
  });

  it("reports an asset error for network failures and invalid URL base", async () => {
    await setupWorker({
      "http://[/tinyasr-relaxed.wasm": () => {
        throw new Error("offline");
      },
      "http://[/tinyasr.wasm": () => {
        throw new Error("offline");
      },
    });

    send({ type: "init", assetsBaseUrl: "http://[" });
    await waitForType("error");

    expect(postedOfType("error")[0]).toEqual({
      type: "error",
      code: "asset",
      message:
        "Не удалось загрузить файл «http://[/tinyasr.wasm». Проверьте соединение и повторите попытку.",
    });
  });

  it("falls back to the full URL when URL path has no file name", async () => {
    const normalizedBase = "https://assets.test/?x=1/";
    await setupWorker(
      {
        [`${normalizedBase}tinyasr-relaxed.wasm`]: () => {
          throw new Error("offline");
        },
        [`${normalizedBase}tinyasr.wasm`]: () => {
          throw new Error("offline");
        },
      },
      { baseUrl: normalizedBase }
    );

    send({ type: "init", assetsBaseUrl: "https://assets.test/?x=1" });
    await waitForType("error");

    expect(postedOfType("error")[0].message).toContain(
      `${normalizedBase}tinyasr.wasm`
    );
  });

  it("reports a corrupt wasm asset when module construction throws", async () => {
    await setupWorker({}, { moduleError: new Error("bad wasm") });

    send({ type: "init", assetsBaseUrl: DEFAULT_BASE });
    await waitForType("error");

    expect(postedOfType("error")[0]).toEqual({
      type: "error",
      code: "asset",
      message:
        "Файл WebAssembly распознавания речи повреждён или не поддерживается браузером.",
    });
  });

  it.each([
    [
      "Error with message",
      new Error("boom"),
      "Ошибка модуля распознавания речи: boom",
    ],
    [
      "Error without message",
      Object.create(Error.prototype) as Error,
      "Неизвестная ошибка модуля распознавания речи.",
    ],
    ["string", "oops", "Ошибка модуля распознавания речи: oops"],
  ])(
    "wraps non-AsrError instantiation failure: %s",
    async (_name, thrown, expectedMessage) => {
      await setupWorker({}, { instanceError: thrown });

      send({ type: "init", assetsBaseUrl: DEFAULT_BASE });
      await waitForType("error");

      expect(postedOfType("error")[0]).toEqual({
        type: "error",
        code: "worker",
        message: expectedMessage,
      });
    }
  );

  it("requires DecompressionStream for gzip assets", async () => {
    const vadGz = new Uint8Array(gzipSync(Buffer.from([1, 2, 3])));
    await setupWorker({
      [`${DEFAULT_BASE}silero_vad.onnx.gz`]: arrayResponse(vadGz),
    });
    vi.stubGlobal("DecompressionStream", undefined);

    send({ type: "init", assetsBaseUrl: DEFAULT_BASE });
    await waitForType("error");

    expect(postedOfType("error")[0]).toEqual({
      type: "error",
      code: "unsupported",
      message:
        "Браузер не поддерживает распаковку gzip-файлов (нет DecompressionStream).",
    });
  });

  it("reports a corrupt gzip asset", async () => {
    const corrupt = new Uint8Array([0x1f, 0x8b, 0x00, 0x01, 0x02, 0x03]);
    await setupWorker({
      [`${DEFAULT_BASE}silero_vad.onnx.gz`]: arrayResponse(corrupt),
      [`${DEFAULT_BASE}en-ru-uk.tzf.gz`]: arrayResponse(new Uint8Array([0x1f])),
    });

    send({ type: "init", assetsBaseUrl: DEFAULT_BASE });
    await waitForType("error");

    expect(postedOfType("error")[0]).toEqual({
      type: "error",
      code: "asset",
      message:
        "Не удалось распаковать файл «silero_vad.onnx.gz»: файл повреждён.",
    });
  });

  it("reports model allocation errors for the model and error buffers", async () => {
    const first = await setupWorker();
    first.wasm.failAllocAt(2);
    send({ type: "init", assetsBaseUrl: DEFAULT_BASE });
    await waitForType("error");
    expect(postedOfType("error")[0]).toEqual({
      type: "error",
      code: "model",
      message: "Недостаточно памяти для загрузки модели распознавания речи.",
    });
    expect(first.wasm.exports.tinyasr_dealloc).toHaveBeenCalledTimes(1);

    const second = await setupWorker();
    second.wasm.failAllocAt(3);
    send({ type: "init", assetsBaseUrl: DEFAULT_BASE });
    await waitForType("error");
    expect(postedOfType("error")[0]).toEqual({
      type: "error",
      code: "model",
      message: "Недостаточно памяти для загрузки модели распознавания речи.",
    });
    expect(second.wasm.exports.tinyasr_dealloc).toHaveBeenCalledTimes(2);
  });

  it("reports tinyasr_load failures with and without a reason", async () => {
    const withReason = await setupWorker();
    withReason.wasm.exports.tinyasr_load.mockImplementationOnce(
      (
        _asr: number,
        _asrLength: number,
        _vad: number,
        _vadLength: number,
        errorPointer: number
      ) => {
        withReason.wasm.writeString(errorPointer, "битый файл");
        return 0;
      }
    );
    send({ type: "init", assetsBaseUrl: DEFAULT_BASE });
    await waitForType("error");
    expect(postedOfType("error")[0]).toEqual({
      type: "error",
      code: "model",
      message: "Не удалось загрузить модель распознавания речи: битый файл",
    });
    expect(withReason.wasm.exports.tinyasr_dealloc).toHaveBeenCalledTimes(3);

    const withoutReason = await setupWorker();
    withoutReason.wasm.exports.tinyasr_load.mockReturnValueOnce(0);
    send({ type: "init", assetsBaseUrl: DEFAULT_BASE });
    await waitForType("error");
    expect(postedOfType("error")[0]).toEqual({
      type: "error",
      code: "model",
      message: "Не удалось загрузить модель распознавания речи.",
    });
  });

  it("starts a session, passes language and clock, and frees a previous session", async () => {
    const { wasm } = await setupWorker();
    await initWorker();

    await startWorkerSession("ru");

    const newCall = wasm.exports.tinyasr_session_new.mock.calls[0] as [
      number,
      number,
      unknown,
      number,
      number,
      number,
      number,
    ];
    expect(wasm.exports.tinyasr_clock).toHaveBeenCalledTimes(1);
    expect(newCall[0]).toBe(777);
    expect(newCall[2]).toBe(123);
    expect(newCall[3]).toBe(1);
    expect(newCall[4]).toBe(0);
    expect(newCall[6]).toBe(512);
    expect(readCStringAt(wasm.memoryBuffer, newCall[1])).toBe("ru");
    const languagePointer = newCall[1];
    const errorPointer = newCall[5];
    expect(wasm.exports.tinyasr_dealloc).toHaveBeenCalledWith(
      languagePointer,
      3
    );
    expect(wasm.exports.tinyasr_dealloc).toHaveBeenCalledWith(
      errorPointer,
      512
    );
    expect(wasm.exports.tinyasr_session_free).not.toHaveBeenCalled();

    wasm.exports.tinyasr_session_new.mockReturnValueOnce(999);
    await startWorkerSession("en");
    expect(wasm.exports.tinyasr_session_free).toHaveBeenCalledTimes(1);
    expect(wasm.exports.tinyasr_session_free).toHaveBeenCalledWith(888);
    const secondCall = wasm.exports.tinyasr_session_new.mock.calls[1] as [
      number,
      number,
      unknown,
      number,
      number,
      number,
      number,
    ];
    expect(readCStringAt(wasm.memoryBuffer, secondCall[1])).toBe("en");
    expect(secondCall[0]).toBe(777);
  });

  it("rejects start before model is loaded and allocates error buffer safely", async () => {
    const { wasm } = await setupWorker();

    send({ type: "start", language: "ru" });
    await waitForType("error");
    expect(postedOfType("error")[0]).toEqual({
      type: "error",
      code: "model",
      message: "Модель распознавания речи не загружена.",
    });
    expect(wasm.exports.tinyasr_session_new).not.toHaveBeenCalled();

    await initWorker();
    posted = [];
    wasm.exports.tinyasr_alloc.mockClear();
    wasm.exports.tinyasr_dealloc.mockClear();
    wasm.failAllocAt(2);
    send({ type: "start", language: "ru" });
    await waitForType("error");
    expect(postedOfType("error")[0]).toEqual({
      type: "error",
      code: "session",
      message: "Недостаточно памяти для запуска распознавания речи.",
    });
    expect(wasm.exports.tinyasr_dealloc).toHaveBeenCalledWith(
      expect.any(Number),
      3
    );
  });

  it("reports session_new failures with and without a reason", async () => {
    const withReason = await setupWorker();
    await initWorker();
    withReason.wasm.exports.tinyasr_session_new.mockImplementationOnce(
      (
        _models: number,
        _languagePointer: number,
        _clock: unknown,
        _beam: number,
        _lowCpu: number,
        errorPointer: number
      ) => {
        withReason.wasm.writeString(errorPointer, "нет ресурсов");
        return 0;
      }
    );
    send({ type: "start", language: "en" });
    await waitForType("error");
    expect(postedOfType("error")[0]).toEqual({
      type: "error",
      code: "session",
      message: "Не удалось запустить распознавание (en): нет ресурсов",
    });

    const withoutReason = await setupWorker();
    await initWorker();
    withoutReason.wasm.exports.tinyasr_session_new.mockReturnValueOnce(0);
    send({ type: "start", language: "ru" });
    await waitForType("error");
    expect(postedOfType("error")[0]).toEqual({
      type: "error",
      code: "session",
      message: "Не удалось запустить распознавание (ru).",
    });
  });

  it("ignores audio before a session exists and pushes samples with events", async () => {
    const { wasm } = await setupWorker();

    send({ type: "audio", pcm: new Float32Array([1, 2]) });
    await settle();
    expect(posted).toEqual([]);
    expect(wasm.exports.tinyasr_alloc).not.toHaveBeenCalled();

    await initWorker();
    const beforeAudio = posted.length;
    send({ type: "audio", pcm: new Float32Array([1, 2]) });
    await settle();
    expect(posted).toHaveLength(beforeAudio);
    expect(wasm.exports.tinyasr_alloc).toHaveBeenCalledTimes(3);

    await startWorkerSession("ru");
    posted = [];
    wasm.exports.tinyasr_dealloc.mockClear();

    const eventsJson =
      '[{"type":"commit","words":[{"text":"привет","start":0,"end":1,"join":true}]}]';
    wasm.exports.tinyasr_session_push.mockImplementationOnce(
      (session: number, pcmPointer: number, samples: number) => {
        expect(session).toBe(888);
        expect(samples).toBe(2);
        expect([...readFloat32At(wasm.memoryBuffer, pcmPointer, 2)]).toEqual([
          0.5, -0.25,
        ]);
        wasm.writeString(EVENT_POINTER, eventsJson);
        return EVENT_POINTER;
      }
    );
    send({ type: "audio", pcm: new Float32Array([0.5, -0.25]) });
    await waitForType("events");
    expect(postedOfType("events")[0]).toEqual({
      type: "events",
      events: [
        {
          type: "commit",
          words: [{ text: "привет", start: 0, end: 1, join: true }],
        },
      ],
    });
    const firstPushArguments = wasm.exports.tinyasr_session_push.mock
      .calls[0] as [number, number, number];
    expect(wasm.exports.tinyasr_dealloc).toHaveBeenLastCalledWith(
      firstPushArguments[1],
      8
    );

    // empty response and null pointer do not emit events
    wasm.exports.tinyasr_session_push.mockReturnValueOnce(
      wasm.writeString(EVENT_POINTER, "[]")
    );
    send({ type: "audio", pcm: new Float32Array([1, 1]) });
    wasm.exports.tinyasr_session_push.mockReturnValueOnce(0);
    send({ type: "audio", pcm: new Float32Array([2, 2]) });
    await vi.waitFor(() => {
      expect(wasm.exports.tinyasr_dealloc).toHaveBeenCalledTimes(3);
    });
    expect(postedOfType("events")).toHaveLength(1);
    expect(posted).toEqual(postedOfType("events"));

    // event string at the end of memory without a terminating zero
    const boundaryJson =
      '[{"type":"partial","open":[{"text":"а","start":0,"end":1}],"tail":[]}]';
    const boundaryPointer = wasm.writeAtEnd(boundaryJson);
    wasm.exports.tinyasr_session_push.mockReturnValueOnce(boundaryPointer);
    const eventsBefore = postedOfType("events").length;
    send({ type: "audio", pcm: new Float32Array([3, 3]) });
    await waitForType("events", eventsBefore + 1);
    expect(postedOfType("events").at(-1)).toEqual({
      type: "events",
      events: [
        {
          type: "partial",
          open: [{ text: "а", start: 0, end: 1 }],
          tail: [],
        },
      ],
    });
  });

  it("reports audio allocation and event parsing errors", async () => {
    const { wasm } = await setupWorker();
    await initWorker();
    await startWorkerSession("ru");
    posted = [];

    wasm.failAllocAt(1);
    send({ type: "audio", pcm: new Float32Array([1, 2, 3]) });
    await waitForType("error");
    expect(postedOfType("error")[0]).toEqual({
      type: "error",
      code: "session",
      message: "Недостаточно памяти для обработки аудио.",
    });
    expect(wasm.exports.tinyasr_session_push).not.toHaveBeenCalled();

    posted = [];
    wasm.exports.tinyasr_session_push.mockReturnValueOnce(
      wasm.writeString(EVENT_POINTER, "{not json")
    );
    const deallocBefore = wasm.exports.tinyasr_dealloc.mock.calls.length;
    send({ type: "audio", pcm: new Float32Array([4, 5]) });
    await waitForType("error");
    expect(postedOfType("error")[0]).toEqual({
      type: "error",
      code: "session",
      message: "Не удалось разобрать ответ распознавания речи.",
    });
    expect(wasm.exports.tinyasr_dealloc.mock.calls.length).toBe(
      deallocBefore + 1
    );
  });

  it("stops without a session and finishes a session with events and cleanup", async () => {
    const { wasm } = await setupWorker();

    send({ type: "stop" });
    await waitForType("stopped");
    expect(posted).toEqual([{ type: "stopped" }]);

    await initWorker();
    await startWorkerSession("ru");
    posted = [];

    const finishJson =
      '[{"type":"replace","words":[{"text":"готово","start":0,"end":1}]}]';
    wasm.exports.tinyasr_session_finish.mockImplementationOnce(
      (session: number) => {
        expect(session).toBe(888);
        return wasm.writeString(EVENT_POINTER, finishJson);
      }
    );
    send({ type: "stop" });
    await waitForType("stopped");
    expect(posted).toEqual([
      {
        type: "events",
        events: [
          {
            type: "replace",
            words: [{ text: "готово", start: 0, end: 1 }],
          },
        ],
      },
      { type: "stopped" },
    ]);
    expect(wasm.exports.tinyasr_session_free).toHaveBeenCalledTimes(1);
    expect(wasm.exports.tinyasr_session_free).toHaveBeenCalledWith(888);

    send({ type: "stop" });
    await waitForType("stopped", 2);
    expect(wasm.exports.tinyasr_session_free).toHaveBeenCalledTimes(1);
    expect(wasm.exports.tinyasr_session_finish).toHaveBeenCalledTimes(1);
  });

  it("frees the session and reports parse errors from finish", async () => {
    const { wasm } = await setupWorker();
    await initWorker();
    await startWorkerSession("ru");
    posted = [];

    wasm.exports.tinyasr_session_finish.mockReturnValueOnce(
      wasm.writeString(EVENT_POINTER, "broken")
    );
    send({ type: "stop" });
    await waitForType("error");

    expect(postedOfType("error")[0]).toEqual({
      type: "error",
      code: "session",
      message: "Не удалось разобрать ответ распознавания речи.",
    });
    expect(postedOfType("stopped")).toHaveLength(0);
    expect(wasm.exports.tinyasr_session_free).toHaveBeenCalledWith(888);
  });

  it("processes queued messages strictly after init resolves", async () => {
    const gate = Promise.withResolvers<void>();
    const wasmBytes = new Uint8Array([0x00, 0x61, 0x73, 0x6d, 7]);
    const buffer = toArrayBuffer(wasmBytes);
    const delayedResponse: FakeResponse = {
      ...arrayResponse(wasmBytes),
      arrayBuffer: async () => {
        await gate.promise;
        return buffer.slice(0);
      },
    };
    const { wasm } = await setupWorker({
      [`${DEFAULT_BASE}tinyasr-relaxed.wasm`]: delayedResponse,
    });

    const eventsJson =
      '[{"type":"commit","words":[{"text":"раз","start":0,"end":1}]}]';
    wasm.exports.tinyasr_session_push.mockReturnValueOnce(0);
    wasm.exports.tinyasr_session_finish.mockReturnValueOnce(
      wasm.writeString(EVENT_POINTER, eventsJson)
    );

    send({ type: "init", assetsBaseUrl: DEFAULT_BASE });
    send({ type: "start", language: "ru" });
    send({ type: "audio", pcm: new Float32Array([1, 2]) });
    send({ type: "stop" });

    await settle();
    expect(posted).toEqual([]);
    expect(wasm.exports.tinyasr_session_new).not.toHaveBeenCalled();

    gate.resolve();
    await waitForType("stopped");

    expect(posted.at(-1)).toEqual({ type: "stopped" });
    expect(postedOfType("events")[0]).toEqual({
      type: "events",
      events: [
        {
          type: "commit",
          words: [{ text: "раз", start: 0, end: 1 }],
        },
      ],
    });
    const readyIndex = posted.findIndex(message => message.type === "ready");
    const startedIndex = posted.findIndex(
      message => message.type === "started"
    );
    const eventsIndex = posted.findIndex(message => message.type === "events");
    expect(readyIndex).toBeGreaterThanOrEqual(0);
    expect(startedIndex).toBeGreaterThan(readyIndex);
    expect(eventsIndex).toBeGreaterThan(startedIndex);
    expect(
      wasm.exports.tinyasr_session_push.mock.invocationCallOrder[0]
    ).toBeLessThan(
      wasm.exports.tinyasr_session_finish.mock.invocationCallOrder[0]
    );
    expect(wasm.exports.tinyasr_session_free).toHaveBeenCalledWith(888);
  });
});
