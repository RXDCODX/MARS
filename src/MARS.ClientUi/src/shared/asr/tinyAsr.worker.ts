/* eslint-disable unicorn/filename-case -- имя задано контрактом адаптера */
import { parseTinyAsrEvents } from "./tiny-asr-events";
import type {
  AsrErrorCode,
  AsrEvent,
  AsrLanguage,
  AsrLoadProgress,
} from "./types";
import { AsrError } from "./types";
import type {
  MainToWorkerMessage,
  WorkerToMainMessage,
} from "./worker-protocol";

interface TinyAsrExports {
  memory: WebAssembly.Memory;
  tinyasr_alloc(size: number): number;
  tinyasr_dealloc(pointer: number, size: number): void;
  tinyasr_clock(): unknown;
  tinyasr_load(
    asrPointer: number,
    asrLength: number,
    vadPointer: number,
    vadLength: number,
    errorPointer: number,
    errorLength: number
  ): number;
  tinyasr_session_new(
    models: number,
    languagePointer: number,
    clock: unknown,
    beam: number,
    lowCpu: number,
    errorPointer: number,
    errorLength: number
  ): number;
  tinyasr_session_push(
    session: number,
    pcmPointer: number,
    samples: number
  ): number;
  tinyasr_session_finish(session: number): number;
  tinyasr_session_free(session: number): void;
}

interface WorkerScope {
  postMessage(message: WorkerToMainMessage): void;
  addEventListener(
    type: "message",
    listener: (event: MessageEvent<MainToWorkerMessage>) => void
  ): void;
}

const scope = globalThis as unknown as WorkerScope;

// greedy full-context pass: заметно быстрее beam=4 в wasm при том же качестве
const BEAM_WIDTH = 1;
const ERROR_BUFFER_SIZE = 512;
const LOAD_ERROR_BUFFER_SIZE = 256;

const state: {
  wasm?: TinyAsrExports;
  modelsPointer: number;
  sessionPointer: number;
} = { modelsPointer: 0, sessionPointer: 0 };

function requireWasm(): TinyAsrExports {
  if (!state.wasm) {
    throw new AsrError(
      "session",
      "Модуль распознавания речи не инициализирован."
    );
  }
  return state.wasm;
}

function memoryBytes(): Uint8Array {
  const memory = requireWasm().memory;
  // eslint-disable-next-line unicorn/no-unsafe-buffer-conversion -- memory.buffer — полный ArrayBuffer, byteOffset не нужен
  return new Uint8Array(memory.buffer);
}

function readCString(pointer: number): string {
  if (!pointer) return "";
  const bytes = memoryBytes();
  let end = pointer;
  while (end < bytes.length && bytes[end] !== 0) end += 1;
  return new TextDecoder().decode(bytes.subarray(pointer, end));
}

function allocateBytes(bytes: Uint8Array): number {
  const current = requireWasm();
  const pointer = current.tinyasr_alloc(bytes.length);
  if (!pointer) {
    throw new AsrError(
      "model",
      "Недостаточно памяти для загрузки модели распознавания речи."
    );
  }
  memoryBytes().set(bytes, pointer);
  return pointer;
}

function deallocate(pointer: number, length: number): void {
  if (state.wasm && pointer) state.wasm.tinyasr_dealloc(pointer, length);
}

function releaseSession(): void {
  if (state.sessionPointer && state.wasm) {
    state.wasm.tinyasr_session_free(state.sessionPointer);
  }
  state.sessionPointer = 0;
}

function fileNameFromUrl(url: string): string {
  try {
    const path = new URL(url, "http://localhost/").pathname;
    return decodeURIComponent(path.slice(path.lastIndexOf("/") + 1)) || url;
  } catch {
    return url;
  }
}

async function fetchBuffer(
  url: string,
  onProgress?: (loadedBytes: number, totalBytes: number | undefined) => void
): Promise<ArrayBuffer> {
  let response: Response;
  try {
    response = await fetch(url);
  } catch {
    throw new AsrError(
      "asset",
      `Не удалось загрузить файл «${fileNameFromUrl(url)}». Проверьте соединение и повторите попытку.`
    );
  }

  if (!response.ok) {
    throw new AsrError(
      "asset",
      `Файл «${fileNameFromUrl(url)}» не найден (HTTP ${response.status}).`
    );
  }

  const contentLength = response.headers.get("content-length");
  const parsedTotal = contentLength ? Number(contentLength) : NaN;
  const totalBytes =
    Number.isFinite(parsedTotal) && parsedTotal > 0 ? parsedTotal : undefined;

  if (!response.body) {
    const buffer = await response.arrayBuffer();
    onProgress?.(buffer.byteLength, totalBytes ?? buffer.byteLength);
    return buffer;
  }

  const reader = response.body.getReader();
  const chunks: Uint8Array[] = [];
  let loadedBytes = 0;

  for (;;) {
    const { done, value } = await reader.read();
    if (done) break;
    if (value) {
      chunks.push(value);
      loadedBytes += value.byteLength;
      onProgress?.(loadedBytes, totalBytes);
    }
  }

  const result = new Uint8Array(loadedBytes);
  let offset = 0;
  for (const chunk of chunks) {
    result.set(chunk, offset);
    offset += chunk.byteLength;
  }
  return result.buffer;
}

