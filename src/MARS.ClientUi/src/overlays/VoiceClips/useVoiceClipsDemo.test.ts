/* eslint-disable unicorn/consistent-function-scoping -- моки создаются рядом с vi.mock */
import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AsrError } from "@/shared/asr/types";

interface MockEngine {
  options: {
    onEvent?: (event: unknown) => void;
    onError?: (error: AsrError) => void;
    onProgress?: (progress: {
      phase: "wasm" | "vad" | "model";
      loadedBytes: number;
      totalBytes: number | undefined;
    }) => void;
  };
  init: ReturnType<typeof vi.fn>;
  start: ReturnType<typeof vi.fn>;
  push: ReturnType<typeof vi.fn>;
  finish: ReturnType<typeof vi.fn>;
  dispose: ReturnType<typeof vi.fn>;
}

interface MockMicrophone {
  stop: ReturnType<typeof vi.fn>;
  onChunk: ((chunk: Float32Array) => void) | undefined;
}

const asrMocks = vi.hoisted(() => ({
  engines: [] as MockEngine[],
  microphones: [] as MockMicrophone[],
  initImpl: (): Promise<void> => Promise.resolve(),
  startImpl: (): Promise<void> => Promise.resolve(),
  finishImpl: (): Promise<void> => Promise.resolve(),
  disposeImpl: (): void => {},
  openMicrophone: vi.fn(),
}));

vi.mock("@/shared/asr", () => {
  class TinyAsrEngine {
    options: MockEngine["options"];
    init = vi.fn(() => asrMocks.initImpl());
    start = vi.fn(() => asrMocks.startImpl());
    push = vi.fn();
    finish = vi.fn(() => asrMocks.finishImpl());
    dispose = vi.fn(() => asrMocks.disposeImpl());

    constructor(options: MockEngine["options"]) {
      this.options = options;
      asrMocks.engines.push(this);
    }
  }

  return {
    TinyAsrEngine,
    openMicrophone: asrMocks.openMicrophone,
  };
});

import { useVoiceClipsDemo } from "./useVoiceClipsDemo";

const asrError = (
  message: string,
  code: AsrError["code"] = "worker"
): AsrError => new AsrError(code, message);

const flush = async (): Promise<void> => {
  for (let index = 0; index < 6; index += 1) await Promise.resolve();
};

interface Deferred<T = void> {
  promise: Promise<T>;
  resolve: (value: T | PromiseLike<T>) => void;
  reject: (reason?: unknown) => void;
}

function deferred<T = void>(): Deferred<T> {
  const { promise, resolve, reject } = Promise.withResolvers<T>();
  return { promise, resolve, reject };
}

const installMediaDevices = (): void => {
  Object.defineProperty(navigator, "mediaDevices", {
    configurable: true,
    value: {
      getUserMedia: vi.fn(),
      enumerateDevices: vi.fn(),
    },
  });
};

