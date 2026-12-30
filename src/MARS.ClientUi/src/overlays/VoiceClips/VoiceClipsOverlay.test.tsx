/* eslint-disable unicorn/no-null, unicorn/consistent-function-scoping -- DTO-поля и моки создаются рядом с vi.mock */
import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import {
  type VoiceClipHistoryEntryDto,
  VoiceClipsApiError,
  type VoiceClipSettingsDto,
  type VoiceClipTriggerResponse,
} from "@/shared/api/manual/voiceClips";
import type { AsrError, AsrEvent } from "@/shared/asr";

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

import VoiceClipsOverlay from "./VoiceClipsOverlay";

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

const commitPhrase = async (engine: MockEngine): Promise<void> => {
  act(() => {
    engine.options.onEvent?.({
      type: "commit",
      words: [
        { text: "привет", start: 0, end: 1 },
        { text: "мир", start: 1, end: 2 },
      ],
    });
  });
  await settle();
};

describe("VoiceClipsOverlay", () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(FIXED_NOW);
    vi.clearAllMocks();
    localStorage.clear();
    history.replaceState({}, "", "/speech-recognition?debug=1");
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
    history.replaceState({}, "", "/");
  });

  it("в обычном режиме ничего не рендерит, но продолжает слушать микрофон", async () => {
    history.replaceState({}, "", "/speech-recognition");
    const { container, unmount } = render(<VoiceClipsOverlay />);

    await settle();

    expect(container.innerHTML).toBe("");
    expect(apiMocks.getSettings).toHaveBeenCalledTimes(1);
    expect(asrMocks.engines).toHaveLength(1);
    expect(asrMocks.openMicrophone).toHaveBeenCalledWith(
      undefined,
      expect.any(Function)
    );
    unmount();
  });

  it("показывает debug-панель: статус, микрофон, транскрипт, настройки, триггер и кулдаун", async () => {
    const pendingSettings = Promise.withResolvers<VoiceClipSettingsDto>();
    apiMocks.getSettings.mockReturnValueOnce(pendingSettings.promise);
    apiMocks.trigger.mockResolvedValueOnce(
      triggerResponse({ status: "ready" }, 5)
    );
    const { unmount } = render(<VoiceClipsOverlay />);

    expect(screen.getByText("Загрузка настроек…")).toBeTruthy();
    await act(async () => {
      pendingSettings.resolve(settings());
      await flush();
    });

    expect(
      screen.getByRole("complementary", {
        name: "Отладка голосовых клипов",
      })
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { level: 2, name: "Голосовые клипы" })
    ).toBeTruthy();
    expect(screen.getByText("OBS · debug")).toBeTruthy();
    expect(screen.getByText("Слушаю фразы…")).toBeTruthy();

    const select = screen.getByLabelText("Микрофон") as HTMLSelectElement;
    expect(select.value).toBe("");
    expect(
      screen.getByRole("option", { name: "Системный по умолчанию" })
    ).toBeTruthy();
    expect(screen.getByRole("option", { name: "USB Mic" })).toBeTruthy();

    const placeholder = screen.getByText("Пока ничего не распознано.");
    expect(placeholder.getAttribute("aria-live")).toBe("polite");
    const transcript = placeholder;

    expect(screen.getByText("Русский")).toBeTruthy();
    expect(screen.getByText("70")).toBeTruthy();
    expect(screen.getByText("привет мир")).toBeTruthy();
    expect(screen.getByText("Триггеров ещё не было.")).toBeTruthy();
    expect(screen.getByText("Кулдаун: не активен")).toBeTruthy();

    const engine = asrMocks.engines[0]!;
    act(() => {
      engine.options.onEvent?.({
        type: "partial",
        open: [{ text: "прив", start: 0, end: 1 }],
        tail: [],
      });
    });
    expect(transcript.textContent).toBe("прив");

    await commitPhrase(engine);

    expect(transcript.textContent).toBe("привет мир");
    expect(screen.getByText("Фраза: «привет мир»")).toBeTruthy();
    expect(screen.getByText("Статус: Готов")).toBeTruthy();
    expect(screen.getByRole("link", { name: "Открыть клип" })).toHaveAttribute(
      "href",
      "https://clips.twitch.tv/abc"
    );
    expect(
      screen.getByRole("link", { name: "Редактировать клип" })
    ).toHaveAttribute("href", "https://twitch.tv/edit");
    expect(screen.getByText("Кулдаун: 5 с")).toBeTruthy();

    act(() => {
      vi.advanceTimersByTime(1000);
    });
    expect(screen.getByText("Кулдаун: 4 с")).toBeTruthy();

    act(() => {
      vi.advanceTimersByTime(4000);
    });
    expect(screen.getByText("Кулдаун: не активен")).toBeTruthy();
    unmount();
  });

  it("показывает ошибку настроек и распознавание с английским языком без фраз", async () => {
    apiMocks.getSettings.mockRejectedValueOnce(new Error("нет связи"));
    const { unmount } = render(<VoiceClipsOverlay />);
    await settle();

    expect(screen.getByText("Ошибка настроек: нет связи")).toBeTruthy();
    expect(screen.getByText("Настройки ещё не загружены.")).toBeTruthy();

    apiMocks.getSettings.mockResolvedValueOnce(
      settings({
        phrases: [" "],
        language: "en",
        sensitivity: 40,
      })
    );
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(
      screen.getByText("Слушаю речь: фразы голосовых клипов не заданы.")
    ).toBeTruthy();
    expect(screen.getByText("English")).toBeTruthy();
    expect(screen.getByText("40")).toBeTruthy();
    expect(screen.getByText("Фразы не заданы.")).toBeTruthy();
    expect(asrMocks.engines).toHaveLength(1);
    unmount();
  });

  it("показывает ошибку опроса настроек рядом со статусом, не сбрасывая сессию", async () => {
    const { unmount } = render(<VoiceClipsOverlay />);
    await settle();
    expect(screen.getByText("Слушаю фразы…")).toBeTruthy();

    apiMocks.getSettings.mockRejectedValueOnce(new Error("сбой опроса"));
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(screen.getByText("сбой опроса")).toBeTruthy();
    expect(screen.getByText("Слушаю фразы…")).toBeTruthy();
    expect(asrMocks.engines).toHaveLength(1);

    apiMocks.getSettings.mockResolvedValueOnce(settings());
    await act(async () => {
      await vi.advanceTimersByTimeAsync(30_000);
      await flush();
    });
    expect(screen.queryByText("сбой опроса")).toBeNull();
    unmount();
  });

  it("показывает сохранённый нераспознанный микрофон и меняет устройство через список", async () => {
    localStorage.setItem("voiceClipsOverlay.microphoneId", "mic-stored");
    const { unmount } = render(<VoiceClipsOverlay />);
    await settle();

    const select = screen.getByLabelText("Микрофон") as HTMLSelectElement;
    expect(select.value).toBe("mic-stored");
    expect(screen.getByText("Сохранённый микрофон")).toBeTruthy();
    expect(asrMocks.openMicrophone).toHaveBeenLastCalledWith(
      "mic-stored",
      expect.any(Function)
    );

    fireEvent.change(select, { target: { value: "mic-2" } });
    await settle();
    expect(localStorage.getItem("voiceClipsOverlay.microphoneId")).toBe(
      "mic-2"
    );
    expect(select.value).toBe("mic-2");
    expect(screen.queryByText("Сохранённый микрофон")).toBeNull();
    expect(asrMocks.openMicrophone).toHaveBeenLastCalledWith(
      "mic-2",
      expect.any(Function)
    );
    expect(asrMocks.engines).toHaveLength(2);

    fireEvent.change(select, { target: { value: "" } });
    await settle();
    expect(localStorage.getItem("voiceClipsOverlay.microphoneId")).toBeNull();
    expect(select.value).toBe("");
    expect(asrMocks.openMicrophone).toHaveBeenLastCalledWith(
      undefined,
      expect.any(Function)
    );
    unmount();
  });

  it("показывает статусы последнего триггера: failed, creating, error и cooldown", async () => {
    const { unmount } = render(<VoiceClipsOverlay />);
    await settle();
    const engine = asrMocks.engines[0]!;

    apiMocks.trigger.mockResolvedValueOnce(
      triggerResponse(
        {
          status: "failed",
          error: "Twitch не ответил",
          clipUrl: null,
          editUrl: null,
        },
        0
      )
    );
    await commitPhrase(engine);
    expect(screen.getByText("Статус: Ошибка")).toBeTruthy();
    expect(screen.getByText("Twitch не ответил")).toBeTruthy();
    expect(screen.queryByRole("link", { name: "Открыть клип" })).toBeNull();

    apiMocks.trigger.mockResolvedValueOnce(
      triggerResponse({ status: "creating", clipUrl: null, editUrl: null }, 0)
    );
    await commitPhrase(engine);
    expect(screen.getByText("Статус: Создаётся")).toBeTruthy();
    expect(screen.queryByText("Twitch не ответил")).toBeNull();

    apiMocks.trigger.mockRejectedValueOnce(new Error("Сеть недоступна"));
    await commitPhrase(engine);
    expect(screen.getByText("Статус: Ошибка запроса")).toBeTruthy();
    expect(screen.getByText("Сеть недоступна")).toBeTruthy();

    apiMocks.trigger.mockRejectedValueOnce(
      new VoiceClipsApiError("Кулдаун ещё не истёк.", 409, {
        cooldownRemainingSeconds: 3,
      })
    );
    await commitPhrase(engine);
    expect(screen.getByText("Статус: Кулдаун")).toBeTruthy();
    expect(screen.getByText("Кулдаун ещё не истёк.")).toBeTruthy();
    expect(screen.getByText("Кулдаун: 3 с")).toBeTruthy();
    unmount();
  });

  it("показывает статус ретрая при ошибке движка", async () => {
    const { unmount } = render(<VoiceClipsOverlay />);
    await settle();
    const engine = asrMocks.engines[0]!;

    act(() => {
      engine.options.onError?.({ message: "движок упал" } as AsrError);
    });
    expect(screen.getByText("Повтор через 2 с: движок упал")).toBeTruthy();
    unmount();
  });

  it("показывает статус паузы в debug-панели и останавливает сессию", async () => {
    let isPaused = false;
    activationMocks.getSettings.mockImplementation(async () => ({
      globalCooldownSeconds: 5,
      perAlertCooldownSeconds: 30,
      transcriptWindowWords: 20,
      isPaused,
    }));
    const { unmount } = render(<VoiceClipsOverlay />);
    await settle();
    expect(screen.getByText("Слушаю фразы…")).toBeTruthy();

    isPaused = true;
    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
      await flush();
    });
    expect(screen.getByTestId("voice-clips-overlay-paused")).toBeTruthy();
    expect(screen.getByText("Распознавание речи приостановлено.")).toBeTruthy();
    expect(asrMocks.engines[0]!.dispose).toHaveBeenCalledTimes(1);
    expect(asrMocks.microphones[0]!.stop).toHaveBeenCalledTimes(1);

    isPaused = false;
    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
      await flush();
    });
    expect(screen.queryByTestId("voice-clips-overlay-paused")).toBeNull();
    expect(screen.getByText("Слушаю фразы…")).toBeTruthy();
    expect(asrMocks.engines).toHaveLength(2);
    unmount();
  });
});
