/* eslint-disable unicorn/no-null, unicorn/consistent-function-scoping -- DTO-поля и моки создаются рядом с vi.mock */
import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { VoiceActivationSettingsDto } from "@/shared/api/manual/voiceActivation";
import {
  type VoiceClipHistoryEntryDto,
  VoiceClipsApiError,
  type VoiceClipSettingsDto,
  type VoiceClipTriggerResponse,
} from "@/shared/api/manual/voiceClips";
import type { AsrError, AsrEvent, MicrophoneSession } from "@/shared/asr";

import { type OverlayLastTrigger } from "./voiceClipsOverlayUi";

interface MockEngine {
  options: {
    onEvent?: (event: AsrEvent) => void;
    onError?: (error: AsrError) => void;
  };
  init: ReturnType<typeof vi.fn>;
  start: ReturnType<typeof vi.fn>;
  push: ReturnType<typeof vi.fn>;
  finish: ReturnType<typeof vi.fn>;
  dispose: ReturnType<typeof vi.fn>;
}

interface MockMicrophone {
  deviceId: string | undefined;
  onChunk: ((chunk: Float32Array) => void) | undefined;
  stop: ReturnType<typeof vi.fn>;
}

const asrMocks = vi.hoisted(() => ({
  engines: [] as MockEngine[],
  microphones: [] as MockMicrophone[],
  initImpl: (): Promise<void> => Promise.resolve(),
  startImpl: (): Promise<void> => Promise.resolve(),
  finishImpl: (): Promise<void> => Promise.resolve(),
  disposeImpl: (): void => {},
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
    TinyAsrEngine,
    listMicrophones: asrMocks.listMicrophones,
    openMicrophone: asrMocks.openMicrophone,
  };
});

const apiMocks = vi.hoisted(() => ({
  getSettings: vi.fn(),
  trigger: vi.fn(),
}));

const activationMocks = vi.hoisted(() => ({
  getSettings: vi.fn(),
  postSpeechCommit: vi.fn(),
}));

vi.mock("@/shared/api/manual/voiceClips", async importOriginal => {
  const actual =
    await importOriginal<typeof import("@/shared/api/manual/voiceClips")>();

  class VoiceClipsApi {
    getSettings = apiMocks.getSettings;
    trigger = apiMocks.trigger;
  }

  return { ...actual, VoiceClipsApi };
});

vi.mock("@/shared/api/manual/voiceActivation", async importOriginal => {
  const actual =
    await importOriginal<
      typeof import("@/shared/api/manual/voiceActivation")
    >();

  class VoiceActivationApi {
    getSettings = activationMocks.getSettings;
    postSpeechCommit = activationMocks.postSpeechCommit;
  }

  return { ...actual, VoiceActivationApi };
});

import { useVoiceClipsOverlay } from "./useVoiceClipsOverlay";

const FIXED_NOW = Date.parse("2026-12-28T12:00:00.000Z");

function settings(
  overrides: Partial<VoiceClipSettingsDto> = {}
): VoiceClipSettingsDto {
  return {
    phrases: ["привет мир"],
    language: "ru",
    cooldownSeconds: 60,
    sensitivity: 70,
    lastAutoTriggeredAtUtc: null,
    cooldownRemainingSeconds: 0,
    notifyTwitchChat: true,
    notifyTelegram: false,
    twitchNotificationTemplate: "Клип: {clipUrl}",
    telegramNotificationTemplate: "Новый клип: {phrase}",
    ...overrides,
  };
}

function entry(
  overrides: Partial<VoiceClipHistoryEntryDto> = {}
): VoiceClipHistoryEntryDto {
  return {
    id: "entry-1",
    createdAtUtc: "2026-12-28T12:00:00.000Z",
    phrase: "привет мир",
    source: "auto",
    status: "ready",
    twitchClipId: "clip-1",
    editUrl: "https://twitch.tv/edit",
    clipUrl: "https://clips.twitch.tv/abc",
    error: null,
    ...overrides,
  };
}

function triggerResponse(
  entryOverrides: Partial<VoiceClipHistoryEntryDto> = {},
  cooldownRemainingSeconds = 0
): VoiceClipTriggerResponse {
  return { entry: entry(entryOverrides), cooldownRemainingSeconds };
}

const flush = async (): Promise<void> => {
  for (let index = 0; index < 16; index += 1) await Promise.resolve();
};

const settle = async (): Promise<void> => {
  await act(async () => {
    await flush();
  });
};

const installMediaDevices = (): void => {
  Object.defineProperty(navigator, "mediaDevices", {
    configurable: true,
    value: {
      getUserMedia: vi.fn(),
      enumerateDevices: vi.fn(),
    },
  });
};

const commitWords = (
  engine: MockEngine,
  words: string[],
  type: "commit" | "partial" | "replace" | "reset" = "commit"
): void => {
  if (type === "reset") {
    engine.options.onEvent?.({ type });
    return;
  }
  const asrWords = words.map((text, index) => ({
    text,
    start: index,
    end: index + 1,
  }));
  if (type === "partial") {
    engine.options.onEvent?.({ type: "partial", open: asrWords, tail: [] });
    return;
  }
  engine.options.onEvent?.({ type, words: asrWords });
};