describe("useVoiceClipsDemo", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    asrMocks.engines.length = 0;
    asrMocks.microphones.length = 0;
    asrMocks.initImpl = () => Promise.resolve();
    asrMocks.startImpl = () => Promise.resolve();
    asrMocks.finishImpl = () => Promise.resolve();
    asrMocks.disposeImpl = () => {};
    asrMocks.openMicrophone.mockImplementation(
      async (
        deviceId: string | undefined,
        onChunk: (chunk: Float32Array) => void
      ) => {
        const stop = vi.fn();
        asrMocks.microphones.push({ stop, onChunk });
        return {
          stream: {} as MediaStream,
          deviceId,
          stop,
          cleanup: stop,
        };
      }
    );
    installMediaDevices();
  });

  afterEach(() => {
    Reflect.deleteProperty(navigator, "mediaDevices");
  });

  it("начинает запись, обновляет транскрипт и останавливается", async () => {
    const { result } = renderHook(() => useVoiceClipsDemo());

    expect(result.current.language).toBe("ru");
    expect(result.current.phase).toBe("idle");
    expect(result.current.statusText).toBe("Готово к записи.");
    expect(result.current.transcript).toEqual({
      committed: [],
      replaced: [],
      open: [],
      tail: [],
    });
    expect(result.current.error).toBeUndefined();
    expect(result.current.mediaDevicesAvailable).toBe(true);

    await act(async () => {
      await result.current.start();
      await flush();
    });

    expect(asrMocks.engines).toHaveLength(1);
    const engine = asrMocks.engines[0];
    const microphone = asrMocks.microphones[0];
    expect(engine?.init).toHaveBeenCalledTimes(1);
    expect(engine?.start).toHaveBeenCalledWith("ru");
    expect(asrMocks.openMicrophone).toHaveBeenCalledWith(
      undefined,
      expect.any(Function)
    );
    expect(result.current.phase).toBe("recording");
    expect(result.current.statusText).toBe("Идёт запись…");

    await act(async () => {
      engine?.options.onProgress?.({
        phase: "model",
        loadedBytes: 5,
        totalBytes: 10,
      });
    });
    expect(result.current.loadProgress).toEqual({
      phase: "model",
      loadedBytes: 5,
      totalBytes: 10,
    });

    await act(async () => {
      engine?.options.onEvent?.({
        type: "commit",
        words: [{ text: "привет", start: 0, end: 0 }],
      });
      engine?.options.onEvent?.({
        type: "partial",
        open: [{ text: "мир", start: 0, end: 0 }],
        tail: [{ text: "!", start: 0, end: 0 }],
      });
    });
    expect(result.current.transcript.committed.map(word => word.text)).toEqual([
      "привет",
    ]);
    expect(result.current.transcript.open.map(word => word.text)).toEqual([
      "мир",
    ]);
    expect(result.current.transcript.tail.map(word => word.text)).toEqual([
      "!",
    ]);

    const chunk = new Float32Array([1, 2]);
    await act(async () => {
      microphone?.onChunk?.(chunk);
    });
    expect(engine?.push).toHaveBeenCalledWith(chunk);

    await act(async () => {
      result.current.stop();
    });
    expect(result.current.phase).toBe("idle");
    expect(result.current.statusText).toBe("Запись остановлена.");
    expect(result.current.loadProgress).toBeUndefined();
    expect(result.current.error).toBeUndefined();
    expect(microphone?.stop).toHaveBeenCalledTimes(1);
    expect(engine?.finish).toHaveBeenCalledTimes(1);
    expect(engine?.dispose).toHaveBeenCalledTimes(1);

    await act(async () => {
      engine?.options.onEvent?.({ type: "reset" });
      engine?.options.onProgress?.({
        phase: "vad",
        loadedBytes: 1,
        totalBytes: 2,
      });
      engine?.options.onError?.(asrError("поздняя ошибка"));
      microphone?.onChunk?.(new Float32Array([3]));
      result.current.stop();
    });
    expect(engine?.push).toHaveBeenCalledTimes(1);
    expect(engine?.dispose).toHaveBeenCalledTimes(1);
    expect(result.current.error).toBeUndefined();
    expect(result.current.loadProgress).toBeUndefined();
    expect(result.current.transcript.committed.map(word => word.text)).toEqual([
      "привет",
    ]);
  });

  it("переключает язык до старта и запускает движок с новым языком", async () => {
    const { result } = renderHook(() => useVoiceClipsDemo());

    await act(async () => {
      result.current.setLanguage("en");
    });
    expect(result.current.language).toBe("en");
    expect(asrMocks.engines).toHaveLength(0);

    await act(async () => {
      result.current.setLanguage("en");
    });
    expect(result.current.language).toBe("en");

    await act(async () => {
      await result.current.start();
      await flush();
    });
    expect(asrMocks.engines[0]?.start).toHaveBeenCalledWith("en");
  });

  it("игнорирует смену языка после размонтирования", async () => {
    const { result, unmount } = renderHook(() => useVoiceClipsDemo());
    await act(async () => {
      await result.current.start();
      await flush();
    });
    const setLanguageAfterUnmount = result.current.setLanguage;
    const engine = asrMocks.engines[0];
    unmount();

    act(() => {
      setLanguageAfterUnmount("en");
    });
    expect(asrMocks.engines).toHaveLength(1);
    expect(asrMocks.openMicrophone).toHaveBeenCalledTimes(1);
    expect(engine?.dispose).toHaveBeenCalledTimes(1);
  });

  it("перезапускает активную запись при смене языка", async () => {
    const { result } = renderHook(() => useVoiceClipsDemo());

    await act(async () => {
      await result.current.start();
      await flush();
    });
    const firstEngine = asrMocks.engines[0];
    const firstMicrophone = asrMocks.microphones[0];

    await act(async () => {
      firstEngine?.options.onEvent?.({
        type: "commit",
        words: [{ text: "старое", start: 0, end: 0 }],
      });
      result.current.setLanguage("en");
      await flush();
    });

    expect(result.current.language).toBe("en");
    expect(asrMocks.engines).toHaveLength(2);
    const secondEngine = asrMocks.engines[1];
    expect(firstMicrophone?.stop).toHaveBeenCalledTimes(1);
    expect(firstEngine?.dispose).toHaveBeenCalledTimes(1);
    expect(secondEngine?.start).toHaveBeenCalledWith("en");
    expect(result.current.phase).toBe("recording");
    expect(result.current.statusText).toBe("Идёт запись…");

    await act(async () => {
      firstEngine?.options.onEvent?.({
        type: "commit",
        words: [{ text: "позднее", start: 0, end: 0 }],
      });
      secondEngine?.options.onEvent?.({
        type: "commit",
        words: [{ text: "new", start: 0, end: 0 }],
      });
    });
    expect(result.current.transcript.committed.map(word => word.text)).toEqual([
      "new",
    ]);
  });

  it("перезапускает загрузку при смене языка во время загрузки модели", async () => {
    const firstInit = deferred();
    let initCalls = 0;
    asrMocks.initImpl = () => {
      initCalls += 1;
      return initCalls === 1 ? firstInit.promise : Promise.resolve();
    };
    const { result } = renderHook(() => useVoiceClipsDemo());

    await act(async () => {
      void result.current.start();
      await flush();
    });
    expect(result.current.phase).toBe("loading");
    expect(asrMocks.engines).toHaveLength(1);

    await act(async () => {
      result.current.setLanguage("en");
      await flush();
    });
    expect(result.current.phase).toBe("recording");
    expect(asrMocks.engines).toHaveLength(2);
    expect(asrMocks.engines[1]?.start).toHaveBeenCalledWith("en");

    await act(async () => {
      firstInit.resolve();
      await flush();
    });
    expect(asrMocks.engines[0]?.start).not.toHaveBeenCalled();
    expect(asrMocks.openMicrophone).toHaveBeenCalledTimes(1);
    expect(result.current.phase).toBe("recording");
  });

  it("останавливает запуск до открытия микрофона после start", async () => {
    const pendingStart = deferred();
    asrMocks.startImpl = () => pendingStart.promise;
    const { result } = renderHook(() => useVoiceClipsDemo());

    await act(async () => {
      void result.current.start();
      await flush();
    });
    const engine = asrMocks.engines[0];
    expect(result.current.phase).toBe("loading");

    await act(async () => {
      result.current.stop();
      await flush();
    });
    expect(result.current.phase).toBe("idle");
    expect(result.current.statusText).toBe("Запись остановлена.");

    await act(async () => {
      pendingStart.resolve();
      await flush();
    });
    expect(asrMocks.openMicrophone).not.toHaveBeenCalled();
    expect(engine?.dispose).toHaveBeenCalledTimes(1);
    expect(result.current.phase).toBe("idle");
  });

  it("останавливает микрофон, открытый после отмены запуска", async () => {
    const pendingMicrophone = deferred<{
      stream: MediaStream;
      deviceId: string | undefined;
      stop: ReturnType<typeof vi.fn>;
      cleanup: ReturnType<typeof vi.fn>;
    }>();
    const stop = vi.fn();
    asrMocks.openMicrophone.mockImplementation(() => pendingMicrophone.promise);
    const { result } = renderHook(() => useVoiceClipsDemo());

    await act(async () => {
      void result.current.start();
      await flush();
    });
    expect(result.current.phase).toBe("loading");

    await act(async () => {
      result.current.stop();
      await flush();
    });

    await act(async () => {
      pendingMicrophone.resolve({
        stream: {} as MediaStream,
        deviceId: undefined,
        stop,
        cleanup: stop,
      });
      await flush();
    });
    expect(stop).toHaveBeenCalledTimes(1);
    expect(result.current.phase).toBe("idle");
    expect(result.current.statusText).toBe("Запись остановлена.");
  });

  it("показывает ошибку открытия микрофона и запасное сообщение", async () => {
    asrMocks.openMicrophone.mockRejectedValueOnce(
      asrError("Нет доступа к микрофону.", "permission")
    );
    const first = renderHook(() => useVoiceClipsDemo());
    await act(async () => {
      await first.result.current.start();
      await flush();
    });
    expect(first.result.current.error).toBe("Нет доступа к микрофону.");
    expect(first.result.current.statusText).toBe(
      "Ошибка запуска распознавания."
    );
    expect(first.result.current.phase).toBe("idle");
    expect(asrMocks.engines[0]?.dispose).toHaveBeenCalledTimes(1);
    first.unmount();

    const emptyMessageError = new Error("fallback");
    emptyMessageError.message = "";
    asrMocks.openMicrophone.mockRejectedValueOnce(emptyMessageError);
    const second = renderHook(() => useVoiceClipsDemo());
    await act(async () => {
      await second.result.current.start();
      await flush();
    });
    expect(second.result.current.error).toBe(
      "Не удалось начать запись с микрофона."
    );
    second.unmount();

    asrMocks.openMicrophone.mockRejectedValueOnce("boom");
    const third = renderHook(() => useVoiceClipsDemo());
    await act(async () => {
      await third.result.current.start();
      await flush();
    });
    expect(third.result.current.error).toBe(
      "Не удалось начать запись с микрофона."
    );
    third.unmount();
  });

  it("игнорирует ошибку запуска после остановки", async () => {
    const pendingInit = deferred();
    asrMocks.initImpl = () => pendingInit.promise;
    const { result } = renderHook(() => useVoiceClipsDemo());

    await act(async () => {
      void result.current.start();
      await flush();
    });
    await act(async () => {
      result.current.stop();
      await flush();
    });
    await act(async () => {
      pendingInit.reject(asrError("поздний сбой"));
      await flush();
    });
    expect(result.current.error).toBeUndefined();
    expect(result.current.statusText).toBe("Запись остановлена.");
  });

  it("показывает ошибку движка и освобождает ресурсы", async () => {
    const { result } = renderHook(() => useVoiceClipsDemo());

    await act(async () => {
      await result.current.start();
      await flush();
    });
    const engine = asrMocks.engines[0];
    const microphone = asrMocks.microphones[0];

    await act(async () => {
      engine?.options.onError?.(
        asrError("Не удалось загрузить модель.", "model")
      );
    });
    expect(result.current.error).toBe("Не удалось загрузить модель.");
    expect(result.current.statusText).toBe("Ошибка распознавания.");
    expect(result.current.phase).toBe("idle");
    expect(microphone?.stop).toHaveBeenCalledTimes(1);
    expect(engine?.finish).toHaveBeenCalledTimes(1);
    expect(engine?.dispose).toHaveBeenCalledTimes(1);

    await act(async () => {
      engine?.options.onError?.(asrError("ещё одна ошибка"));
    });
    expect(result.current.error).toBe("Не удалось загрузить модель.");
    expect(engine?.dispose).toHaveBeenCalledTimes(1);
  });

  it("не запускает запись без mediaDevices", async () => {
    Reflect.deleteProperty(navigator, "mediaDevices");
    const { result, unmount } = renderHook(() => useVoiceClipsDemo());

    expect(result.current.mediaDevicesAvailable).toBe(false);
    await act(async () => {
      await result.current.start();
      await flush();
    });
    expect(result.current.phase).toBe("idle");
    expect(result.current.statusText).toBe("Микрофон недоступен.");
    expect(result.current.error).toContain("Микрофон недоступен");
    expect(asrMocks.engines).toHaveLength(0);

    unmount();
    await act(async () => {
      await result.current.start();
      result.current.stop();
    });
    expect(asrMocks.engines).toHaveLength(0);
  });

  it("очищает ресурсы при размонтировании и игнорирует поздние события", async () => {
    const { result, unmount } = renderHook(() => useVoiceClipsDemo());

    await act(async () => {
      await result.current.start();
      await flush();
    });
    const engine = asrMocks.engines[0];
    const microphone = asrMocks.microphones[0];

    unmount();
    expect(microphone?.stop).toHaveBeenCalledTimes(1);
    expect(engine?.finish).toHaveBeenCalledTimes(1);
    expect(engine?.dispose).toHaveBeenCalledTimes(1);

    await act(async () => {
      engine?.options.onEvent?.({
        type: "commit",
        words: [{ text: "поздно", start: 0, end: 0 }],
      });
      engine?.options.onError?.(asrError("поздно"));
      engine?.options.onProgress?.({
        phase: "wasm",
        loadedBytes: 1,
        totalBytes: 2,
      });
      microphone?.onChunk?.(new Float32Array([4]));
    });
    expect(engine?.push).not.toHaveBeenCalled();
  });

  it("не открывает микрофон при размонтировании во время загрузки", async () => {
    const pendingInit = deferred();
    asrMocks.initImpl = () => pendingInit.promise;
    const { result, unmount } = renderHook(() => useVoiceClipsDemo());

    await act(async () => {
      void result.current.start();
      await flush();
    });
    unmount();
    await act(async () => {
      pendingInit.resolve();
      await flush();
    });
    expect(asrMocks.openMicrophone).not.toHaveBeenCalled();
  });

  it("переживает ошибки очистки микрофона и движка", async () => {
    asrMocks.openMicrophone.mockImplementationOnce(async () => {
      const stop = vi.fn(() => {
        throw new Error("микрофон уже закрыт");
      });
      asrMocks.microphones.push({ stop, onChunk: undefined });
      return {
        stream: {} as MediaStream,
        deviceId: undefined,
        stop,
        cleanup: stop,
      };
    });
    asrMocks.finishImpl = () => {
      throw new Error("движок уже остановлен");
    };
    asrMocks.disposeImpl = () => {
      throw new Error("движок уже освобождён");
    };
    const { result } = renderHook(() => useVoiceClipsDemo());

    await act(async () => {
      await result.current.start();
      await flush();
    });
    expect(result.current.phase).toBe("recording");

    await act(async () => {
      result.current.stop();
    });
    expect(result.current.phase).toBe("idle");
    expect(result.current.statusText).toBe("Запись остановлена.");

    asrMocks.finishImpl = () =>
      Promise.reject(new Error("движок не ответил на остановку"));
    asrMocks.disposeImpl = () => {};
    const second = renderHook(() => useVoiceClipsDemo());
    await act(async () => {
      await second.result.current.start();
      await flush();
    });
    await act(async () => {
      second.result.current.stop();
      await flush();
    });
    expect(second.result.current.phase).toBe("idle");
    expect(asrMocks.engines[1]?.finish).toHaveBeenCalledTimes(1);
  });
});
