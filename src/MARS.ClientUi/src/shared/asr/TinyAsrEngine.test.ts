import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { resolveTinyAsrAssetsBaseUrl, TinyAsrEngine } from "./TinyAsrEngine";
import { type AsrEngineOptions, AsrError } from "./types";
import type {
  MainToWorkerMessage,
  WorkerToMainMessage,
} from "./worker-protocol";

type Listener = (event: unknown) => void;

class MockWorker {
  static instances: MockWorker[] = [];
  static throwOnConstruct = false;

  readonly url: URL | string;
  readonly options: WorkerOptions | undefined;
  readonly listeners = new Map<string, Set<Listener>>();
  readonly posted: Array<{
    message: MainToWorkerMessage;
    transfer: Transferable[] | undefined;
  }> = [];
  terminated = 0;
  onPostMessage: ((message: MainToWorkerMessage) => void) | undefined;

  constructor(url: URL | string, options?: WorkerOptions) {
    if (MockWorker.throwOnConstruct) throw new Error("Worker unavailable");
    this.url = url;
    this.options = options;
    MockWorker.instances.push(this);
  }

  addEventListener(type: string, listener: Listener): void {
    const set = this.listeners.get(type) ?? new Set<Listener>();
    set.add(listener);
    this.listeners.set(type, set);
  }

  removeEventListener(type: string, listener: Listener): void {
    this.listeners.get(type)?.delete(listener);
  }

  postMessage(message: MainToWorkerMessage, transfer?: Transferable[]): void {
    this.posted.push({ message, transfer });
    this.onPostMessage?.(message);
  }

  terminate(): void {
    this.terminated += 1;
  }

  emit(type: string, event: unknown = {}): void {
    const listeners = this.listeners.get(type);
    if (!listeners) return;
    for (const listener of listeners) {
      listener(event);
    }
  }

  emitMessage(message: WorkerToMainMessage): void {
    this.emit("message", { data: message });
  }
}

const lastWorker = (): MockWorker => {
  const worker = MockWorker.instances.at(-1);
  if (!worker) throw new Error("Worker was not created");
  return worker;
};

const currentWorker = (): MockWorker => lastWorker();

const messageTypes = (worker: MockWorker): string[] =>
  worker.posted.map(({ message }) => message.type);

describe("resolveTinyAsrAssetsBaseUrl", () => {
  it("resolves tinyasr/ relative to an absolute base URL", () => {
    expect(resolveTinyAsrAssetsBaseUrl("https://example.test/app/")).toBe(
      "https://example.test/app/tinyasr/"
    );
    expect(resolveTinyAsrAssetsBaseUrl("https://example.test/")).toBe(
      "https://example.test/tinyasr/"
    );
  });

  it("resolves root base against the current origin", () => {
    expect(resolveTinyAsrAssetsBaseUrl("/")).toBe(
      `${location.origin}/tinyasr/`
    );
    expect(resolveTinyAsrAssetsBaseUrl("")).toBe(`${location.origin}/tinyasr/`);
  });

  it("uses the build base URL when called without arguments", () => {
    const resolved = resolveTinyAsrAssetsBaseUrl();
    expect(resolved.endsWith("/tinyasr/")).toBe(true);
    expect(resolved).toContain(location.origin);
  });

  it("falls back to string concatenation for an invalid base URL", () => {
    expect(resolveTinyAsrAssetsBaseUrl("http://[bad")).toBe(
      "http://[bad/tinyasr/"
    );
    expect(resolveTinyAsrAssetsBaseUrl("http://[bad/")).toBe(
      "http://[bad/tinyasr/"
    );
  });
});

