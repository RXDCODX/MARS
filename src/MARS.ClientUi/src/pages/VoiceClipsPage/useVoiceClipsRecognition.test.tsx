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
  decodeAudioFile: vi.fn(),
  listMicrophones: vi.fn(),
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
    ASR_CHUNK_SAMPLES: 640,
    TinyAsrEngine,
    decodeAudioFile: asrMocks.decodeAudioFile,
    listMicrophones: asrMocks.listMicrophones,
    openMicrophone: asrMocks.openMicrophone,
  };
});

import {
  type RecognitionSettings,
  useVoiceClipsRecognition,
} from "./useVoiceClipsRecognition";

const defaultSettings: RecognitionSettings = {
  language: "ru",
  phrases: ["привет мир"],
  sensitivity: 70,
};

const asrError = (
  message: string,
  code: AsrError["code"] = "worker"
): AsrError => new AsrError(code, message);

const flush = async (): Promise<void> => {
  for (let index = 0; index < 6; index += 1) await Promise.resolve();
};

const renderRecognition = (settings: RecognitionSettings = defaultSettings) => {
  const onAutoTrigger = vi.fn();
  const hook = renderHook(
    ({ currentSettings }: { currentSettings: RecognitionSettings }) =>
      useVoiceClipsRecognition({
        settings: currentSettings,
        onAutoTrigger,
      }),
    { initialProps: { currentSettings: settings } }
  );
  return { ...hook, onAutoTrigger };
};