async function gunzipIfNeeded(
  buffer: ArrayBuffer,
  label: string
): Promise<ArrayBuffer> {
  const header = new Uint8Array(buffer, 0, Math.min(2, buffer.byteLength));
  if (header.length < 2 || header[0] !== 0x1f || header[1] !== 0x8b) {
    return buffer;
  }
  if (typeof DecompressionStream === "undefined") {
    throw new AsrError(
      "unsupported",
      "Браузер не поддерживает распаковку gzip-файлов (нет DecompressionStream)."
    );
  }
  try {
    const stream = new Blob([new Uint8Array(buffer)])
      .stream()
      .pipeThrough(new DecompressionStream("gzip"));
    return await new Response(stream).arrayBuffer();
  } catch {
    throw new AsrError(
      "asset",
      `Не удалось распаковать файл «${label}»: файл повреждён.`
    );
  }
}

async function loadWasmModule(
  baseUrl: string,
  reportProgress: (progress: AsrLoadProgress) => void
): Promise<WebAssembly.Module> {
  const relaxedUrl = `${baseUrl}tinyasr-relaxed.wasm`;
  const plainUrl = `${baseUrl}tinyasr.wasm`;
  let bytes: ArrayBuffer | undefined;

  try {
    const candidate = await fetchBuffer(relaxedUrl, (loadedBytes, total) =>
      reportProgress({ phase: "wasm", loadedBytes, totalBytes: total })
    );
    if (WebAssembly.validate(candidate)) bytes = candidate;
  } catch {
    bytes = undefined;
  }

  if (!bytes) {
    bytes = await fetchBuffer(plainUrl, (loadedBytes, total) =>
      reportProgress({ phase: "wasm", loadedBytes, totalBytes: total })
    );
  }

  try {
    return new WebAssembly.Module(bytes);
  } catch {
    throw new AsrError(
      "asset",
      "Файл WebAssembly распознавания речи повреждён или не поддерживается браузером."
    );
  }
}

function instantiateWasm(module: WebAssembly.Module): TinyAsrExports {
  const instance = new WebAssembly.Instance(module, {
    env: { now: () => performance.now() / 1000 },
  });
  return instance.exports as unknown as TinyAsrExports;
}

function loadModel(asrBuffer: ArrayBuffer, vadBuffer: ArrayBuffer): number {
  const current = requireWasm();
  const asr = new Uint8Array(asrBuffer);
  const vad = new Uint8Array(vadBuffer);
  const asrPointer = allocateBytes(asr);
  let vadPointer = 0;
  const errorPointer = current.tinyasr_alloc(LOAD_ERROR_BUFFER_SIZE);

  try {
    if (!errorPointer) {
      throw new AsrError(
        "model",
        "Недостаточно памяти для загрузки модели распознавания речи."
      );
    }
    vadPointer = allocateBytes(vad);
    memoryBytes()[errorPointer] = 0;
    const loaded = current.tinyasr_load(
      asrPointer,
      asr.length,
      vadPointer,
      vad.length,
      errorPointer,
      LOAD_ERROR_BUFFER_SIZE
    );
    if (!loaded) {
      const reason = readCString(errorPointer);
      throw new AsrError(
        "model",
        reason
          ? `Не удалось загрузить модель распознавания речи: ${reason}`
          : "Не удалось загрузить модель распознавания речи."
      );
    }
    return loaded;
  } finally {
    deallocate(asrPointer, asr.length);
    if (vadPointer) deallocate(vadPointer, vad.length);
    if (errorPointer) {
      current.tinyasr_dealloc(errorPointer, LOAD_ERROR_BUFFER_SIZE);
    }
  }
}

function postEvents(pointer: number): void {
  if (!pointer) return;
  let events: AsrEvent[];
  try {
    events = parseTinyAsrEvents(readCString(pointer));
  } catch {
    throw new AsrError(
      "session",
      "Не удалось разобрать ответ распознавания речи."
    );
  }
  if (events.length > 0) scope.postMessage({ type: "events", events });
}