describe("TinyAsrEngine lifecycle guards", () => {
  beforeEach(() => {
    MockWorker.instances = [];
    MockWorker.throwOnConstruct = false;
    vi.stubGlobal("Worker", MockWorker);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it("rejects operations after dispose", async () => {
    const engine = new TinyAsrEngine();
    engine.dispose();

    await expect(engine.init()).rejects.toMatchObject({
      name: "AsrError",
      code: "disposed",
    });
    await expect(engine.start("ru")).rejects.toBeInstanceOf(AsrError);
    expect(() => engine.push(new Float32Array(640))).not.toThrow();
    await expect(engine.finish()).resolves.toBeUndefined();
  });

  it("rejects unsupported language before touching the worker", async () => {
    const engine = new TinyAsrEngine();
    try {
      await expect(engine.start("de" as "ru")).rejects.toMatchObject({
        code: "session",
      });
      expect(MockWorker.instances).toHaveLength(0);
    } finally {
      engine.dispose();
    }
  });

  it("resolves finish immediately before init", async () => {
    const engine = new TinyAsrEngine();
    await expect(engine.finish()).resolves.toBeUndefined();
    expect(MockWorker.instances).toHaveLength(0);
    engine.dispose();
  });

  it("normalizes invalid and relative asset base URLs in init message", async () => {
    const engine = new TinyAsrEngine({ assetsBaseUrl: "http://[bad" });
    void engine.init();
    expect(lastWorker().posted[0].message).toEqual({
      type: "init",
      assetsBaseUrl: "http://[bad/",
    });
    engine.dispose();

    const trailing = new TinyAsrEngine({ assetsBaseUrl: "http://[bad/" });
    void trailing.init();
    expect(MockWorker.instances[1].posted[0].message).toEqual({
      type: "init",
      assetsBaseUrl: "http://[bad/",
    });
    trailing.dispose();

    const relative = new TinyAsrEngine({
      assetsBaseUrl: "https://example.test/app",
    });
    void relative.init();
    expect(MockWorker.instances[2].posted[0].message).toEqual({
      type: "init",
      assetsBaseUrl: "https://example.test/app/",
    });
    relative.dispose();
  });

  it("initializes one worker, shares the init promise and resolves on ready", async () => {
    const engine = new TinyAsrEngine({
      assetsBaseUrl: "https://example.test/assets",
    });

    const first = engine.init();
    const second = engine.init();
    expect(second).toBe(first);
    expect(MockWorker.instances).toHaveLength(1);
    expect(currentWorker().options).toEqual({ type: "module" });
    expect(currentWorker().posted).toEqual([
      {
        message: {
          type: "init",
          assetsBaseUrl: "https://example.test/assets/",
        },
        transfer: undefined,
      },
    ]);

    currentWorker().emitMessage({ type: "ready" });
    await expect(first).resolves.toBeUndefined();
  });

  it("queues start, audio and stop until ready, transfers a copy and forwards events", async () => {
    const onEvent = vi.fn();
    const onError = vi.fn();
    const onProgress = vi.fn();
    const options: AsrEngineOptions = {
      assetsBaseUrl: "https://example.test/",
      onEvent,
      onError,
      onProgress,
    };
    const engine = new TinyAsrEngine(options);

    const initPromise = engine.init();
    const startPromise = engine.start("ru");
    const samples = new Float32Array([0.25, -0.25]);
    for (const input of [samples, new Float32Array(0)]) engine.push(input);
    const finishPromise = engine.finish();

    const worker = lastWorker();
    expect(messageTypes(worker)).toEqual(["init"]);
    expect(worker.posted).toHaveLength(1);

    worker.emitMessage({ type: "ready" });
    await initPromise;
    expect(messageTypes(worker)).toEqual(["init", "start", "audio", "stop"]);

    const audioMessage = worker.posted[2].message;
    expect(audioMessage.type).toBe("audio");
    if (audioMessage.type === "audio") {
      expect(audioMessage.pcm).toEqual(samples);
      expect(audioMessage.pcm).not.toBe(samples);
      samples[0] = 99;
      expect(audioMessage.pcm[0]).toBeCloseTo(0.25);
      expect(worker.posted[2].transfer).toEqual([audioMessage.pcm.buffer]);
    }
    expect(worker.posted[1].transfer).toBeUndefined();
    expect(worker.posted[3].transfer).toBeUndefined();

    const progress = {
      phase: "model" as const,
      loadedBytes: 5,
      totalBytes: 10,
    };
    worker.emitMessage({ type: "progress", progress });
    expect(onProgress).toHaveBeenCalledWith(progress);

    worker.emitMessage({ type: "started" });
    await startPromise;
    expect(onEvent).toHaveBeenCalledWith({ type: "reset" });

    const events = [
      {
        type: "commit" as const,
        words: [{ text: "привет", start: 0, end: 1 }],
      },
      { type: "reset" as const },
    ];
    worker.emitMessage({ type: "events", events });
    expect(onEvent.mock.calls.map(([event]) => event)).toEqual([
      { type: "reset" },
      ...events,
    ]);

    worker.emitMessage({ type: "stopped" });
    await finishPromise;
    expect(onError).not.toHaveBeenCalled();

    engine.dispose();
    expect(worker.terminated).toBe(1);
  });

  it("sends messages immediately after ready and resolves waiters", async () => {
    const engine = new TinyAsrEngine({
      assetsBaseUrl: "https://example.test/",
    });
    const initPromise = engine.init();
    const worker = lastWorker();
    worker.emitMessage({ type: "ready" });
    await initPromise;

    const startPromise = engine.start("en");
    const localSamples = new Float32Array([1, 2, 3]);
    engine.push(localSamples);
    const finishPromise = engine.finish();

    expect(messageTypes(worker)).toEqual(["init", "start", "audio", "stop"]);
    expect(worker.posted[1].message).toEqual({ type: "start", language: "en" });
    expect(worker.posted[3].message).toEqual({ type: "stop" });
    const audio = worker.posted[2];
    expect(audio.transfer).toHaveLength(1);
    expect(audio.transfer?.[0]).toBe(
      audio.message.type === "audio" ? audio.message.pcm.buffer : undefined
    );

    worker.emitMessage({ type: "started" });
    await startPromise;
    worker.emitMessage({ type: "stopped" });
    await finishPromise;
    engine.dispose();
  });

  it("fails with unsupported when Worker constructor throws", async () => {
    MockWorker.throwOnConstruct = true;
    const onError = vi.fn();
    const engine = new TinyAsrEngine({
      assetsBaseUrl: "https://example.test/",
      onError,
    });

    await expect(engine.init()).rejects.toMatchObject({
      name: "AsrError",
      code: "unsupported",
    });
    expect(onError).toHaveBeenCalledWith(
      expect.objectContaining({
        code: "unsupported",
        message:
          "Браузер не поддерживает Web Workers, необходимые для распознавания речи.",
      })
    );
    await expect(engine.init()).rejects.toMatchObject({
      code: "unsupported",
    });
    await expect(engine.start("ru")).rejects.toMatchObject({
      code: "unsupported",
    });
    await expect(engine.finish()).rejects.toMatchObject({
      code: "unsupported",
    });
    expect(() => engine.push(new Float32Array([1]))).not.toThrow();
    expect(MockWorker.instances).toHaveLength(0);
  });

  it("translates worker error events with and without a message", async () => {
    const onError = vi.fn();
    const engine = new TinyAsrEngine({ onError });
    const initPromise = engine.init();
    const preventDefault = vi.fn();
    lastWorker().emit("error", { message: "boom", preventDefault });

    expect(preventDefault).toHaveBeenCalled();
    await expect(initPromise).rejects.toMatchObject({
      code: "worker",
      message: "Не удалось запустить модуль распознавания речи: boom",
    });
    expect(onError).toHaveBeenCalledTimes(1);
    engine.dispose();

    const silentError = vi.fn();
    const second = new TinyAsrEngine({ onError: silentError });
    const secondInit = second.init();
    lastWorker().emit("error", { message: "", preventDefault: vi.fn() });
    await expect(secondInit).rejects.toMatchObject({
      code: "worker",
      message: "Не удалось запустить модуль распознавания речи.",
    });
    expect(silentError).toHaveBeenCalledTimes(1);
    second.dispose();
  });

  it("rejects init, queued outbox and pending waiters on worker messageerror", async () => {
    const onError = vi.fn();
    const engine = new TinyAsrEngine({ onError });
    const initPromise = engine.init();
    const startPromise = engine.start("ru");
    const finishPromise = engine.finish();

    lastWorker().emit("messageerror", {});
    await expect(initPromise).rejects.toMatchObject({
      code: "worker",
      message: "Не удалось передать данные в модуль распознавания речи.",
    });
    await expect(startPromise).rejects.toMatchObject({ code: "worker" });
    await expect(finishPromise).rejects.toMatchObject({ code: "worker" });
    expect(onError).toHaveBeenCalledWith(
      expect.objectContaining({
        message: "Не удалось передать данные в модуль распознавания речи.",
      })
    );
    expect(messageTypes(lastWorker())).toEqual(["init"]);
    engine.dispose();
  });

  it("rejects init and clears outbox on worker error message before ready", async () => {
    const onError = vi.fn();
    const engine = new TinyAsrEngine({ onError });
    const initPromise = engine.init();
    const startPromise = engine.start("ru");

    lastWorker().emitMessage({
      type: "error",
      code: "model",
      message: "Модель не загрузилась",
    });

    await expect(initPromise).rejects.toMatchObject({
      code: "model",
      message: "Модель не загрузилась",
    });
    await expect(startPromise).rejects.toMatchObject({ code: "model" });
    expect(onError).toHaveBeenCalledWith(
      expect.objectContaining({
        code: "model",
        message: "Модель не загрузилась",
      })
    );
    expect(messageTypes(lastWorker())).toEqual(["init"]);
    engine.push(new Float32Array([1]));
    expect(messageTypes(lastWorker())).toEqual(["init"]);
    await expect(engine.finish()).rejects.toMatchObject({ code: "model" });
    engine.dispose();
  });

  it("rejects pending start and finish waiters on error after ready", async () => {
    const onError = vi.fn();
    const engine = new TinyAsrEngine({ onError });
    const initPromise = engine.init();
    const worker = lastWorker();
    worker.emitMessage({ type: "ready" });
    await initPromise;

    const startPromise = engine.start("ru");
    const finishPromise = engine.finish();
    worker.emitMessage({
      type: "error",
      code: "session",
      message: "Сессия упала",
    });

    await expect(startPromise).rejects.toMatchObject({
      code: "session",
      message: "Сессия упала",
    });
    await expect(finishPromise).rejects.toMatchObject({
      code: "session",
      message: "Сессия упала",
    });
    expect(onError).toHaveBeenCalledWith(
      expect.objectContaining({ code: "session", message: "Сессия упала" })
    );
    engine.dispose();
  });

  it("rejects waiters that are not present without throwing", async () => {
    const engine = new TinyAsrEngine();
    const initPromise = engine.init();
    const worker = lastWorker();
    worker.emitMessage({ type: "ready" });
    await initPromise;

    worker.emitMessage({ type: "started" });
    worker.emitMessage({ type: "stopped" });
    worker.emitMessage({ type: "events", events: [] });
    expect(worker.terminated).toBe(0);
    engine.dispose();
  });

  it("terminates worker, removes listeners and rejects pending work on dispose", async () => {
    const onError = vi.fn();
    const engine = new TinyAsrEngine({ onError });
    const initPromise = engine.init();
    const startPromise = engine.start("ru");
    const finishPromise = engine.finish();
    const worker = lastWorker();
    const messageListener = [...(worker.listeners.get("message") ?? [])][0];
    const errorListener = [...(worker.listeners.get("error") ?? [])][0];

    engine.dispose();
    engine.dispose();

    await expect(initPromise).rejects.toMatchObject({
      code: "disposed",
      message: "Распознавание речи остановлено.",
    });
    await expect(startPromise).rejects.toMatchObject({ code: "disposed" });
    await expect(finishPromise).rejects.toMatchObject({ code: "disposed" });
    expect(worker.terminated).toBe(1);
    expect(worker.listeners.get("message")?.size ?? 0).toBe(0);
    expect(worker.listeners.get("error")?.size ?? 0).toBe(0);
    expect(worker.listeners.get("messageerror")?.size ?? 0).toBe(0);

    messageListener?.({ data: { type: "ready" } });
    errorListener?.({
      message: "late error",
      preventDefault: vi.fn(),
    });
    expect(onError).not.toHaveBeenCalled();
    expect(messageTypes(worker)).toEqual(["init"]);
  });

  it("stops flushing outbox if disposed during a queued postMessage", async () => {
    const engine = new TinyAsrEngine({
      assetsBaseUrl: "https://example.test/",
    });
    const initPromise = engine.init();
    const startPromise = engine.start("ru");
    engine.push(new Float32Array([1, 2]));
    const finishPromise = engine.finish();
    const worker = lastWorker();
    worker.onPostMessage = message => {
      if (message.type === "audio") engine.dispose();
    };

    worker.emitMessage({ type: "ready" });
    await expect(initPromise).resolves.toBeUndefined();
    await expect(startPromise).rejects.toMatchObject({ code: "disposed" });
    await expect(finishPromise).rejects.toMatchObject({ code: "disposed" });
    expect(messageTypes(worker)).toEqual(["init", "start", "audio"]);
  });
});