describe("useVoiceClipsOverlay", () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(FIXED_NOW);
    vi.clearAllMocks();
    localStorage.clear();
    asrMocks.engines.length = 0;
    asrMocks.microphones.length = 0;
    asrMocks.initImpl = () => Promise.resolve();
    asrMocks.startImpl = () => Promise.resolve();
    asrMocks.finishImpl = () => Promise.resolve();
    asrMocks.disposeImpl = () => {};
    asrMocks.listMicrophones.mockResolvedValue([
      { deviceId: "mic-2", label: "USB Mic" },
    ]);
    asrMocks.openMicrophone.mockImplementation(
      async (
        deviceId: string | undefined,
        onChunk: (chunk: Float32Array) => void
      ) => {
        const stop = vi.fn();
        asrMocks.microphones.push({ deviceId, onChunk, stop });
        return {
          stream: {} as MediaStream,
          deviceId,
          stop,
          cleanup: stop,
        };
      }
    );
    apiMocks.getSettings.mockResolvedValue(settings());
    apiMocks.trigger.mockResolvedValue(triggerResponse());
    activationMocks.getSettings.mockResolvedValue({
      globalCooldownSeconds: 5,
      perAlertCooldownSeconds: 30,
      transcriptWindowWords: 20,
      isPaused: false,
    });
    activationMocks.postSpeechCommit.mockResolvedValue(undefined);
    installMediaDevices();
  });

  afterEach(() => {
    vi.useRealTimers();
    localStorage.clear();
    Reflect.deleteProperty(navigator, "mediaDevices");
  });

  it("загружает настройки, запускает ASR и очищает ресурсы при размонтировании", async () => {
    const { result, unmount } = renderHook(() =>
      useVoiceClipsOverlay({ debug: false })
    );

    expect(result.current.status).toEqual({
      kind: "loading-settings",
      text: "Загрузка настроек…",
    });

    await settle();

    expect(apiMocks.getSettings).toHaveBeenCalledTimes(1);
    const signal = (
      apiMocks.getSettings.mock.calls[0]![0] as { signal: AbortSignal }
    ).signal;
    expect(signal.aborted).toBe(false);
    expect(asrMocks.engines).toHaveLength(1);
    const engine = asrMocks.engines[0]!;
    expect(engine.init).toHaveBeenCalledTimes(1);
    expect(engine.start).toHaveBeenCalledWith("ru");
    expect(asrMocks.openMicrophone).toHaveBeenCalledWith(
      undefined,
      expect.any(Function)
    );
    expect(result.current.status).toEqual({
      kind: "listening",
      text: "Слушаю фразы…",
    });
    expect(result.current.settings?.phrases).toEqual(["привет мир"]);
    expect(result.current.settingsError).toBeUndefined();
    expect(result.current.cooldownDeadline).toBeUndefined();
    expect(asrMocks.listMicrophones).not.toHaveBeenCalled();
    expect(vi.getTimerCount()).toBe(2);

    const microphone = asrMocks.microphones[0]!;
    const chunk = new Float32Array([1, 2]);
    act(() => {
      microphone.onChunk?.(chunk);
    });
    expect(engine.push).toHaveBeenCalledWith(chunk);

    unmount();

    expect(signal.aborted).toBe(true);
    expect(engine.finish).toHaveBeenCalledTimes(1);
    expect(engine.dispose).toHaveBeenCalledTimes(1);
    expect(microphone.stop).toHaveBeenCalledTimes(1);
    expect(vi.getTimerCount()).toBe(0);
  });

  it("обновляет транскрипт по partial/commit/replace/reset в debug", async () => {
    const { result, unmount } = renderHook(() =>
      useVoiceClipsOverlay({ debug: true })
    );
    await settle();
    const engine = asrMocks.engines[0]!;

    act(() => commitWords(engine, ["прив"], "partial"));
    expect(result.current.transcript.open.map(word => word.text)).toEqual([
      "прив",
    ]);

    act(() => commitWords(engine, ["привет", "мир"]));
    expect(result.current.transcript.committed.map(word => word.text)).toEqual([
      "привет",
      "мир",
    ]);
    expect(apiMocks.trigger).toHaveBeenCalledTimes(1);

    act(() => commitWords(engine, ["мир"], "replace"));
    expect(result.current.transcript.replaced.map(word => word.text)).toEqual([
      "мир",
    ]);

    act(() => commitWords(engine, [], "reset"));
    expect(result.current.transcript.committed).toEqual([]);
    unmount();
  });

  it("в обычном режиме не обновляет транскрипт на событиях, но матчит commit", async () => {
    let renderCount = 0;
    const { result, unmount } = renderHook(() => {
      renderCount += 1;
      return useVoiceClipsOverlay();
    });
    await settle();
    const engine = asrMocks.engines[0]!;
    const rendersBeforeEvents = renderCount;

    act(() => {
      commitWords(engine, ["прив"], "partial");
      commitWords(engine, ["привет", "мир"]);
    });

    expect(renderCount).toBe(rendersBeforeEvents);
    expect(result.current.transcript).toEqual({
      committed: [],
      replaced: [],
      open: [],
      tail: [],
    });

    await settle();
    expect(apiMocks.trigger).toHaveBeenCalledTimes(1);
    unmount();
  });

  it("в debug читает сохранённый микрофон, получает список и перезапускает сессию при выборе", async () => {
    localStorage.setItem("voiceClipsOverlay.microphoneId", "mic-1");
    const { result, unmount } = renderHook(() =>
      useVoiceClipsOverlay({ debug: true })
    );
    await settle();

    expect(asrMocks.openMicrophone).toHaveBeenCalledWith(
      "mic-1",
      expect.any(Function)
    );
    expect(asrMocks.listMicrophones).toHaveBeenCalledTimes(1);
    expect(result.current.microphones).toEqual([
      { deviceId: "mic-2", label: "USB Mic" },
    ]);
    expect(result.current.selectedDeviceId).toBe("mic-1");

    act(() => {
      result.current.selectMicrophone("mic-1");
    });
    expect(asrMocks.engines).toHaveLength(1);

    act(() => {
      result.current.selectMicrophone("mic-2");
    });
    await settle();
    expect(localStorage.getItem("voiceClipsOverlay.microphoneId")).toBe(
      "mic-2"
    );
    expect(result.current.selectedDeviceId).toBe("mic-2");
    expect(asrMocks.engines).toHaveLength(2);
    expect(asrMocks.engines[0]!.dispose).toHaveBeenCalledTimes(1);
    expect(asrMocks.microphones[0]!.stop).toHaveBeenCalledTimes(1);
    expect(asrMocks.openMicrophone).toHaveBeenLastCalledWith(
      "mic-2",
      expect.any(Function)
    );

    act(() => {
      result.current.selectMicrophone("");
    });
    await settle();
    expect(localStorage.getItem("voiceClipsOverlay.microphoneId")).toBeNull();
    expect(result.current.selectedDeviceId).toBe("");
    expect(asrMocks.openMicrophone).toHaveBeenLastCalledWith(
      undefined,
      expect.any(Function)
    );
    unmount();
  });

  it("в обычном режиме игнорирует сохранённый микрофон и выбор устройства", async () => {
    localStorage.setItem("voiceClipsOverlay.microphoneId", "mic-1");
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();

    expect(asrMocks.openMicrophone).toHaveBeenCalledWith(
      undefined,
      expect.any(Function)
    );
    expect(result.current.selectedDeviceId).toBe("");

    act(() => {
      result.current.selectMicrophone("mic-2");
    });
    expect(result.current.selectedDeviceId).toBe("");
    expect(localStorage.getItem("voiceClipsOverlay.microphoneId")).toBe(
      "mic-1"
    );
    expect(asrMocks.engines).toHaveLength(1);
    unmount();
  });

  it("сохраняет выбор микрофона до загрузки настроек", async () => {
    const pending = Promise.withResolvers<VoiceClipSettingsDto>();
    apiMocks.getSettings.mockReturnValueOnce(pending.promise);
    const { result } = renderHook(() => useVoiceClipsOverlay({ debug: true }));

    act(() => {
      result.current.selectMicrophone("mic-pre");
    });
    expect(result.current.selectedDeviceId).toBe("mic-pre");
    expect(localStorage.getItem("voiceClipsOverlay.microphoneId")).toBe(
      "mic-pre"
    );
    expect(asrMocks.engines).toHaveLength(0);

    await act(async () => {
      pending.resolve(settings());
      await flush();
    });
    expect(asrMocks.openMicrophone).toHaveBeenCalledWith(
      "mic-pre",
      expect.any(Function)
    );
  });

  it("в debug получает список микрофонов даже при ошибке открытия устройства", async () => {
    localStorage.setItem("voiceClipsOverlay.microphoneId", "mic-1");
    asrMocks.openMicrophone.mockRejectedValueOnce(new Error("нет доступа"));
    const { result, unmount } = renderHook(() =>
      useVoiceClipsOverlay({ debug: true })
    );
    await settle();

    expect(result.current.status.kind).toBe("retry");
    expect(asrMocks.listMicrophones).toHaveBeenCalledTimes(1);
    expect(result.current.microphones).toEqual([
      { deviceId: "mic-2", label: "USB Mic" },
    ]);
    unmount();
  });

  it("игнорирует ошибку и поздний ответ listMicrophones", async () => {
    asrMocks.listMicrophones.mockRejectedValueOnce(new Error("нет списка"));
    const first = renderHook(() => useVoiceClipsOverlay({ debug: true }));
    await settle();
    expect(first.result.current.microphones).toEqual([]);
    first.unmount();

    const pendingList =
      Promise.withResolvers<{ deviceId: string; label: string }[]>();
    asrMocks.listMicrophones.mockReturnValueOnce(pendingList.promise);
    const second = renderHook(() => useVoiceClipsOverlay({ debug: true }));
    await settle();
    second.unmount();
    await act(async () => {
      pendingList.resolve([{ deviceId: "mic-3", label: "Late" }]);
      await flush();
    });
  });

  it("запускает ASR с пустыми фразами, шлёт коммиты и не триггерит клипы", async () => {
    apiMocks.getSettings.mockResolvedValueOnce(
      settings({ phrases: [" ", ""] })
    );
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();

    expect(result.current.status).toEqual({
      kind: "listening",
      text: "Слушаю речь: фразы голосовых клипов не заданы.",
    });
    expect(result.current.settings?.phrases).toEqual([" ", ""]);
    expect(asrMocks.engines).toHaveLength(1);
    const engine = asrMocks.engines[0]!;
    expect(asrMocks.openMicrophone).toHaveBeenCalledTimes(1);

    act(() => commitWords(engine, ["привет", "мир"]));
    await settle();
    expect(activationMocks.postSpeechCommit).toHaveBeenCalledTimes(1);
    expect(activationMocks.postSpeechCommit).toHaveBeenCalledWith({
      sessionId: expect.any(String),
      text: "привет мир",
    });
    expect(apiMocks.trigger).not.toHaveBeenCalled();

    apiMocks.getSettings.mockResolvedValueOnce(
      settings({ phrases: ["новая фраза"] })
    );
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(asrMocks.engines).toHaveLength(1);
    expect(result.current.status).toEqual({
      kind: "listening",
      text: "Слушаю фразы…",
    });

    act(() => commitWords(engine, ["новая", "фраза"]));
    await settle();
    expect(apiMocks.trigger).toHaveBeenCalledTimes(1);
    expect(activationMocks.postSpeechCommit).toHaveBeenCalledTimes(2);

    apiMocks.getSettings.mockResolvedValueOnce(settings({ phrases: [] }));
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(asrMocks.engines).toHaveLength(1);
    expect(asrMocks.engines[0]!.dispose).not.toHaveBeenCalled();
    expect(result.current.status).toEqual({
      kind: "listening",
      text: "Слушаю речь: фразы голосовых клипов не заданы.",
    });

    act(() => commitWords(engine, ["новая", "фраза"]));
    await settle();
    expect(apiMocks.trigger).toHaveBeenCalledTimes(1);
    expect(activationMocks.postSpeechCommit).toHaveBeenCalledTimes(3);
    unmount();
  });

  it("не сбрасывает матчер при опросе с теми же настройками и обновляет кулдаун", async () => {
    apiMocks.getSettings.mockResolvedValueOnce(
      settings({ cooldownRemainingSeconds: 10 })
    );
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();
    expect(result.current.cooldownDeadline).toBe(FIXED_NOW + 10_000);

    const engine = asrMocks.engines[0]!;
    act(() => commitWords(engine, ["привет"]));
    expect(apiMocks.trigger).not.toHaveBeenCalled();

    apiMocks.getSettings.mockResolvedValueOnce(settings());
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(apiMocks.getSettings).toHaveBeenCalledTimes(2);
    expect(result.current.cooldownDeadline).toBeUndefined();

    act(() => commitWords(engine, ["мир"]));
    await settle();
    expect(apiMocks.trigger).toHaveBeenCalledTimes(1);
    expect(apiMocks.trigger).toHaveBeenCalledWith(
      { phrase: "привет мир", source: "auto" },
      { signal: expect.any(AbortSignal) }
    );
    expect(asrMocks.engines).toHaveLength(1);
    unmount();
  });

  it("не перезаписывает свежий кулдаун триггера устаревшим ответом настроек", async () => {
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();
    const engine = asrMocks.engines[0]!;
    const stalePoll = Promise.withResolvers<VoiceClipSettingsDto>();
    apiMocks.getSettings.mockReturnValueOnce(stalePoll.promise);
    apiMocks.trigger.mockResolvedValueOnce(triggerResponse({}, 30));
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
    });

    act(() => commitWords(engine, ["привет", "мир"]));
    await settle();
    expect(result.current.cooldownDeadline).toBe(FIXED_NOW + 60_000);

    await act(async () => {
      stalePoll.resolve(
        settings({ phrases: ["новая фраза"], cooldownRemainingSeconds: 0 })
      );
      await flush();
    });
    expect(result.current.cooldownDeadline).toBe(FIXED_NOW + 60_000);
    expect(result.current.settings?.phrases).toEqual(["новая фраза"]);

    apiMocks.getSettings.mockResolvedValueOnce(
      settings({ cooldownRemainingSeconds: 0 })
    );
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(result.current.cooldownDeadline).toBeUndefined();
    unmount();
  });

  it("применяет новые фразы и чувствительность к матчеру без перезапуска ASR", async () => {
    apiMocks.getSettings.mockResolvedValue(
      settings({ phrases: ["привет"], sensitivity: 0 })
    );
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();
    const engine = asrMocks.engines[0]!;

    act(() => commitWords(engine, ["привот"]));
    await settle();
    expect(apiMocks.trigger).not.toHaveBeenCalled();

    apiMocks.getSettings.mockResolvedValue(
      settings({ phrases: ["привет"], sensitivity: 100 })
    );
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(asrMocks.engines).toHaveLength(1);

    act(() => commitWords(engine, ["привот"]));
    await settle();
    expect(apiMocks.trigger).toHaveBeenCalledTimes(1);

    apiMocks.trigger.mockClear();
    apiMocks.getSettings.mockResolvedValue(
      settings({ phrases: ["новая фраза"], sensitivity: 100 })
    );
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(asrMocks.engines).toHaveLength(1);

    act(() => commitWords(engine, ["привет"]));
    await settle();
    expect(apiMocks.trigger).not.toHaveBeenCalled();

    act(() => commitWords(engine, ["новая", "фраза"]));
    await settle();
    expect(apiMocks.trigger).toHaveBeenCalledTimes(1);
    expect(result.current.lastTrigger?.phrase).toBe("новая фраза");
    unmount();
  });

  it("перезапускает ASR при смене языка и игнорирует события старой сессии", async () => {
    apiMocks.getSettings.mockResolvedValueOnce(settings({ language: "ru" }));
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();
    const firstEngine = asrMocks.engines[0]!;
    const firstMicrophone = asrMocks.microphones[0]!;

    apiMocks.getSettings.mockResolvedValueOnce(settings({ language: "en" }));
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(firstEngine.dispose).toHaveBeenCalledTimes(1);
    expect(firstMicrophone.stop).toHaveBeenCalledTimes(1);
    expect(asrMocks.engines).toHaveLength(2);
    const secondEngine = asrMocks.engines[1]!;
    expect(secondEngine.start).toHaveBeenCalledWith("en");
    expect(asrMocks.openMicrophone).toHaveBeenCalledTimes(2);
    expect(result.current.status.kind).toBe("listening");

    act(() => {
      commitWords(firstEngine, ["привет", "мир"]);
      firstEngine.options.onEvent?.({
        type: "partial",
        open: [{ text: "старое", start: 0, end: 1 }],
        tail: [],
      });
      firstEngine.options.onError?.({
        message: "поздняя ошибка",
      } as AsrError);
    });
    await settle();
    expect(apiMocks.trigger).not.toHaveBeenCalled();
    expect(result.current.transcript.committed).toEqual([]);
    expect(result.current.status.kind).toBe("listening");

    act(() => {
      firstMicrophone.onChunk?.(new Float32Array([1]));
    });
    expect(firstEngine.push).not.toHaveBeenCalled();
    const secondMicrophone = asrMocks.microphones[1]!;
    act(() => {
      secondMicrophone.onChunk?.(new Float32Array([2]));
    });
    expect(secondEngine.push).toHaveBeenCalledTimes(1);
    unmount();
  });

  it("перезапускает ASR при смене языка на пустой список и шлёт коммиты", async () => {
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();

    apiMocks.getSettings.mockResolvedValueOnce(
      settings({ language: "en", phrases: [] })
    );
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(result.current.status).toEqual({
      kind: "listening",
      text: "Слушаю речь: фразы голосовых клипов не заданы.",
    });
    expect(asrMocks.engines).toHaveLength(2);
    expect(asrMocks.engines[0]!.dispose).toHaveBeenCalledTimes(1);
    const nextEngine = asrMocks.engines[1]!;
    expect(nextEngine.start).toHaveBeenCalledWith("en");

    act(() => commitWords(nextEngine, ["english"]));
    await settle();
    expect(activationMocks.postSpeechCommit).toHaveBeenCalledWith({
      sessionId: expect.any(String),
      text: "english",
    });
    expect(apiMocks.trigger).not.toHaveBeenCalled();
    expect(result.current.lastTrigger).toBeUndefined();
    unmount();
  });

  it("отправляет auto-триггер по commit, подавляет параллельные и кулдаун", async () => {
    const pending = Promise.withResolvers<VoiceClipTriggerResponse>();
    apiMocks.trigger.mockReturnValueOnce(pending.promise);
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();
    const engine = asrMocks.engines[0]!;

    act(() => commitWords(engine, ["привет", "мир"]));
    expect(apiMocks.trigger).toHaveBeenCalledTimes(1);
    expect(apiMocks.trigger).toHaveBeenCalledWith(
      { phrase: "привет мир", source: "auto" },
      { signal: expect.any(AbortSignal) }
    );

    act(() => commitWords(engine, ["привет", "мир"]));
    expect(apiMocks.trigger).toHaveBeenCalledTimes(1);

    await act(async () => {
      pending.resolve(triggerResponse({ status: "ready" }, 5));
      await flush();
    });
    const lastTrigger: OverlayLastTrigger | undefined =
      result.current.lastTrigger;
    expect(lastTrigger?.phrase).toBe("привет мир");
    expect(lastTrigger?.status).toBe("ready");
    expect(lastTrigger?.clipUrl).toBe("https://clips.twitch.tv/abc");
    expect(lastTrigger?.editUrl).toBe("https://twitch.tv/edit");
    expect(result.current.cooldownDeadline).toBe(FIXED_NOW + 5000);

    act(() => commitWords(engine, ["привет", "мир"]));
    await settle();
    expect(apiMocks.trigger).toHaveBeenCalledTimes(1);

    apiMocks.trigger.mockResolvedValueOnce(
      triggerResponse({ status: "creating", clipUrl: null, editUrl: null }, 0)
    );
    await act(async () => {
      await vi.advanceTimersByTimeAsync(5000);
      await flush();
    });
    act(() => commitWords(engine, ["привет", "мир"]));
    await settle();
    expect(apiMocks.trigger).toHaveBeenCalledTimes(2);
    expect(result.current.lastTrigger?.status).toBe("creating");
    expect(result.current.lastTrigger?.clipUrl).toBeUndefined();
    expect(result.current.cooldownDeadline).toBeUndefined();
    unmount();
  });

  it("обрабатывает failed, 409 и сетевые ошибки триггера без остановки сессии", async () => {
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();
    const engine = asrMocks.engines[0]!;
    const trigger = async () => {
      act(() => commitWords(engine, ["привет", "мир"]));
      await settle();
    };

    apiMocks.trigger.mockResolvedValueOnce(
      triggerResponse({ status: "failed", error: "Twitch не ответил" })
    );
    await trigger();
    expect(result.current.lastTrigger?.status).toBe("failed");
    expect(result.current.lastTrigger?.message).toBe("Twitch не ответил");
    expect(result.current.status.kind).toBe("listening");

    apiMocks.trigger.mockRejectedValueOnce(
      new VoiceClipsApiError("Кулдаун ещё не истёк.", 409, {
        cooldownRemainingSeconds: 12,
      })
    );
    await trigger();
    expect(result.current.lastTrigger?.status).toBe("cooldown");
    expect(result.current.lastTrigger?.message).toBe("Кулдаун ещё не истёк.");
    expect(result.current.cooldownDeadline).toBe(FIXED_NOW + 12_000);
    expect(result.current.status.kind).toBe("listening");

    await trigger();
    expect(apiMocks.trigger).toHaveBeenCalledTimes(2);

    apiMocks.trigger.mockRejectedValueOnce(
      new VoiceClipsApiError("", 409, undefined)
    );
    await act(async () => {
      await vi.advanceTimersByTimeAsync(12_000);
    });
    await trigger();
    expect(apiMocks.trigger).toHaveBeenCalledTimes(3);
    expect(result.current.lastTrigger?.status).toBe("cooldown");
    expect(result.current.lastTrigger?.message).toBe("Кулдаун ещё не истёк.");

    apiMocks.trigger.mockRejectedValueOnce(new Error("Network Error"));
    await trigger();
    expect(result.current.lastTrigger?.status).toBe("error");
    expect(result.current.lastTrigger?.message).toBe("Network Error");
    expect(result.current.status.kind).toBe("listening");

    apiMocks.trigger.mockRejectedValueOnce("oops");
    await trigger();
    expect(result.current.lastTrigger?.status).toBe("error");
    expect(result.current.lastTrigger?.message).toBe(
      "Не удалось создать клип по фразе «привет мир»."
    );
    unmount();
  });

  it("отменяет запрос триггера при размонтировании и игнорирует поздний ответ", async () => {
    const pending = Promise.withResolvers<VoiceClipTriggerResponse>();
    apiMocks.trigger.mockReturnValueOnce(pending.promise);
    const first = renderHook(() => useVoiceClipsOverlay());
    await settle();
    act(() => commitWords(asrMocks.engines[0]!, ["привет", "мир"]));
    const signal = (
      apiMocks.trigger.mock.calls[0]![1] as { signal: AbortSignal }
    ).signal;
    expect(signal.aborted).toBe(false);
    first.unmount();
    expect(signal.aborted).toBe(true);
    await act(async () => {
      pending.reject(new Error("late"));
      await flush();
    });

    const secondPending = Promise.withResolvers<VoiceClipTriggerResponse>();
    apiMocks.trigger.mockReturnValueOnce(secondPending.promise);
    asrMocks.engines.length = 0;
    asrMocks.microphones.length = 0;
    const second = renderHook(() => useVoiceClipsOverlay());
    await settle();
    act(() => commitWords(asrMocks.engines[0]!, ["привет", "мир"]));
    second.unmount();
    await act(async () => {
      secondPending.resolve(triggerResponse());
      await flush();
    });
  });

  it("обрабатывает ошибки загрузки настроек и восстановление при опросе", async () => {
    apiMocks.getSettings.mockRejectedValueOnce(new Error("нет сети"));
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();

    expect(result.current.status).toEqual({
      kind: "error",
      text: "Ошибка настроек: нет сети",
    });
    expect(result.current.settingsError).toBe("нет сети");
    expect(result.current.settings).toBeUndefined();
    expect(asrMocks.engines).toHaveLength(0);

    apiMocks.getSettings.mockResolvedValueOnce(settings());
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(result.current.status.kind).toBe("listening");
    expect(result.current.settingsError).toBeUndefined();
    expect(asrMocks.engines).toHaveLength(1);

    apiMocks.getSettings.mockRejectedValueOnce(new Error("временная ошибка"));
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(result.current.settingsError).toBe("временная ошибка");
    expect(result.current.status.kind).toBe("listening");
    expect(asrMocks.engines).toHaveLength(1);

    apiMocks.getSettings.mockRejectedValueOnce("oops");
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(result.current.settingsError).toBe(
      "Не удалось загрузить настройки голосовых клипов."
    );
    unmount();
  });

  it("игнорирует устаревший ответ опроса и ответ после размонтирования", async () => {
    const firstPoll = Promise.withResolvers<VoiceClipSettingsDto>();
    apiMocks.getSettings.mockResolvedValueOnce(
      settings({ phrases: ["первая"] })
    );
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();
    expect(asrMocks.engines).toHaveLength(1);

    apiMocks.getSettings.mockReturnValueOnce(firstPoll.promise);
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
    });
    apiMocks.getSettings.mockResolvedValueOnce(
      settings({ phrases: ["вторая"] })
    );
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    await act(async () => {
      firstPoll.resolve(settings({ phrases: ["третья"] }));
      await flush();
    });
    expect(result.current.settings?.phrases).toEqual(["вторая"]);
    expect(asrMocks.engines).toHaveLength(1);

    const pending = Promise.withResolvers<VoiceClipSettingsDto>();
    apiMocks.getSettings.mockReturnValueOnce(pending.promise);
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
    });
    const calls = apiMocks.getSettings.mock.calls;
    const lastSignal = (calls.at(-1)![0] as { signal: AbortSignal }).signal;
    expect(lastSignal.aborted).toBe(false);
    unmount();
    expect(lastSignal.aborted).toBe(true);
    await act(async () => {
      pending.reject(new Error("late"));
      await flush();
    });
  });

  it("перезапускает ASR с backoff при ошибках запуска и сбрасывает попытки после успеха", async () => {
    asrMocks.initImpl = () => Promise.reject(new Error("модель упала"));
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();

    expect(asrMocks.engines).toHaveLength(1);
    expect(result.current.status).toEqual({
      kind: "retry",
      text: "Повтор через 2 с: модель упала",
    });
    expect(asrMocks.engines[0]!.dispose).toHaveBeenCalledTimes(1);
    expect(asrMocks.engines[0]!.finish).toHaveBeenCalledTimes(1);

    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
      await flush();
    });
    expect(asrMocks.engines).toHaveLength(2);
    expect(result.current.status.text).toBe("Повтор через 5 с: модель упала");

    await act(async () => {
      await vi.advanceTimersByTimeAsync(4999);
    });
    expect(asrMocks.engines).toHaveLength(2);
    await act(async () => {
      await vi.advanceTimersByTimeAsync(1);
      await flush();
    });
    expect(asrMocks.engines).toHaveLength(3);
    expect(result.current.status.text).toBe("Повтор через 10 с: модель упала");

    await act(async () => {
      await vi.advanceTimersByTimeAsync(10_000);
      await flush();
    });
    expect(asrMocks.engines).toHaveLength(4);
    expect(result.current.status.text).toBe("Повтор через 30 с: модель упала");

    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(asrMocks.engines).toHaveLength(5);
    expect(result.current.status.text).toBe("Повтор через 30 с: модель упала");

    asrMocks.initImpl = () => Promise.resolve();
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(asrMocks.engines).toHaveLength(6);
    expect(result.current.status.kind).toBe("listening");
    expect(asrMocks.microphones).toHaveLength(1);

    const activeEngine = asrMocks.engines[5]!;
    act(() => {
      activeEngine.options.onError?.({
        message: "движок упал",
      } as AsrError);
    });
    expect(result.current.status).toEqual({
      kind: "retry",
      text: "Повтор через 2 с: движок упал",
    });
    expect(activeEngine.dispose).toHaveBeenCalledTimes(1);
    expect(asrMocks.microphones[0]!.stop).toHaveBeenCalledTimes(1);

    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
      await flush();
    });
    expect(asrMocks.engines).toHaveLength(7);
    expect(result.current.status.kind).toBe("listening");
    unmount();
  });

  it("использует запасное сообщение при не-Error ошибке запуска", async () => {
    asrMocks.initImpl = () => Promise.reject("oops");
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();

    expect(result.current.status.text).toBe(
      "Повтор через 2 с: Не удалось запустить распознавание речи."
    );
    unmount();
  });

  it("повторяет запуск при ошибке start и открытия микрофона", async () => {
    asrMocks.startImpl = () => Promise.reject(new Error("старт упал"));
    const first = renderHook(() => useVoiceClipsOverlay());
    await settle();
    expect(asrMocks.openMicrophone).not.toHaveBeenCalled();
    expect(first.result.current.status.text).toBe(
      "Повтор через 2 с: старт упал"
    );
    expect(asrMocks.engines[0]!.dispose).toHaveBeenCalledTimes(1);
    first.unmount();

    asrMocks.engines.length = 0;
    asrMocks.microphones.length = 0;
    asrMocks.startImpl = () => Promise.resolve();
    asrMocks.openMicrophone.mockRejectedValueOnce(new Error("нет доступа"));
    const second = renderHook(() => useVoiceClipsOverlay());
    await settle();
    expect(second.result.current.status.text).toBe(
      "Повтор через 2 с: нет доступа"
    );
    expect(asrMocks.engines[0]!.dispose).toHaveBeenCalledTimes(1);
    second.unmount();
  });

  it("не запускает движок без mediaDevices и повторяет попытку после таймера", async () => {
    Reflect.deleteProperty(navigator, "mediaDevices");
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();

    expect(asrMocks.engines).toHaveLength(0);
    expect(result.current.status.kind).toBe("retry");
    expect(result.current.status.text).toContain("Микрофон недоступен");

    installMediaDevices();
    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
      await flush();
    });
    expect(asrMocks.engines).toHaveLength(1);
    expect(result.current.status.kind).toBe("listening");
    unmount();
  });

  it("переживает ошибки остановки микрофона и движка при очистке", async () => {
    asrMocks.finishImpl = () => {
      throw new Error("finish");
    };
    asrMocks.disposeImpl = () => {
      throw new Error("dispose");
    };
    asrMocks.openMicrophone.mockImplementationOnce(async deviceId => {
      const stop = vi.fn(() => {
        throw new Error("stop");
      });
      const microphone = {
        stream: {} as MediaStream,
        deviceId,
        stop,
        cleanup: stop,
      };
      asrMocks.microphones.push({
        deviceId,
        onChunk: undefined,
        stop,
      });
      return microphone;
    });
    const { unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();
    expect(() => unmount()).not.toThrow();

    asrMocks.finishImpl = () => Promise.reject(new Error("finish async"));
    asrMocks.disposeImpl = () => {};
    asrMocks.openMicrophone.mockImplementation(
      async (
        deviceId: string | undefined,
        onChunk: (chunk: Float32Array) => void
      ) => {
        const stop = vi.fn();
        asrMocks.microphones.push({ deviceId, onChunk, stop });
        return {
          stream: {} as MediaStream,
          deviceId,
          stop,
          cleanup: stop,
        };
      }
    );
    const second = renderHook(() => useVoiceClipsOverlay());
    await settle();
    second.unmount();
    await settle();
  });

  it("игнорирует поздние ответы init/start/openMicrophone и действия после размонтирования", async () => {
    const init = Promise.withResolvers<void>();
    asrMocks.initImpl = () => init.promise;
    const first = renderHook(() => useVoiceClipsOverlay());
    await settle();
    const firstEngine = asrMocks.engines[0]!;
    first.unmount();
    await act(async () => {
      init.resolve();
      await flush();
    });
    expect(firstEngine.start).not.toHaveBeenCalled();
    expect(asrMocks.openMicrophone).not.toHaveBeenCalled();

    const start = Promise.withResolvers<void>();
    asrMocks.initImpl = () => Promise.resolve();
    asrMocks.startImpl = () => start.promise;
    asrMocks.engines.length = 0;
    asrMocks.microphones.length = 0;
    asrMocks.openMicrophone.mockClear();
    const second = renderHook(() => useVoiceClipsOverlay());
    await settle();
    const secondEngine = asrMocks.engines[0]!;
    second.unmount();
    await act(async () => {
      start.resolve();
      await flush();
    });
    expect(asrMocks.openMicrophone).not.toHaveBeenCalled();
    expect(secondEngine.dispose).toHaveBeenCalled();

    const pendingMicrophone = Promise.withResolvers<MicrophoneSession>();
    asrMocks.startImpl = () => Promise.resolve();
    asrMocks.engines.length = 0;
    asrMocks.microphones.length = 0;
    asrMocks.openMicrophone.mockClear();
    asrMocks.openMicrophone.mockReturnValueOnce(pendingMicrophone.promise);
    const third = renderHook(() => useVoiceClipsOverlay({ debug: true }));
    await settle();
    const thirdEngine = asrMocks.engines[0]!;
    const selectAfterUnmount = third.result.current.selectMicrophone;
    third.unmount();
    const stop = vi.fn();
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
    expect(thirdEngine.push).not.toHaveBeenCalled();
    act(() => {
      selectAfterUnmount("mic-late");
    });
    expect(asrMocks.engines).toHaveLength(1);
    expect(localStorage.getItem("voiceClipsOverlay.microphoneId")).toBeNull();
  });

  it("игнорирует отклонённый init после размонтирования", async () => {
    const init = Promise.withResolvers<void>();
    asrMocks.initImpl = () => init.promise;
    const { unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();
    expect(asrMocks.engines).toHaveLength(1);
    unmount();
    await act(async () => {
      init.reject(new Error("late init"));
      await flush();
    });
    expect(asrMocks.engines[0]!.dispose).toHaveBeenCalledTimes(1);
  });

  it("отправляет commit-текст с общим sessionId и новым sessionId после перезапуска", async () => {
    const { unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();
    const engine = asrMocks.engines[0]!;

    act(() => {
      commitWords(engine, ["привет", "мир"]);
      commitWords(engine, ["вторая", "фраза"]);
    });
    await settle();

    expect(activationMocks.postSpeechCommit).toHaveBeenCalledTimes(2);
    const first = activationMocks.postSpeechCommit.mock.calls[0]![0] as {
      sessionId: string;
      text: string;
    };
    const second = activationMocks.postSpeechCommit.mock.calls[1]![0] as {
      sessionId: string;
      text: string;
    };
    expect(first.text).toBe("привет мир");
    expect(second.text).toBe("вторая фраза");
    expect(first.sessionId).toMatch(
      /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
    );
    expect(second.sessionId).toBe(first.sessionId);

    apiMocks.getSettings.mockResolvedValueOnce(settings({ language: "en" }));
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(asrMocks.engines).toHaveLength(2);
    act(() => commitWords(asrMocks.engines[1]!, ["english"]));
    await settle();
    const third = activationMocks.postSpeechCommit.mock.calls[2]![0] as {
      sessionId: string;
      text: string;
    };
    expect(third.text).toBe("english");
    expect(third.sessionId).not.toBe(first.sessionId);
    unmount();
  });

  it("ошибка отправки commit не останавливает распознавание", async () => {
    activationMocks.postSpeechCommit.mockRejectedValueOnce(
      new Error("нет сети")
    );
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();
    const engine = asrMocks.engines[0]!;

    act(() => commitWords(engine, ["привет", "мир"]));
    await settle();

    expect(activationMocks.postSpeechCommit).toHaveBeenCalledTimes(1);
    expect(result.current.status.kind).toBe("listening");
    expect(asrMocks.engines).toHaveLength(1);
    unmount();
  });

  it("на паузе останавливает сессию и не шлёт commit, после снятия — перезапускает", async () => {
    let isActivationPaused = false;
    activationMocks.getSettings.mockImplementation(async () => ({
      globalCooldownSeconds: 5,
      perAlertCooldownSeconds: 30,
      transcriptWindowWords: 20,
      isPaused: isActivationPaused,
    }));
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();
    const firstEngine = asrMocks.engines[0]!;

    act(() => commitWords(firstEngine, ["привет", "мир"]));
    await settle();
    const firstSession = (
      activationMocks.postSpeechCommit.mock.calls[0]![0] as {
        sessionId: string;
      }
    ).sessionId;
    activationMocks.postSpeechCommit.mockClear();

    isActivationPaused = true;
    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
      await flush();
    });
    expect(result.current.isPaused).toBe(true);
    expect(result.current.status).toEqual({
      kind: "paused",
      text: "Распознавание речи приостановлено.",
    });
    expect(firstEngine.dispose).toHaveBeenCalledTimes(1);
    expect(asrMocks.microphones[0]!.stop).toHaveBeenCalledTimes(1);

    act(() => commitWords(firstEngine, ["привет", "мир"]));
    await settle();
    expect(activationMocks.postSpeechCommit).not.toHaveBeenCalled();

    await act(async () => {
      await vi.advanceTimersByTimeAsync(4000);
      await flush();
    });
    expect(asrMocks.engines).toHaveLength(1);
    expect(result.current.status.kind).toBe("paused");
    expect(activationMocks.postSpeechCommit).not.toHaveBeenCalled();

    isActivationPaused = false;
    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
      await flush();
    });
    expect(result.current.isPaused).toBe(false);
    expect(result.current.status.kind).toBe("listening");
    expect(asrMocks.engines).toHaveLength(2);
    expect(asrMocks.openMicrophone).toHaveBeenCalledTimes(2);

    const secondEngine = asrMocks.engines[1]!;
    act(() => commitWords(secondEngine, ["после", "паузы"]));
    await settle();
    expect(activationMocks.postSpeechCommit).toHaveBeenCalledTimes(1);
    const secondCall = activationMocks.postSpeechCommit.mock.calls[0]![0] as {
      sessionId: string;
      text: string;
    };
    expect(secondCall.text).toBe("после паузы");
    expect(secondCall.sessionId).not.toBe(firstSession);
    unmount();
  });

  it("ошибка начального опроса паузы не запускает ASR и повторяется по таймеру", async () => {
    activationMocks.getSettings.mockRejectedValueOnce(new Error("нет связи"));
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();

    expect(result.current.isPaused).toBe(false);
    expect(result.current.status).toEqual({
      kind: "checking-pause",
      text: "Проверка статуса паузы…",
    });
    expect(result.current.settings?.phrases).toEqual(["привет мир"]);
    expect(asrMocks.engines).toHaveLength(0);
    expect(asrMocks.openMicrophone).not.toHaveBeenCalled();

    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
      await flush();
    });
    expect(result.current.status.kind).toBe("listening");
    expect(asrMocks.engines).toHaveLength(1);
    expect(asrMocks.openMicrophone).toHaveBeenCalledTimes(1);
    unmount();
  });

  it("не запускает ASR до первого успешного ответа о паузе", async () => {
    const pauseResponse = Promise.withResolvers<VoiceActivationSettingsDto>();
    activationMocks.getSettings.mockReturnValueOnce(pauseResponse.promise);
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();

    expect(result.current.settings?.phrases).toEqual(["привет мир"]);
    expect(result.current.status).toEqual({
      kind: "checking-pause",
      text: "Проверка статуса паузы…",
    });
    expect(asrMocks.engines).toHaveLength(0);
    expect(asrMocks.openMicrophone).not.toHaveBeenCalled();

    await act(async () => {
      pauseResponse.resolve({
        globalCooldownSeconds: 5,
        perAlertCooldownSeconds: 30,
        transcriptWindowWords: 20,
        isPaused: false,
      });
      await flush();
    });
    expect(asrMocks.engines).toHaveLength(1);
    expect(asrMocks.openMicrophone).toHaveBeenCalledTimes(1);
    expect(result.current.status.kind).toBe("listening");
    unmount();
  });

  it("пауза на старте блокирует запуск, в том числе после загрузки настроек, и снимается опросом", async () => {
    const pendingSettings = Promise.withResolvers<VoiceClipSettingsDto>();
    apiMocks.getSettings.mockReturnValueOnce(pendingSettings.promise);
    activationMocks.getSettings.mockResolvedValueOnce({
      globalCooldownSeconds: 5,
      perAlertCooldownSeconds: 30,
      transcriptWindowWords: 20,
      isPaused: true,
    });
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();

    expect(result.current.isPaused).toBe(true);
    expect(result.current.status).toEqual({
      kind: "paused",
      text: "Распознавание речи приостановлено.",
    });
    expect(asrMocks.engines).toHaveLength(0);

    await act(async () => {
      pendingSettings.resolve(settings({ phrases: ["привет мир"] }));
      await flush();
    });
    expect(result.current.settings?.phrases).toEqual(["привет мир"]);
    expect(result.current.status.kind).toBe("paused");
    expect(asrMocks.engines).toHaveLength(0);
    expect(asrMocks.openMicrophone).not.toHaveBeenCalled();

    activationMocks.getSettings.mockResolvedValueOnce({
      globalCooldownSeconds: 5,
      perAlertCooldownSeconds: 30,
      transcriptWindowWords: 20,
      isPaused: false,
    });
    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
      await flush();
    });
    expect(result.current.isPaused).toBe(false);
    expect(result.current.status.kind).toBe("listening");
    expect(asrMocks.engines).toHaveLength(1);
    expect(asrMocks.openMicrophone).toHaveBeenCalledTimes(1);
    unmount();
  });

  it("игнорирует устаревший ответ опроса паузы и не перезапускает ASR", async () => {
    activationMocks.getSettings.mockResolvedValue({
      globalCooldownSeconds: 5,
      perAlertCooldownSeconds: 30,
      transcriptWindowWords: 20,
      isPaused: false,
    });
    const { result, unmount } = renderHook(() => useVoiceClipsOverlay());
    await settle();
    expect(asrMocks.engines).toHaveLength(1);

    const olderResponse = Promise.withResolvers<VoiceActivationSettingsDto>();
    const newerResponse = Promise.withResolvers<VoiceActivationSettingsDto>();
    activationMocks.getSettings
      .mockReturnValueOnce(olderResponse.promise)
      .mockReturnValueOnce(newerResponse.promise);

    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
    });
    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
      await flush();
    });

    await act(async () => {
      newerResponse.resolve({
        globalCooldownSeconds: 5,
        perAlertCooldownSeconds: 30,
        transcriptWindowWords: 20,
        isPaused: true,
      });
      await flush();
    });
    expect(result.current.isPaused).toBe(true);
    expect(result.current.status.kind).toBe("paused");
    expect(asrMocks.engines[0]!.dispose).toHaveBeenCalledTimes(1);
    expect(asrMocks.microphones[0]!.stop).toHaveBeenCalledTimes(1);

    await act(async () => {
      olderResponse.resolve({
        globalCooldownSeconds: 5,
        perAlertCooldownSeconds: 30,
        transcriptWindowWords: 20,
        isPaused: false,
      });
      await flush();
    });
    expect(result.current.isPaused).toBe(true);
    expect(result.current.status.kind).toBe("paused");
    expect(asrMocks.engines).toHaveLength(1);
    expect(asrMocks.openMicrophone).toHaveBeenCalledTimes(1);
    unmount();
  });

  it("прерывает запуск при смене микрофона, пока открывается старый", async () => {
    const pendingMicrophone = Promise.withResolvers<MicrophoneSession>();
    const { result, unmount } = renderHook(() =>
      useVoiceClipsOverlay({ debug: true })
    );
    asrMocks.openMicrophone.mockReturnValueOnce(pendingMicrophone.promise);
    await settle();
    // Первый запуск уже успел открыть микрофон из beforeEach; перезапускаем
    // выбором, чтобы попасть в ожидание openMicrophone.
    act(() => {
      result.current.selectMicrophone("mic-pending");
    });
    await settle();
    const staleEngine = asrMocks.engines.at(-1)!;
    act(() => {
      result.current.selectMicrophone("mic-2");
    });
    await settle();
    const stop = vi.fn();
    await act(async () => {
      pendingMicrophone.resolve({
        stream: {} as MediaStream,
        deviceId: "mic-pending",
        stop,
        cleanup: stop,
      });
      await flush();
    });
    expect(stop).toHaveBeenCalledTimes(1);
    expect(staleEngine.dispose).toHaveBeenCalled();
    unmount();
  });
});