function startSession(language: AsrLanguage): void {
  if (!state.modelsPointer) {
    throw new AsrError("model", "Модель распознавания речи не загружена.");
  }
  const current = requireWasm();
  releaseSession();

  const languageBytes = new TextEncoder().encode(`${language}\0`);
  const languagePointer = allocateBytes(languageBytes);
  const errorPointer = current.tinyasr_alloc(ERROR_BUFFER_SIZE);

  try {
    if (!errorPointer) {
      throw new AsrError(
        "session",
        "Недостаточно памяти для запуска распознавания речи."
      );
    }
    memoryBytes()[errorPointer] = 0;
    const created = current.tinyasr_session_new(
      state.modelsPointer,
      languagePointer,
      current.tinyasr_clock(),
      BEAM_WIDTH,
      0,
      errorPointer,
      ERROR_BUFFER_SIZE
    );
    if (!created) {
      const reason = readCString(errorPointer);
      throw new AsrError(
        "session",
        reason
          ? `Не удалось запустить распознавание (${language}): ${reason}`
          : `Не удалось запустить распознавание (${language}).`
      );
    }
    state.sessionPointer = created;
  } finally {
    deallocate(languagePointer, languageBytes.length);
    if (errorPointer) current.tinyasr_dealloc(errorPointer, ERROR_BUFFER_SIZE);
  }

  scope.postMessage({ type: "started" });
}

function pushAudio(samples: Float32Array): void {
  if (!state.sessionPointer) return;
  const current = requireWasm();
  const byteLength = samples.length * Float32Array.BYTES_PER_ELEMENT;
  const pcmPointer = current.tinyasr_alloc(byteLength);
  if (!pcmPointer) {
    throw new AsrError("session", "Недостаточно памяти для обработки аудио.");
  }
  new Float32Array(current.memory.buffer, pcmPointer, samples.length).set(
    samples
  );
  try {
    const eventsPointer = current.tinyasr_session_push(
      state.sessionPointer,
      pcmPointer,
      samples.length
    );
    postEvents(eventsPointer);
  } finally {
    current.tinyasr_dealloc(pcmPointer, byteLength);
  }
}

function finishSession(): void {
  if (!state.sessionPointer || !state.wasm) return;
  const current = state.wasm;
  const active = state.sessionPointer;
  state.sessionPointer = 0;
  try {
    postEvents(current.tinyasr_session_finish(active));
  } finally {
    current.tinyasr_session_free(active);
  }
}

function reportProgress(progress: AsrLoadProgress): void {
  scope.postMessage({ type: "progress", progress });
}

async function initialize(assetsBaseUrl: string): Promise<void> {
  const baseUrl = assetsBaseUrl.endsWith("/")
    ? assetsBaseUrl
    : `${assetsBaseUrl}/`;

  try {
    const module = await loadWasmModule(baseUrl, reportProgress);
    state.wasm = instantiateWasm(module);

    const [vadGz, modelGz] = await Promise.all([
      fetchBuffer(`${baseUrl}silero_vad.onnx.gz`, (loadedBytes, total) =>
        reportProgress({ phase: "vad", loadedBytes, totalBytes: total })
      ),
      fetchBuffer(`${baseUrl}en-ru-uk.tzf.gz`, (loadedBytes, total) =>
        reportProgress({ phase: "model", loadedBytes, totalBytes: total })
      ),
    ]);
    const [vad, model] = await Promise.all([
      gunzipIfNeeded(vadGz, "silero_vad.onnx.gz"),
      gunzipIfNeeded(modelGz, "en-ru-uk.tzf.gz"),
    ]);

    state.modelsPointer = loadModel(model, vad);
    scope.postMessage({ type: "ready" });
  } catch (error) {
    postError(error);
  }
}

function errorPayload(error: unknown): {
  code: AsrErrorCode;
  message: string;
} {
  if (error instanceof AsrError) {
    return { code: error.code, message: error.message };
  }
  const message = error instanceof Error ? error.message : String(error);
  return {
    code: "worker",
    message: message
      ? `Ошибка модуля распознавания речи: ${message}`
      : "Неизвестная ошибка модуля распознавания речи.",
  };
}

function postError(error: unknown): void {
  const { code, message } = errorPayload(error);
  scope.postMessage({ type: "error", code, message });
}

async function handleMessage(message: MainToWorkerMessage): Promise<void> {
  switch (message.type) {
    case "init": {
      await initialize(message.assetsBaseUrl);
      break;
    }
    case "start": {
      startSession(message.language);
      break;
    }
    case "audio": {
      pushAudio(message.pcm);
      break;
    }
    case "stop": {
      finishSession();
      scope.postMessage({ type: "stopped" });
      break;
    }
  }
}

function startMessageLoop(): void {
  const pending: MainToWorkerMessage[] = [];
  let isRunning = false;

  const drain = async (): Promise<void> => {
    if (isRunning) return;
    isRunning = true;
    try {
      while (pending.length > 0) {
        const message = pending.shift();
        if (message) {
          try {
            // init асинхронный, остальные сообщения ждут его и обрабатываются строго по очереди
            await handleMessage(message);
          } catch (error) {
            postError(error);
          }
        }
      }
    } finally {
      isRunning = false;
    }
  };

  scope.addEventListener("message", event => {
    pending.push(event.data);
    void drain();
  });
}

startMessageLoop();