describe("useVoiceClipsRecognition", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    localStorage.clear();
    asrMocks.engines.length = 0;
    asrMocks.microphones.length = 0;
    asrMocks.initImpl = () => Promise.resolve();
    asrMocks.startImpl = () => Promise.resolve();
    asrMocks.finishImpl = () => Promise.resolve();
    asrMocks.disposeImpl = () => {};
    asrMocks.decodeAudioFile.mockResolvedValue(new Float32Array(640));
    asrMocks.listMicrophones.mockResolvedValue([]);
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
    Object.defineProperty(navigator, "mediaDevices", {
      configurable: true,
      value: {
        getUserMedia: vi.fn(),
        enumerateDevices: vi.fn(),
      },
    });
  });

  afterEach(() => {
    vi.useRealTimers();
    localStorage.clear();
    Reflect.deleteProperty(navigator, "mediaDevices");
  });

  it("запускает прослушивание, отдаёт прогресс/события/чанки и останавливается", async () => {
    const { result, onAutoTrigger } = renderRecognition();

    await act(async () => {
      await result.current.startListening();
      await flush();
    });

    expect(asrMocks.engines).toHaveLength(1);
    const engine = asrMocks.engines[0];
    const microphone = asrMocks.microphones[0];
    expect(result.current.statusText).toBe("Слушаю фразы…");
    expect(result.current.session).toEqual({
      kind: "listening",
      phase: "active",
    });

    await act(async () => {
      engine.options.onProgress?.({
        phase: "vad",
        loadedBytes: 2,
        totalBytes: 4,
      });
    });
    expect(result.current.loadProgress).toEqual({
      phase: "vad",
      loadedBytes: 2,
      totalBytes: 4,
    });

    await act(async () => {
      engine.options.onEvent?.({
        type: "commit",
        words: [
          { text: "привет", start: 0, end: 0 },
          { text: "мир", start: 0, end: 0 },
        ],
      });
    });
    expect(onAutoTrigger).toHaveBeenCalledWith("привет мир");
    expect(result.current.transcript.committed.map(word => word.text)).toEqual([
      "привет",
      "мир",
    ]);

    const chunk = new Float32Array([1, 2]);
    await act(async () => {
      microphone.onChunk?.(chunk);
    });
    expect(engine.push).toHaveBeenCalledWith(chunk);

    await act(async () => {
      result.current.stopSession();
    });
    expect(result.current.statusText).toBe("Прослушивание остановлено.");
    expect(result.current.session).toBeUndefined();
    expect(engine.dispose).toHaveBeenCalledTimes(1);
    expect(microphone.stop).toHaveBeenCalledTimes(1);

    await act(async () => {
      engine.options.onEvent?.({ type: "reset" });
      microphone.onChunk?.(new Float32Array([3]));
      engine.options.onProgress?.({
        phase: "model",
        loadedBytes: 9,
        totalBytes: 10,
      });
      engine.options.onError?.(asrError("поздняя ошибка"));
    });
    expect(engine.push).toHaveBeenCalledTimes(1);
    expect(result.current.error).toBeUndefined();
    expect(result.current.loadProgress).toBeUndefined();
    expect(result.current.transcript.committed.map(word => word.text)).toEqual([
      "привет",
      "мир",
    ]);
    expect(result.current.session).toBeUndefined();
  });

  it("не запускает прослушивание без фраз и без mediaDevices", async () => {
    const withoutPhrases = renderRecognition({
      ...defaultSettings,
      phrases: [" ".repeat(3)],
    });
    await act(async () => {
      await withoutPhrases.result.current.startListening();
    });
    expect(withoutPhrases.result.current.statusText).toBe(
      "Прослушивание не запущено."
    );
    expect(withoutPhrases.result.current.error).toContain("не задано ни одной");
    expect(withoutPhrases.result.current.session).toBeUndefined();
    expect(asrMocks.engines).toHaveLength(0);
    withoutPhrases.unmount();

    Reflect.deleteProperty(navigator, "mediaDevices");
    const withoutDevices = renderRecognition();
    await act(async () => {
      await withoutDevices.result.current.startRecording();
    });
    expect(withoutDevices.result.current.statusText).toBe(
      "Микрофон недоступен."
    );
    expect(withoutDevices.result.current.error).toContain(
      "Микрофон недоступен"
    );
    expect(withoutDevices.result.current.session).toBeUndefined();
    expect(asrMocks.engines).toHaveLength(0);
  });

  it("показывает сообщение Error и запасное сообщение при сбое запуска", async () => {
    const { result } = renderRecognition();
    asrMocks.initImpl = () => Promise.reject(new Error("boom"));

    await act(async () => {
      await result.current.startListening();
    });
    expect(result.current.error).toBe("boom");
    expect(result.current.statusText).toBe("Ошибка запуска распознавания.");
    expect(result.current.session).toBeUndefined();
    expect(asrMocks.engines[0].dispose).toHaveBeenCalledTimes(1);

    asrMocks.initImpl = () => Promise.reject("oops");
    await act(async () => {
      await result.current.startRecording();
    });
    expect(result.current.error).toBe("Не удалось начать запись с микрофона.");
    expect(result.current.statusText).toBe("Ошибка запуска распознавания.");
    expect(result.current.session).toBeUndefined();
    expect(asrMocks.engines[1].dispose).toHaveBeenCalledTimes(1);
  });

  it("обрабатывает ошибку движка во время активной сессии", async () => {
    const { result, onAutoTrigger } = renderRecognition();
    await act(async () => {
      await result.current.startListening();
      await flush();
    });
    const engine = asrMocks.engines[0];
    const microphone = asrMocks.microphones[0];

    await act(async () => {
      engine.options.onError?.(asrError("Сбой движка"));
    });

    expect(result.current.error).toBe("Сбой движка");
    expect(result.current.statusText).toBe("Ошибка распознавания.");
    expect(result.current.session).toBeUndefined();
    expect(result.current.loadProgress).toBeUndefined();
    expect(result.current.fileProgress).toBeUndefined();
    expect(engine.dispose).toHaveBeenCalledTimes(1);
    expect(microphone.stop).toHaveBeenCalledTimes(1);

    await act(async () => {
      engine.options.onEvent?.({
        type: "commit",
        words: [
          { text: "привет", start: 0, end: 0 },
          { text: "мир", start: 0, end: 0 },
        ],
      });
    });
    expect(onAutoTrigger).not.toHaveBeenCalled();
  });

  it("останавливает микрофон, открытый после отмены сессии", async () => {
    const pending = Promise.withResolvers<{
      stream: MediaStream;
      deviceId: string | undefined;
      stop: ReturnType<typeof vi.fn>;
      cleanup: ReturnType<typeof vi.fn>;
    }>();
    asrMocks.openMicrophone.mockReturnValueOnce(pending.promise);
    const { result } = renderRecognition();

    let startPromise: Promise<void> | undefined;
    await act(async () => {
      startPromise = result.current.startListening();
      await flush();
    });
    expect(result.current.session).toEqual({
      kind: "listening",
      phase: "loading",
    });

    const stop = vi.fn();
    await act(async () => {
      result.current.stopSession();
      pending.resolve({
        stream: {} as MediaStream,
        deviceId: undefined,
        stop,
        cleanup: stop,
      });
      await startPromise;
    });

    expect(stop).toHaveBeenCalledTimes(1);
    expect(result.current.session).toBeUndefined();
    expect(asrMocks.engines[0].push).not.toHaveBeenCalled();
  });

  it("обрабатывает файл, очищает таймер выдачи при остановке и статус file", async () => {
    vi.useFakeTimers();
    const { result } = renderRecognition();
    asrMocks.decodeAudioFile.mockResolvedValueOnce(new Float32Array(32_000));

    let filePromise: Promise<void> | undefined;
    await act(async () => {
      filePromise = result.current.processFile(new File(["a"], "a.wav"));
      await flush();
    });

    expect(asrMocks.engines).toHaveLength(1);
    const engine = asrMocks.engines[0];
    expect(engine.push).toHaveBeenCalledTimes(1);
    expect(result.current.session).toEqual({
      kind: "file",
      phase: "processing",
    });
    expect(result.current.fileProgress).toBe(50);
    expect(result.current.statusText).toBe("Обработка файла…");
    expect(vi.getTimerCount()).toBe(1);

    await act(async () => {
      result.current.stopSession();
      await filePromise;
    });

    expect(vi.getTimerCount()).toBe(0);
    expect(result.current.statusText).toBe("Обработка файла остановлена.");
    expect(result.current.session).toBeUndefined();
    expect(result.current.fileProgress).toBeUndefined();
    expect(engine.dispose).toHaveBeenCalledTimes(1);
  });

  it("отдаёт прогресс/ошибку движка при обработке файла", async () => {
    const init = Promise.withResolvers<void>();
    asrMocks.initImpl = () => init.promise;
    const { result } = renderRecognition();

    let filePromise: Promise<void> | undefined;
    await act(async () => {
      filePromise = result.current.processFile(new File(["a"], "a.wav"));
      await flush();
    });
    const engine = asrMocks.engines[0];

    await act(async () => {
      engine.options.onProgress?.({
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
      engine.options.onError?.(asrError("файл сломан"));
    });
    expect(result.current.error).toBe("файл сломан");
    expect(result.current.statusText).toBe("Ошибка распознавания.");
    expect(result.current.session).toBeUndefined();
    expect(engine.dispose).toHaveBeenCalledTimes(1);

    await act(async () => {
      init.resolve();
      await filePromise;
    });
    expect(engine.start).not.toHaveBeenCalled();
  });

  it("освобождает движок при ошибке обработки файла и переживает ошибку dispose", async () => {
    const { result } = renderRecognition();
    asrMocks.initImpl = () =>
      Promise.reject(new Error("модель не загрузилась"));
    asrMocks.disposeImpl = () => {
      throw new Error("dispose failure");
    };

    await act(async () => {
      await result.current.processFile(new File(["a"], "a.wav"));
    });

    expect(asrMocks.engines).toHaveLength(1);
    expect(asrMocks.engines[0].dispose).toHaveBeenCalledTimes(1);
    expect(result.current.error).toBe("модель не загрузилась");
    expect(result.current.statusText).toBe("Ошибка обработки файла.");
    expect(result.current.session).toBeUndefined();
    expect(result.current.fileProgress).toBeUndefined();
  });

  it("обрабатывает ранние выходы без сессии, в recording и после размонтирования", async () => {
    const first = renderRecognition();
    await act(async () => {
      first.result.current.changeMode("listen");
      first.result.current.stopSession();
    });
    expect(first.result.current.mode).toBe("listen");

    await act(async () => {
      await first.result.current.startListening();
      await flush();
    });
    const engine = asrMocks.engines[0];
    await act(async () => {
      first.result.current.stopSession();
      await first.result.current.startRecording();
      await flush();
    });
    const recordingEngine = asrMocks.engines[1];
    await act(async () => {
      recordingEngine.options.onEvent?.({
        type: "commit",
        words: [{ text: "привет", start: 0, end: 0 }],
      });
    });
    expect(engine.dispose).toHaveBeenCalled();
    expect(first.result.current.transcript.committed).toHaveLength(1);
    expect(first.onAutoTrigger).not.toHaveBeenCalled();

    const actions = {
      startListening: first.result.current.startListening,
      stopSession: first.result.current.stopSession,
      processFile: first.result.current.processFile,
    };
    first.unmount();
    await expect(actions.startListening()).resolves.toBeUndefined();
    expect(() => actions.stopSession()).not.toThrow();
    await expect(
      actions.processFile(new File(["a"], "a.wav"))
    ).resolves.toBeUndefined();
    expect(asrMocks.engines).toHaveLength(2);

    const listDevices =
      Promise.withResolvers<{ deviceId: string; label: string }[]>();
    asrMocks.listMicrophones.mockReturnValueOnce(listDevices.promise);
    const second = renderRecognition();
    await act(async () => {
      await second.result.current.startListening();
      await flush();
    });
    await vi.waitFor(() => expect(asrMocks.listMicrophones).toHaveBeenCalled());
    second.unmount();
    await act(async () => {
      listDevices.resolve([]);
      await flush();
    });
  });

  it("останавливает запуск, пока start ещё не завершился, и не показывает позднюю ошибку", async () => {
    const start = Promise.withResolvers<void>();
    asrMocks.startImpl = () => start.promise;
    const first = renderRecognition();

    let startPromise: Promise<void> | undefined;
    await act(async () => {
      startPromise = first.result.current.startListening();
      await flush();
    });
    await act(async () => {
      first.result.current.stopSession();
      start.resolve();
      await startPromise;
    });
    expect(asrMocks.openMicrophone).not.toHaveBeenCalled();
    expect(first.result.current.session).toBeUndefined();
    first.unmount();

    const init = Promise.withResolvers<void>();
    asrMocks.initImpl = () => init.promise;
    const second = renderRecognition();
    let failedStart: Promise<void> | undefined;
    await act(async () => {
      failedStart = second.result.current.startListening();
      await flush();
    });
    await act(async () => {
      second.result.current.stopSession();
      init.reject(new Error("late failure"));
      await failedStart;
    });
    expect(second.result.current.error).toBeUndefined();
    expect(second.result.current.statusText).toBe("Прослушивание остановлено.");
  });

  it("отменяет processFile на декодировании, старте, последнем yield, finish и в catch", async () => {
    const decode = Promise.withResolvers<Float32Array>();
    asrMocks.decodeAudioFile.mockReturnValueOnce(decode.promise);
    const first = renderRecognition();
    let filePromise: Promise<void> | undefined;
    await act(async () => {
      filePromise = first.result.current.processFile(new File(["a"], "a.wav"));
      await flush();
    });
    await act(async () => {
      first.result.current.stopSession();
      decode.resolve(new Float32Array(640));
      await filePromise;
    });
    expect(first.result.current.statusText).toBe(
      "Обработка файла остановлена."
    );
    expect(asrMocks.engines).toHaveLength(0);
    first.unmount();

    const start = Promise.withResolvers<void>();
    asrMocks.startImpl = () => start.promise;
    const second = renderRecognition();
    let startFile: Promise<void> | undefined;
    await act(async () => {
      startFile = second.result.current.processFile(new File(["a"], "a.wav"));
      await flush();
    });
    await act(async () => {
      second.result.current.stopSession();
      start.resolve();
      await startFile;
    });
    expect(second.result.current.statusText).toBe(
      "Обработка файла остановлена."
    );
    expect(asrMocks.engines[0].push).not.toHaveBeenCalled();
    second.unmount();

    vi.useFakeTimers();
    asrMocks.startImpl = () => Promise.resolve();
    const third = renderRecognition();
    asrMocks.decodeAudioFile.mockResolvedValueOnce(new Float32Array(16_000));
    let lastYieldFile: Promise<void> | undefined;
    await act(async () => {
      lastYieldFile = third.result.current.processFile(
        new File(["a"], "a.wav")
      );
      await flush();
    });
    expect(vi.getTimerCount()).toBe(1);
    await act(async () => {
      third.result.current.stopSession();
      await lastYieldFile;
    });
    expect(third.result.current.statusText).toBe(
      "Обработка файла остановлена."
    );
    expect(asrMocks.engines[1].finish).toHaveBeenCalled();
    third.unmount();
    vi.useRealTimers();

    const finish = Promise.withResolvers<void>();
    asrMocks.finishImpl = () => finish.promise;
    const fourth = renderRecognition();
    asrMocks.decodeAudioFile.mockResolvedValueOnce(new Float32Array(640));
    let finishFile: Promise<void> | undefined;
    await act(async () => {
      finishFile = fourth.result.current.processFile(new File(["a"], "a.wav"));
      await flush();
    });
    await vi.waitFor(() =>
      expect(asrMocks.engines[2].finish).toHaveBeenCalled()
    );
    await act(async () => {
      fourth.result.current.stopSession();
      finish.resolve();
      await finishFile;
    });
    expect(fourth.result.current.statusText).toBe(
      "Обработка файла остановлена."
    );
    fourth.unmount();

    const failedStart = Promise.withResolvers<void>();
    asrMocks.startImpl = () => failedStart.promise;
    const fifth = renderRecognition();
    let failedFile: Promise<void> | undefined;
    await act(async () => {
      failedFile = fifth.result.current.processFile(new File(["a"], "a.wav"));
      await flush();
    });
    await act(async () => {
      fifth.result.current.stopSession();
      failedStart.reject(new Error("start failed late"));
      await failedFile;
    });
    expect(fifth.result.current.error).toBeUndefined();
    expect(fifth.result.current.statusText).toBe(
      "Обработка файла остановлена."
    );
  });
});
