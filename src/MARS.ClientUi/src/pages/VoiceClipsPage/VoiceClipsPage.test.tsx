/* eslint-disable unicorn/no-null -- контракт API использует null для отсутствующих полей */
/* eslint-disable unicorn/consistent-function-scoping -- моки создаются рядом с vi.mock */
import {
  act,
  fireEvent,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import {
  type VoiceClipHistoryEntryDto,
  type VoiceClipNotificationTestResponse,
  VoiceClipsApiError,
  type VoiceClipSettingsDto,
} from "@/shared/api/manual/voiceClips";
import type { AsrEngineOptions, AsrEvent, AsrLoadProgress } from "@/shared/asr";
import { renderWithProviders } from "@/tests/renderWithProviders";

interface MockEngine {
  options: AsrEngineOptions;
  init: ReturnType<typeof vi.fn>;
  start: ReturnType<typeof vi.fn>;
  push: ReturnType<typeof vi.fn>;
  finish: ReturnType<typeof vi.fn>;
  dispose: ReturnType<typeof vi.fn>;
}

interface MockMicrophone {
  deviceId: string | undefined;
  stop: ReturnType<typeof vi.fn>;
  onChunk: ((chunk: Float32Array) => void) | undefined;
}

const asrMocks = vi.hoisted(() => ({
  engines: [] as MockEngine[],
  microphones: [] as MockMicrophone[],
  initImpl: async () => {},
  startImpl: async () => {},
  finishImpl: async () => {},
  decodeAudioFile: vi.fn(),
  listMicrophones: vi.fn(),
  openMicrophone: vi.fn(),
}));

const apiMocks = vi.hoisted(() => ({
  getSettings: vi.fn(),
  updateSettings: vi.fn(),
  testNotification: vi.fn(),
  trigger: vi.fn(),
  resetCooldown: vi.fn(),
  getHistory: vi.fn(),
  getHistoryEntry: vi.fn(),
}));

vi.mock("@/shared/asr", () => {
  class TinyAsrEngine {
    options: AsrEngineOptions;
    init = vi.fn(() => asrMocks.initImpl());
    start = vi.fn((language: string) => {
      void language;
      return asrMocks.startImpl();
    });
    push = vi.fn();
    finish = vi.fn(() => asrMocks.finishImpl());
    dispose = vi.fn();

    constructor(options: AsrEngineOptions) {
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

vi.mock("@/shared/api/manual/voiceClips", async importOriginal => {
  const actual =
    await importOriginal<typeof import("@/shared/api/manual/voiceClips")>();

  return {
    ...actual,
    VoiceClipsApi: class {
      getSettings = apiMocks.getSettings;
      updateSettings = apiMocks.updateSettings;
      testNotification = apiMocks.testNotification;
      trigger = apiMocks.trigger;
      resetCooldown = apiMocks.resetCooldown;
      getHistory = apiMocks.getHistory;
      getHistoryEntry = apiMocks.getHistoryEntry;
    },
  };
});

import VoiceClipsPage from "./VoiceClipsPage";

const settingsDto = (
  overrides: Partial<VoiceClipSettingsDto> = {}
): VoiceClipSettingsDto => ({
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
});

const historyEntry = (
  overrides: Partial<VoiceClipHistoryEntryDto> = {}
): VoiceClipHistoryEntryDto => ({
  id: "entry-1",
  createdAtUtc: "2026-12-28T10:00:00Z",
  phrase: "привет мир",
  source: "auto",
  status: "creating",
  twitchClipId: null,
  editUrl: null,
  clipUrl: null,
  error: null,
  ...overrides,
});

const deferred = <T,>() => Promise.withResolvers<T>();

const engineEvent = (engine: MockEngine, event: AsrEvent) => {
  act(() => {
    engine.options.onEvent?.(event);
  });
};

const progressEvent = (engine: MockEngine, progress: AsrLoadProgress) => {
  act(() => {
    engine.options.onProgress?.(progress);
  });
};

const renderPage = () => renderWithProviders(<VoiceClipsPage />);

const describedText = (element: HTMLElement): string =>
  (element.getAttribute("aria-describedby") ?? "")
    .split(" ")
    .filter(Boolean)
    .map(
      id =>
        document.querySelector(`[id="${CSS.escape(id)}"]`)?.textContent ?? ""
    )
    .join(" ");

const waitForSettings = async () => {
  await screen.findByTestId("voice-clips-settings-card");
};

const startListening = async () => {
  fireEvent.click(screen.getByRole("button", { name: "Начать прослушивание" }));
  await waitFor(() => expect(asrMocks.engines).toHaveLength(1));
  await screen.findByRole("button", { name: "Остановить прослушивание" });
  return asrMocks.engines[0];
};

describe("VoiceClipsPage", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    localStorage.clear();
    asrMocks.engines.length = 0;
    asrMocks.microphones.length = 0;
    asrMocks.initImpl = async () => {};
    asrMocks.startImpl = async () => {};
    asrMocks.finishImpl = async () => {};
    asrMocks.decodeAudioFile.mockResolvedValue(new Float32Array(640 * 3));
    asrMocks.listMicrophones.mockResolvedValue([]);
    asrMocks.openMicrophone.mockImplementation(
      async (
        deviceId: string | undefined,
        onChunk: (chunk: Float32Array) => void
      ) => {
        const stop = vi.fn();
        asrMocks.microphones.push({ deviceId, stop, onChunk });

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

    apiMocks.getSettings.mockResolvedValue(settingsDto());
    apiMocks.updateSettings.mockImplementation(async request =>
      settingsDto(request)
    );
    apiMocks.testNotification.mockResolvedValue({
      results: [
        { channel: "twitch", success: true, message: "Отправлено в чат." },
      ],
    });
    apiMocks.trigger.mockResolvedValue({
      entry: historyEntry(),
      cooldownRemainingSeconds: 60,
    });
    apiMocks.resetCooldown.mockResolvedValue(
      settingsDto({ cooldownRemainingSeconds: 0, lastAutoTriggeredAtUtc: null })
    );
    apiMocks.getHistory.mockResolvedValue([]);
    apiMocks.getHistoryEntry.mockImplementation(async (id: string) =>
      historyEntry({ id })
    );
  });

  afterEach(() => {
    vi.useRealTimers();
    localStorage.clear();
    Reflect.deleteProperty(navigator, "mediaDevices");
  });

  it("загружает настройки, историю и показывает информацию о локальном tinyasr", async () => {
    renderPage();

    expect(
      screen.getByRole("heading", { name: "Голосовые клипы", level: 1 })
    ).toBeTruthy();
    await waitForSettings();

    expect(screen.getByLabelText("Ключевые фразы")).toHaveValue("привет мир");
    expect(screen.getByLabelText("Язык распознавания")).toHaveValue("ru");
    expect(screen.getByLabelText("Кулдаун, секунд")).toHaveValue(60);
    expect(screen.getByRole("slider")).toBeTruthy();
    expect(screen.getByText("70 / 100")).toBeTruthy();
    expect(screen.getByTestId("voice-clips-cooldown-value")).toHaveTextContent(
      "Кулдаун не активен"
    );
    expect(
      await screen.findByText(
        "Клипов пока нет. Запустите прослушивание или создайте клип вручную."
      )
    ).toBeTruthy();

    expect(apiMocks.getSettings).toHaveBeenCalledTimes(1);
    expect(apiMocks.getHistory).toHaveBeenCalledWith(
      50,
      expect.objectContaining({ signal: expect.any(AbortSignal) })
    );

    const tinyAsrLink = screen.getByRole("link", { name: "tinyasr" });
    expect(tinyAsrLink).toHaveAttribute(
      "href",
      "https://github.com/dkaraush/tinyasr"
    );
    expect(tinyAsrLink).toHaveAttribute("target", "_blank");
    expect(tinyAsrLink).toHaveAttribute("rel", "noreferrer");
    expect(screen.getByText(/GPL-3\.0-or-later/)).toBeTruthy();
    expect(screen.getByText(/Аудио не отправляется на сервер/)).toBeTruthy();
  });

  it("показывает ошибку загрузки настроек и повторяет запрос", async () => {
    apiMocks.getSettings
      .mockRejectedValueOnce(new Error("Сеть недоступна"))
      .mockResolvedValue(settingsDto());

    renderPage();

    expect(
      await screen.findByText("Не удалось загрузить настройки голосовых клипов")
    ).toBeTruthy();
    expect(screen.getByText("Сеть недоступна")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Повторить" }));
    await waitForSettings();
    expect(apiMocks.getSettings).toHaveBeenCalledTimes(2);
  });

  it("показывает ошибку истории и повторяет загрузку", async () => {
    apiMocks.getHistory
      .mockRejectedValueOnce(new Error("История недоступна"))
      .mockResolvedValue([]);

    renderPage();
    await waitForSettings();

    expect(
      await screen.findByText("Не удалось загрузить историю клипов")
    ).toBeTruthy();
    expect(screen.getByText("История недоступна")).toBeTruthy();

    const historyCard = screen.getByTestId("voice-clips-history-card");
    fireEvent.click(
      within(historyCard).getByRole("button", { name: "Повторить" })
    );

    await waitFor(() => expect(apiMocks.getHistory).toHaveBeenCalledTimes(2));
    expect(
      await screen.findByText(
        "Клипов пока нет. Запустите прослушивание или создайте клип вручную."
      )
    ).toBeTruthy();
  });

  it("сохраняет настройки: нормализует фразы, применяет язык и кулдаун", async () => {
    renderPage();
    await waitForSettings();

    fireEvent.change(screen.getByLabelText("Ключевые фразы"), {
      target: { value: "  Привет мир \n\nпривет мир\n Вторая фраза " },
    });
    fireEvent.change(screen.getByLabelText("Язык распознавания"), {
      target: { value: "en" },
    });
    fireEvent.change(screen.getByLabelText("Кулдаун, секунд"), {
      target: { value: "90" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() =>
      expect(apiMocks.updateSettings).toHaveBeenCalledWith({
        phrases: ["Привет мир", "Вторая фраза"],
        language: "en",
        cooldownSeconds: 90,
        sensitivity: 70,
        notifyTwitchChat: true,
        notifyTelegram: false,
        twitchNotificationTemplate: "Клип: {clipUrl}",
        telegramNotificationTemplate: "Новый клип: {phrase}",
      })
    );
    expect(await screen.findByText("Настройки сохранены.")).toBeTruthy();
    expect(screen.getByLabelText("Ключевые фразы")).toHaveValue(
      "Привет мир\nВторая фраза"
    );
  });

  it("валидирует фразы и кулдаун до запроса", async () => {
    renderPage();
    await waitForSettings();

    fireEvent.change(screen.getByLabelText("Ключевые фразы"), {
      target: { value: "а".repeat(201) },
    });
    fireEvent.change(screen.getByLabelText("Кулдаун, секунд"), {
      target: { value: "3601" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    const errors = await screen.findByTestId("voice-clips-settings-errors");
    expect(within(errors).getByText(/не длиннее 200/)).toBeTruthy();
    expect(within(errors).getByText(/от 0 до 3600/)).toBeTruthy();
    expect(apiMocks.updateSettings).not.toHaveBeenCalled();
  });

  it("показывает и сохраняет настройки уведомлений, разрешая пустой шаблон выключенного канала", async () => {
    renderPage();
    await waitForSettings();

    const twitchCheckbox = screen.getByRole("checkbox", {
      name: "Отправлять в чат Twitch",
    });
    const telegramCheckbox = screen.getByRole("checkbox", {
      name: "Отправлять в Telegram (ЛС администраторам)",
    });
    expect(twitchCheckbox).toBeChecked();
    expect(telegramCheckbox).not.toBeChecked();
    expect(screen.getByLabelText("Шаблон для чата Twitch")).toHaveValue(
      "Клип: {clipUrl}"
    );
    expect(screen.getByLabelText("Шаблон для Telegram")).toHaveValue(
      "Новый клип: {phrase}"
    );
    expect(screen.getByText(/Telegram поддерживает HTML/)).toBeTruthy();

    fireEvent.click(twitchCheckbox);
    fireEvent.click(telegramCheckbox);
    fireEvent.change(screen.getByLabelText("Шаблон для чата Twitch"), {
      target: { value: "" },
    });
    fireEvent.change(screen.getByLabelText("Шаблон для Telegram"), {
      target: { value: "<b>{clipUrl}</b> {source} {createdAt}" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() =>
      expect(apiMocks.updateSettings).toHaveBeenCalledWith({
        phrases: ["привет мир"],
        language: "ru",
        cooldownSeconds: 60,
        sensitivity: 70,
        notifyTwitchChat: false,
        notifyTelegram: true,
        twitchNotificationTemplate: "",
        telegramNotificationTemplate: "<b>{clipUrl}</b> {source} {createdAt}",
      })
    );
    expect(await screen.findByText("Настройки сохранены.")).toBeTruthy();
  });

  it("валидирует шаблоны уведомлений до сохранения", async () => {
    renderPage();
    await waitForSettings();

    const twitchTemplate = screen.getByLabelText("Шаблон для чата Twitch");
    const telegramTemplate = screen.getByLabelText("Шаблон для Telegram");

    fireEvent.change(twitchTemplate, {
      target: { value: " ".repeat(3) },
    });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    let errors = await screen.findByTestId("voice-clips-settings-errors");
    expect(
      within(errors).getByText(
        "Шаблон для чата Twitch: заполните шаблон или отключите уведомления для этого канала."
      )
    ).toBeTruthy();
    expect(twitchTemplate).toHaveAttribute("aria-invalid", "true");
    expect(describedText(twitchTemplate)).toContain(
      "Шаблон для чата Twitch: заполните шаблон или отключите уведомления для этого канала."
    );
    expect(describedText(twitchTemplate)).toContain("Доступные переменные");
    expect(apiMocks.updateSettings).not.toHaveBeenCalled();

    fireEvent.click(
      screen.getByRole("checkbox", {
        name: "Отправлять в Telegram (ЛС администраторам)",
      })
    );
    fireEvent.change(twitchTemplate, { target: { value: "{bad}" } });
    fireEvent.change(telegramTemplate, { target: { value: "а".repeat(1001) } });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    errors = await screen.findByTestId("voice-clips-settings-errors");
    expect(
      within(errors).getByText(/неизвестные переменные \{bad\}/)
    ).toBeTruthy();
    expect(within(errors).getByText(/не длиннее 1000 символов/)).toBeTruthy();
    expect(twitchTemplate).toHaveAttribute("aria-invalid", "true");
    expect(telegramTemplate).toHaveAttribute("aria-invalid", "true");
    expect(describedText(twitchTemplate)).toContain(
      "неизвестные переменные {bad}"
    );
    expect(describedText(telegramTemplate)).toContain(
      "не длиннее 1000 символов"
    );
    expect(apiMocks.updateSettings).not.toHaveBeenCalled();
  });

  it("отправляет тестовое уведомление с текущими значениями формы без сохранения", async () => {
    apiMocks.testNotification.mockResolvedValueOnce({
      results: [
        { channel: "twitch", success: true, message: "Отправлено в чат." },
        { channel: "telegram", success: false, message: "Бот недоступен." },
      ],
    });

    renderPage();
    await waitForSettings();

    fireEvent.change(screen.getByLabelText("Шаблон для чата Twitch"), {
      target: { value: "Новый {phrase}" },
    });
    fireEvent.click(
      screen.getByRole("checkbox", {
        name: "Отправлять в Telegram (ЛС администраторам)",
      })
    );
    fireEvent.change(screen.getByLabelText("Шаблон для Telegram"), {
      target: { value: "<b>{clipId}</b>" },
    });
    fireEvent.click(
      screen.getByRole("button", { name: "Отправить тестовое уведомление" })
    );

    await waitFor(() =>
      expect(apiMocks.testNotification).toHaveBeenCalledWith({
        notifyTwitchChat: true,
        notifyTelegram: true,
        twitchNotificationTemplate: "Новый {phrase}",
        telegramNotificationTemplate: "<b>{clipId}</b>",
      })
    );
    expect(apiMocks.updateSettings).not.toHaveBeenCalled();

    const twitchResult = await screen.findByTestId(
      "voice-clips-notification-test-result-twitch"
    );
    expect(twitchResult).toHaveAttribute("role", "status");
    expect(twitchResult).toHaveTextContent("Twitch: успешно");
    expect(twitchResult).toHaveTextContent("Отправлено в чат.");

    const telegramResult = screen.getByTestId(
      "voice-clips-notification-test-result-telegram"
    );
    expect(telegramResult).toHaveAttribute("role", "alert");
    expect(telegramResult).toHaveTextContent("Telegram: ошибка");
    expect(telegramResult).toHaveTextContent("Бот недоступен.");

    expect(screen.getByLabelText("Шаблон для чата Twitch")).toHaveValue(
      "Новый {phrase}"
    );
    expect(screen.getByLabelText("Шаблон для Telegram")).toHaveValue(
      "<b>{clipId}</b>"
    );
  });

  it("не вызывает тестовое уведомление при ошибках формы или без выбранных каналов", async () => {
    renderPage();
    await waitForSettings();

    fireEvent.change(screen.getByLabelText("Шаблон для чата Twitch"), {
      target: { value: "{bad}" },
    });
    fireEvent.click(
      screen.getByRole("button", { name: "Отправить тестовое уведомление" })
    );

    const errors = await screen.findByTestId("voice-clips-settings-errors");
    expect(
      within(errors).getByText(/неизвестные переменные \{bad\}/)
    ).toBeTruthy();
    expect(apiMocks.testNotification).not.toHaveBeenCalled();

    fireEvent.click(
      screen.getByRole("checkbox", { name: "Отправлять в чат Twitch" })
    );
    fireEvent.change(screen.getByLabelText("Шаблон для чата Twitch"), {
      target: { value: "Клип: {clipUrl}" },
    });
    fireEvent.click(
      screen.getByRole("button", { name: "Отправить тестовое уведомление" })
    );

    const channelErrors = await screen.findByTestId(
      "voice-clips-settings-errors"
    );
    expect(
      within(channelErrors).getByText(
        /Выберите хотя бы один канал для тестового уведомления\./
      )
    ).toBeTruthy();
    expect(apiMocks.testNotification).not.toHaveBeenCalled();
  });

  it("показывает частичный успех и неизвестный канал в результатах тестового уведомления", async () => {
    apiMocks.testNotification.mockResolvedValueOnce({
      results: [
        { channel: "twitch", success: true, message: "Отправлено в чат." },
        { channel: "telegram", success: false, message: "Бот недоступен." },
        { channel: "sms", success: true, message: "Отправлено SMS." },
      ],
    });

    renderPage();
    await waitForSettings();
    fireEvent.click(
      screen.getByRole("button", { name: "Отправить тестовое уведомление" })
    );

    const twitchResult = await screen.findByTestId(
      "voice-clips-notification-test-result-twitch"
    );
    expect(twitchResult).toHaveAttribute("role", "status");
    expect(twitchResult).toHaveTextContent("Twitch: успешно");
    expect(twitchResult).toHaveTextContent("Отправлено в чат.");

    const telegramResult = screen.getByTestId(
      "voice-clips-notification-test-result-telegram"
    );
    expect(telegramResult).toHaveAttribute("role", "alert");
    expect(telegramResult).toHaveTextContent("Telegram: ошибка");
    expect(telegramResult).toHaveTextContent("Бот недоступен.");

    const unknownResult = screen.getByTestId(
      "voice-clips-notification-test-result-sms"
    );
    expect(unknownResult).toHaveAttribute("role", "status");
    expect(unknownResult).toHaveTextContent("Неизвестный канал (sms): успешно");
    expect(unknownResult).toHaveTextContent("Отправлено SMS.");
    expect(unknownResult).not.toHaveTextContent("Twitch");
    expect(unknownResult).not.toHaveTextContent("Telegram");
  });

  it("игнорирует устаревший успешный результат теста после изменения формы", async () => {
    const stale = deferred<VoiceClipNotificationTestResponse>();
    const fresh = deferred<VoiceClipNotificationTestResponse>();
    apiMocks.testNotification
      .mockReturnValueOnce(stale.promise)
      .mockReturnValueOnce(fresh.promise);

    renderPage();
    await waitForSettings();

    fireEvent.click(
      screen.getByRole("button", { name: "Отправить тестовое уведомление" })
    );
    expect(
      screen.getByRole("button", { name: /Отправить тестовое уведомление/ })
    ).toBeDisabled();

    fireEvent.change(screen.getByLabelText("Шаблон для чата Twitch"), {
      target: { value: "Новый {phrase}" },
    });
    const testButton = screen.getByRole("button", {
      name: "Отправить тестовое уведомление",
    });
    expect(testButton).not.toBeDisabled();
    expect(
      screen.getByRole("button", { name: "Сохранить" })
    ).not.toBeDisabled();

    fireEvent.click(testButton);
    expect(apiMocks.testNotification).toHaveBeenCalledTimes(2);
    expect(apiMocks.testNotification).toHaveBeenLastCalledWith({
      notifyTwitchChat: true,
      notifyTelegram: false,
      twitchNotificationTemplate: "Новый {phrase}",
      telegramNotificationTemplate: "Новый клип: {phrase}",
    });
    expect(
      screen.getByRole("button", { name: /Отправить тестовое уведомление/ })
    ).toBeDisabled();

    await act(async () => {
      stale.resolve({
        results: [
          { channel: "twitch", success: true, message: "Старый результат." },
        ],
      });
    });
    expect(
      screen.queryByTestId("voice-clips-notification-test-results")
    ).toBeNull();
    expect(
      screen.getByRole("button", { name: /Отправить тестовое уведомление/ })
    ).toBeDisabled();

    await act(async () => {
      fresh.resolve({
        results: [
          { channel: "twitch", success: true, message: "Новый результат." },
        ],
      });
    });
    const result = await screen.findByTestId(
      "voice-clips-notification-test-result-twitch"
    );
    expect(result).toHaveTextContent("Новый результат.");
    expect(
      screen.getByRole("button", { name: "Отправить тестовое уведомление" })
    ).not.toBeDisabled();
  });

  it("игнорирует устаревшую ошибку теста после изменения формы", async () => {
    const stale = deferred<VoiceClipNotificationTestResponse>();
    apiMocks.testNotification.mockReturnValueOnce(stale.promise);

    renderPage();
    await waitForSettings();

    fireEvent.click(
      screen.getByRole("button", { name: "Отправить тестовое уведомление" })
    );
    fireEvent.click(
      screen.getByRole("checkbox", { name: "Отправлять в чат Twitch" })
    );
    expect(
      screen.getByRole("button", { name: "Отправить тестовое уведомление" })
    ).not.toBeDisabled();

    await act(async () => {
      stale.reject(new VoiceClipsApiError("Старая ошибка.", 500, {}));
    });

    expect(
      screen.queryByTestId("voice-clips-notification-test-error")
    ).toBeNull();
    expect(screen.queryByText("Старая ошибка.")).toBeNull();
    expect(
      screen.getByRole("button", { name: "Отправить тестовое уведомление" })
    ).not.toBeDisabled();
  });

  it("показывает ошибку API тестового уведомления и состояние загрузки", async () => {
    const pending = deferred<VoiceClipNotificationTestResponse>();
    apiMocks.testNotification.mockReturnValueOnce(pending.promise);

    renderPage();
    await waitForSettings();

    fireEvent.click(
      screen.getByRole("button", { name: "Отправить тестовое уведомление" })
    );

    const testButton = screen.getByRole("button", {
      name: /Отправить тестовое уведомление/,
    });
    expect(testButton).toBeDisabled();
    expect(
      screen.getByRole("button", { name: "Сохранить" })
    ).not.toBeDisabled();

    await act(async () => {
      pending.reject(new VoiceClipsApiError("Сервис недоступен.", 500, {}));
    });

    const errorAlert = await screen.findByTestId(
      "voice-clips-notification-test-error"
    );
    expect(errorAlert).toHaveAttribute("role", "alert");
    expect(errorAlert).toHaveTextContent("Сервис недоступен.");
    expect(
      screen.getByRole("button", { name: "Отправить тестовое уведомление" })
    ).not.toBeDisabled();
  });

  it("блокирует сохранение на время запроса и показывает ошибку сервера", async () => {
    const pending = deferred<VoiceClipSettingsDto>();
    apiMocks.updateSettings.mockReturnValueOnce(pending.promise);

    renderPage();
    await waitForSettings();

    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    const saveButton = screen.getByRole("button", { name: /Сохранить/ });
    expect(saveButton).toBeDisabled();

    await act(async () => {
      pending.resolve(settingsDto({ phrases: ["новая фраза"] }));
    });
    expect(await screen.findByText("Настройки сохранены.")).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Сохранить" })
    ).not.toBeDisabled();

    apiMocks.updateSettings.mockRejectedValueOnce(
      new VoiceClipsApiError("Сервер отклонил фразы.", 400, {
        error: "Сервер отклонил фразы.",
      })
    );
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));
    expect(await screen.findByText("Сервер отклонил фразы.")).toBeTruthy();
  });

  it("показывает остаток кулдауна, сбрасывает его и сообщает об ошибке", async () => {
    apiMocks.getSettings.mockResolvedValue(
      settingsDto({ cooldownRemainingSeconds: 30 })
    );

    renderPage();
    await waitForSettings();

    expect(screen.getByTestId("voice-clips-cooldown-value")).toHaveTextContent(
      "Осталось: 30 с (настроено 60 с)"
    );

    fireEvent.click(screen.getByRole("button", { name: "Сбросить КД" }));

    await waitFor(() =>
      expect(apiMocks.resetCooldown).toHaveBeenCalledTimes(1)
    );
    expect(await screen.findByText("Кулдаун сброшен.")).toBeTruthy();
    expect(screen.getByTestId("voice-clips-cooldown-value")).toHaveTextContent(
      "Кулдаун не активен"
    );

    apiMocks.resetCooldown.mockRejectedValueOnce(new Error("Сброс не удался"));
    fireEvent.click(screen.getByRole("button", { name: "Сбросить КД" }));
    expect(await screen.findByText("Сброс не удался")).toBeTruthy();
  });

  it("создаёт ручной клип, добавляет запись в историю и опрашивает до ready", async () => {
    const poll = deferred<VoiceClipHistoryEntryDto>();
    apiMocks.trigger.mockResolvedValueOnce({
      entry: historyEntry({
        id: "manual-1",
        phrase: "Ручной клип",
        source: "manual",
        status: "creating",
        editUrl: "https://clips.twitch.tv/edit/manual-1",
      }),
      cooldownRemainingSeconds: 0,
    });
    apiMocks.getHistoryEntry.mockReturnValueOnce(poll.promise);

    renderPage();
    await waitForSettings();

    fireEvent.click(screen.getByRole("button", { name: "Сделать клип" }));

    await waitFor(() =>
      expect(apiMocks.trigger).toHaveBeenCalledWith({
        phrase: "Ручной клип",
        source: "manual",
      })
    );
    expect(await screen.findByText("Клип создаётся на Twitch…")).toBeTruthy();
    expect(screen.getByTestId("voice-clips-cooldown-value")).toHaveTextContent(
      "Кулдаун не активен"
    );

    const historyCard = screen.getByTestId("voice-clips-history-card");
    expect(await within(historyCard).findByText("Ручной клип")).toBeTruthy();
    expect(within(historyCard).getByText("Вручную")).toBeTruthy();
    expect(within(historyCard).getByText("Создаётся")).toBeTruthy();
    expect(
      within(historyCard).getByRole("link", { name: "Редактировать" })
    ).toHaveAttribute("href", "https://clips.twitch.tv/edit/manual-1");

    await act(async () => {
      poll.resolve(
        historyEntry({
          id: "manual-1",
          phrase: "Ручной клип",
          source: "manual",
          status: "ready",
          clipUrl: "https://clips.twitch.tv/manual-1",
          editUrl: "https://clips.twitch.tv/edit/manual-1",
          twitchClipId: "manual-1",
        })
      );
    });

    expect(await within(historyCard).findByText("Готов")).toBeTruthy();
    const clipLink = within(historyCard).getByRole("link", {
      name: "Открыть клип",
    });
    expect(clipLink).toHaveAttribute(
      "href",
      "https://clips.twitch.tv/manual-1"
    );
    expect(clipLink).toHaveAttribute("target", "_blank");
    expect(clipLink).toHaveAttribute("rel", "noreferrer");
  });

  it("показывает ошибку ручного клипа", async () => {
    apiMocks.trigger.mockRejectedValueOnce(new Error("Twitch недоступен"));

    renderPage();
    await waitForSettings();
    fireEvent.click(screen.getByRole("button", { name: "Сделать клип" }));

    expect(await screen.findByText("Twitch недоступен")).toBeTruthy();
  });

  it("показывает загрузку модели, транскрипт и авто-триггер по совпадению", async () => {
    const init = deferred<void>();
    asrMocks.initImpl = () => init.promise;
    apiMocks.trigger.mockResolvedValueOnce({
      entry: historyEntry({ phrase: "привет мир", status: "creating" }),
      cooldownRemainingSeconds: 60,
    });

    renderPage();
    await waitForSettings();

    fireEvent.click(
      screen.getByRole("button", { name: "Начать прослушивание" })
    );
    await waitFor(() => expect(asrMocks.engines).toHaveLength(1));
    const engine = asrMocks.engines[0];
    expect(screen.getByTestId("voice-clips-status")).toHaveTextContent(
      "Загрузка модели распознавания…"
    );

    progressEvent(engine, { phase: "model", loadedBytes: 50, totalBytes: 100 });
    expect(screen.getByText("Загрузка языковой модели: 50%")).toBeTruthy();

    await act(async () => {
      init.resolve();
    });

    await waitFor(() =>
      expect(screen.getByTestId("voice-clips-status")).toHaveTextContent(
        "Слушаю фразы…"
      )
    );
    expect(engine.start).toHaveBeenCalledWith("ru");
    expect(asrMocks.openMicrophone).toHaveBeenCalledWith(
      undefined,
      expect.any(Function)
    );

    engineEvent(engine, {
      type: "partial",
      open: [{ text: "при", start: 0, end: 0 }],
      tail: [],
    });
    expect(screen.getByTestId("voice-clips-transcript")).toHaveTextContent(
      "при"
    );

    engineEvent(engine, {
      type: "commit",
      words: [{ text: "привет", start: 0, end: 0 }],
    });
    expect(apiMocks.trigger).not.toHaveBeenCalled();

    engineEvent(engine, {
      type: "commit",
      words: [{ text: "мир", start: 0, end: 0 }],
    });

    await waitFor(() =>
      expect(apiMocks.trigger).toHaveBeenCalledWith({
        phrase: "привет мир",
        source: "auto",
      })
    );
    expect(
      await screen.findByText("Клип создаётся по фразе «привет мир».")
    ).toBeTruthy();
    expect(screen.getByTestId("voice-clips-cooldown-value")).toHaveTextContent(
      "Осталось: 1:00"
    );
    expect(
      screen.getByTestId("voice-clips-transcript").querySelectorAll("mark")
        .length
    ).toBeGreaterThan(0);

    engineEvent(engine, {
      type: "commit",
      words: [{ text: "привет", start: 0, end: 0 }],
    });
    engineEvent(engine, {
      type: "commit",
      words: [{ text: "мир", start: 0, end: 0 }],
    });
    expect(apiMocks.trigger).toHaveBeenCalledTimes(1);
  });

  it("не запускает прослушивание без фраз и показывает предупреждение", async () => {
    apiMocks.getSettings.mockResolvedValue(settingsDto({ phrases: [] }));

    renderPage();
    await waitForSettings();

    expect(
      screen.getByTestId("voice-clips-empty-phrases-warning")
    ).toHaveTextContent("Ключевые фразы не заданы");

    fireEvent.click(
      screen.getByRole("button", { name: "Начать прослушивание" })
    );

    expect(
      await screen.findByText(/не задано ни одной ключевой фразы/)
    ).toBeTruthy();
    expect(asrMocks.engines).toHaveLength(0);
    expect(asrMocks.openMicrophone).not.toHaveBeenCalled();
  });

  it("обрабатывает 409 кулдауна и обновляет остаток", async () => {
    apiMocks.trigger.mockRejectedValueOnce(
      new VoiceClipsApiError("Кулдаун ещё не истёк.", 409, {
        error: "cooldown",
        cooldownRemainingSeconds: 25,
        message: "Кулдаун ещё не истёк.",
      })
    );

    renderPage();
    await waitForSettings();
    const engine = await startListening();

    engineEvent(engine, {
      type: "commit",
      words: [
        { text: "привет", start: 0, end: 0 },
        { text: "мир", start: 0, end: 0 },
      ],
    });

    expect(await screen.findByText("Кулдаун ещё не истёк.")).toBeTruthy();
    expect(screen.getByTestId("voice-clips-cooldown-value")).toHaveTextContent(
      "Осталось: 25 с"
    );
    expect(
      screen.getByTestId("voice-clips-history-card")
    ).not.toHaveTextContent("привет мир");
  });

  it("не запускает параллельные авто-триггеры, пока запрос в полёте", async () => {
    apiMocks.getSettings.mockResolvedValue(
      settingsDto({ phrases: ["привет мир", "вторая фраза"] })
    );
    const pending = deferred<{
      entry: VoiceClipHistoryEntryDto;
      cooldownRemainingSeconds: number;
    }>();
    apiMocks.trigger.mockReturnValueOnce(pending.promise);

    renderPage();
    await waitForSettings();
    const engine = await startListening();

    engineEvent(engine, {
      type: "commit",
      words: [
        { text: "привет", start: 0, end: 0 },
        { text: "мир", start: 0, end: 0 },
      ],
    });
    engineEvent(engine, {
      type: "commit",
      words: [
        { text: "вторая", start: 0, end: 0 },
        { text: "фраза", start: 0, end: 0 },
      ],
    });

    expect(apiMocks.trigger).toHaveBeenCalledTimes(1);

    await act(async () => {
      pending.resolve({
        entry: historyEntry({ phrase: "привет мир" }),
        cooldownRemainingSeconds: 60,
      });
    });
    expect(
      await screen.findByText("Клип создаётся по фразе «привет мир».")
    ).toBeTruthy();
    expect(apiMocks.trigger).toHaveBeenCalledTimes(1);
  });

  it("останавливает микрофон и движок при переключении режима", async () => {
    asrMocks.listMicrophones.mockResolvedValue([
      { deviceId: "mic-2", label: "USB Mic" },
    ]);

    renderPage();
    await waitForSettings();
    const engine = await startListening();

    const micSelect = screen.getByLabelText("Микрофон");
    expect(micSelect).toBeDisabled();
    expect(await screen.findByRole("option", { name: "USB Mic" })).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Проверка" }));

    expect(asrMocks.microphones[0].stop).toHaveBeenCalledTimes(1);
    expect(engine.finish).toHaveBeenCalled();
    expect(engine.dispose).toHaveBeenCalled();
    expect(screen.getByTestId("voice-clips-status")).toHaveTextContent(
      "Готово к проверке."
    );
    expect(screen.getByTestId("voice-clips-check-panel")).toBeInTheDocument();
    expect(micSelect).not.toBeDisabled();
    expect(screen.getByRole("button", { name: "Начать запись" })).toBeTruthy();
  });

  it("показывает ошибку микрофона и освобождает движок", async () => {
    asrMocks.openMicrophone.mockRejectedValueOnce(
      new Error(
        "Нет доступа к микрофону. Разрешите использование микрофона в настройках браузера."
      )
    );

    renderPage();
    await waitForSettings();
    fireEvent.click(
      screen.getByRole("button", { name: "Начать прослушивание" })
    );

    expect(
      await screen.findByText(
        "Нет доступа к микрофону. Разрешите использование микрофона в настройках браузера."
      )
    ).toBeTruthy();
    const engine = asrMocks.engines[0];
    expect(engine.dispose).toHaveBeenCalled();
    expect(screen.getByTestId("voice-clips-status")).toHaveTextContent(
      "Ошибка запуска распознавания."
    );
    expect(
      screen.getByRole("button", { name: "Начать прослушивание" })
    ).not.toBeDisabled();
  });

  it("предупреждает, если navigator.mediaDevices недоступен, и блокирует микрофон", async () => {
    Reflect.deleteProperty(navigator, "mediaDevices");

    renderPage();
    await waitForSettings();

    expect(
      screen.getByTestId("voice-clips-no-media-devices")
    ).toHaveTextContent("Микрофон недоступен");
    expect(
      screen.getByRole("button", { name: "Начать прослушивание" })
    ).toBeDisabled();

    fireEvent.click(screen.getByRole("button", { name: "Проверка" }));
    expect(
      screen.getByRole("button", { name: "Начать запись" })
    ).toBeDisabled();
    expect(screen.getByLabelText("Микрофон")).toBeDisabled();
  });

  it("хранит выбранный микрофон в localStorage и обновляет список после разрешения", async () => {
    localStorage.setItem("voiceClips.microphoneId", "mic-2");
    asrMocks.listMicrophones.mockResolvedValue([
      { deviceId: "mic-2", label: "USB Mic" },
      { deviceId: "mic-3", label: "Встроенный" },
    ]);

    renderPage();
    await waitForSettings();

    const micSelect = screen.getByLabelText("Микрофон");
    expect(micSelect).toHaveValue("mic-2");
    expect(
      screen.getByRole("option", { name: "Сохранённый микрофон" })
    ).toBeTruthy();

    await startListening();
    expect(asrMocks.openMicrophone).toHaveBeenCalledWith(
      "mic-2",
      expect.any(Function)
    );
    expect(await screen.findByRole("option", { name: "USB Mic" })).toBeTruthy();

    fireEvent.click(
      screen.getByRole("button", { name: "Остановить прослушивание" })
    );
    expect(micSelect).not.toBeDisabled();

    fireEvent.change(micSelect, { target: { value: "mic-3" } });
    expect(localStorage.getItem("voiceClips.microphoneId")).toBe("mic-3");
  });

  it("применяет новые фразы и чувствительность к активному прослушиванию", async () => {
    apiMocks.getSettings.mockResolvedValue(
      settingsDto({ phrases: ["старая фраза"], sensitivity: 0 })
    );

    renderPage();
    await waitForSettings();
    const engine = await startListening();

    fireEvent.change(screen.getByLabelText("Ключевые фразы"), {
      target: { value: "привет" },
    });
    const slider = screen.getByRole("slider");
    fireEvent.keyDown(slider, { key: "End", keyCode: 35, which: 35 });
    expect(screen.getByText("100 / 100")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));
    await waitFor(() =>
      expect(apiMocks.updateSettings).toHaveBeenCalledWith({
        phrases: ["привет"],
        language: "ru",
        cooldownSeconds: 60,
        sensitivity: 100,
        notifyTwitchChat: true,
        notifyTelegram: false,
        twitchNotificationTemplate: "Клип: {clipUrl}",
        telegramNotificationTemplate: "Новый клип: {phrase}",
      })
    );
    await screen.findByText("Настройки сохранены.");

    expect(engine.dispose).not.toHaveBeenCalled();
    expect(screen.getByTestId("voice-clips-status")).toHaveTextContent(
      "Слушаю фразы…"
    );

    engineEvent(engine, {
      type: "commit",
      words: [{ text: "приве", start: 0, end: 0 }],
    });

    await waitFor(() =>
      expect(apiMocks.trigger).toHaveBeenCalledWith({
        phrase: "привет",
        source: "auto",
      })
    );
  });

  it("останавливает прослушивание при смене языка и просит запустить заново", async () => {
    renderPage();
    await waitForSettings();
    const engine = await startListening();

    fireEvent.change(screen.getByLabelText("Язык распознавания"), {
      target: { value: "en" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Сохранить" }));

    await waitFor(() =>
      expect(apiMocks.updateSettings).toHaveBeenCalledWith(
        expect.objectContaining({ language: "en" })
      )
    );
    await waitFor(() => expect(engine.dispose).toHaveBeenCalled());
    expect(asrMocks.microphones[0].stop).toHaveBeenCalled();
    expect(
      await screen.findByText(
        "Язык распознавания изменён. Активное распознавание остановлено — запустите его заново."
      )
    ).toBeTruthy();
    expect(screen.getByTestId("voice-clips-status")).toHaveTextContent(
      "Остановлено: язык распознавания изменён."
    );
    expect(
      screen.getByRole("button", { name: "Начать прослушивание" })
    ).toBeTruthy();
  });

  it("в режиме проверки записывает и подсвечивает фразы без создания клипа", async () => {
    renderPage();
    await waitForSettings();

    fireEvent.click(screen.getByRole("button", { name: "Проверка" }));
    fireEvent.click(screen.getByRole("button", { name: "Начать запись" }));

    await waitFor(() => expect(asrMocks.engines).toHaveLength(1));
    const engine = asrMocks.engines[0];
    await waitFor(() =>
      expect(screen.getByTestId("voice-clips-status")).toHaveTextContent(
        "Идёт запись…"
      )
    );

    engineEvent(engine, {
      type: "commit",
      words: [
        { text: "привет", start: 0, end: 0 },
        { text: "мир", start: 0, end: 0 },
      ],
    });

    const transcript = screen.getByTestId("voice-clips-transcript");
    expect(transcript.querySelectorAll("mark").length).toBeGreaterThan(0);
    expect(screen.getByTestId("voice-clips-match-count")).toHaveTextContent(
      "Найдено совпадений: 1"
    );
    expect(apiMocks.trigger).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Остановить запись" }));

    expect(asrMocks.microphones[0].stop).toHaveBeenCalled();
    expect(engine.finish).toHaveBeenCalled();
    expect(engine.dispose).toHaveBeenCalled();
    expect(screen.getByTestId("voice-clips-status")).toHaveTextContent(
      "Запись остановлена."
    );
    expect(transcript.querySelectorAll("mark").length).toBeGreaterThan(0);
    expect(apiMocks.trigger).not.toHaveBeenCalled();
  });

  it("обрабатывает загруженный файл порциями и подсвечивает фразы без /trigger", async () => {
    const decode = deferred<Float32Array>();
    asrMocks.decodeAudioFile.mockReturnValueOnce(decode.promise);

    renderPage();
    await waitForSettings();
    fireEvent.click(screen.getByRole("button", { name: "Проверка" }));

    const file = new File(["audio"], "sample.wav", { type: "audio/wav" });
    fireEvent.change(screen.getByLabelText("Аудио или видео файл"), {
      target: { files: [file] },
    });

    expect(screen.getByTestId("voice-clips-status")).toHaveTextContent(
      "Обработка файла…"
    );
    expect(screen.getByText("Обработка файла… 0%")).toBeTruthy();

    await act(async () => {
      decode.resolve(new Float32Array(16_100));
    });

    await waitFor(() => expect(asrMocks.engines).toHaveLength(1));
    const engine = asrMocks.engines[0];

    engineEvent(engine, {
      type: "commit",
      words: [
        { text: "привет", start: 0, end: 0 },
        { text: "мир", start: 0, end: 0 },
      ],
    });

    await waitFor(
      () =>
        expect(screen.getByTestId("voice-clips-status")).toHaveTextContent(
          "Файл обработан."
        ),
      { timeout: 3000 }
    );

    expect(asrMocks.decodeAudioFile).toHaveBeenCalledWith(file);
    expect(engine.start).toHaveBeenCalledWith("ru");
    expect(engine.push).toHaveBeenCalledTimes(2);
    const pushedSamples = engine.push.mock.calls.reduce(
      (total, call) => total + (call[0] as Float32Array).length,
      0
    );
    expect(pushedSamples).toBe(16_100);
    expect(engine.finish).toHaveBeenCalled();
    expect(engine.dispose).toHaveBeenCalled();
    expect(apiMocks.trigger).not.toHaveBeenCalled();
    expect(
      screen.getByTestId("voice-clips-transcript").querySelectorAll("mark")
        .length
    ).toBeGreaterThan(0);
  });

  it("показывает ошибку декодирования файла", async () => {
    asrMocks.decodeAudioFile.mockRejectedValueOnce(
      new Error(
        "Не удалось декодировать аудио или видео из файла. Проверьте формат файла."
      )
    );

    renderPage();
    await waitForSettings();
    fireEvent.click(screen.getByRole("button", { name: "Проверка" }));

    const file = new File(["broken"], "broken.bin", {
      type: "application/octet-stream",
    });
    fireEvent.change(screen.getByLabelText("Аудио или видео файл"), {
      target: { files: [file] },
    });

    expect(
      await screen.findByText(
        "Не удалось декодировать аудио или видео из файла. Проверьте формат файла."
      )
    ).toBeTruthy();
    expect(screen.getByTestId("voice-clips-status")).toHaveTextContent(
      "Ошибка обработки файла."
    );
    expect(asrMocks.engines).toHaveLength(0);
    expect(apiMocks.trigger).not.toHaveBeenCalled();
  });

  it("показывает историю со статусами, ошибками, ссылками и обновляет её по кнопке", async () => {
    const ready = historyEntry({
      id: "ready-1",
      createdAtUtc: "2026-12-28T10:00:00Z",
      phrase: "привет мир",
      source: "auto",
      status: "ready",
      twitchClipId: "clip-1",
      clipUrl: "https://clips.twitch.tv/clip-1",
      editUrl: "https://clips.twitch.tv/edit/clip-1",
    });
    const failed = historyEntry({
      id: "failed-1",
      createdAtUtc: "2026-12-28T10:01:00Z",
      phrase: "Ручной клип",
      source: "manual",
      status: "failed",
      error: "Twitch не в эфире.",
    });
    apiMocks.getHistory
      .mockResolvedValueOnce([ready])
      .mockResolvedValueOnce([failed, ready]);

    renderPage();
    await waitForSettings();

    const historyCard = await screen.findByTestId("voice-clips-history-card");
    expect(await within(historyCard).findByText("привет мир")).toBeTruthy();
    expect(within(historyCard).getByText("Голос")).toBeTruthy();
    expect(within(historyCard).getByText("Готов")).toBeTruthy();
    const clipLink = within(historyCard).getByRole("link", {
      name: "Открыть клип",
    });
    expect(clipLink).toHaveAttribute("href", "https://clips.twitch.tv/clip-1");
    expect(clipLink).toHaveAttribute("target", "_blank");
    expect(clipLink).toHaveAttribute("rel", "noreferrer");
    expect(
      within(historyCard).getByRole("link", { name: "Редактировать" })
    ).toHaveAttribute("href", "https://clips.twitch.tv/edit/clip-1");
    expect(
      historyCard.querySelector('time[datetime="2026-12-28T10:00:00Z"]')
    ).not.toBeNull();

    fireEvent.click(
      within(historyCard).getByRole("button", { name: "Обновить" })
    );

    expect(await within(historyCard).findByText("Ручной клип")).toBeTruthy();
    expect(within(historyCard).getByText("Ошибка")).toBeTruthy();
    expect(within(historyCard).getByText("Twitch не в эфире.")).toBeTruthy();
    expect(within(historyCard).getByText("Вручную")).toBeTruthy();
    expect(apiMocks.getHistory).toHaveBeenCalledTimes(2);
  });

  it("очищает микрофон и движок при размонтировании", async () => {
    const { unmount } = renderPage();
    await waitForSettings();
    const engine = await startListening();

    unmount();

    expect(asrMocks.microphones[0].stop).toHaveBeenCalledTimes(1);
    expect(engine.finish).toHaveBeenCalled();
    expect(engine.dispose).toHaveBeenCalled();
  });

  it("отменяет запуск при размонтировании во время загрузки модели", async () => {
    const init = deferred<void>();
    asrMocks.initImpl = () => init.promise;

    const { unmount } = renderPage();
    await waitForSettings();
    fireEvent.click(
      screen.getByRole("button", { name: "Начать прослушивание" })
    );
    await waitFor(() => expect(asrMocks.engines).toHaveLength(1));
    const engine = asrMocks.engines[0];

    unmount();
    expect(engine.dispose).toHaveBeenCalled();

    await act(async () => {
      init.resolve();
      await Promise.resolve();
    });

    expect(engine.start).not.toHaveBeenCalled();
    expect(asrMocks.openMicrophone).not.toHaveBeenCalled();
  });

  it("показывает не-Error ошибку загрузки настроек", async () => {
    apiMocks.getSettings.mockRejectedValueOnce("boom");

    renderPage();

    expect(
      await screen.findByText("Не удалось загрузить настройки голосовых клипов")
    ).toBeTruthy();
    expect(screen.getByText("boom")).toBeTruthy();
  });

  it("показывает ошибку авто-триггера и создаёт ручной клип со статусами failed и ready", async () => {
    apiMocks.trigger
      .mockRejectedValueOnce(new Error("Twitch недоступен"))
      .mockResolvedValueOnce({
        entry: historyEntry({ status: "failed", error: null }),
        cooldownRemainingSeconds: 0,
      })
      .mockResolvedValueOnce({
        entry: historyEntry({ status: "ready" }),
        cooldownRemainingSeconds: 0,
      });

    renderPage();
    await waitForSettings();
    const engine = await startListening();

    engineEvent(engine, {
      type: "commit",
      words: [
        { text: "привет", start: 0, end: 0 },
        { text: "мир", start: 0, end: 0 },
      ],
    });
    expect(await screen.findByText("Twitch недоступен")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Сделать клип" }));
    expect(
      await screen.findByText("Twitch не создал клип: неизвестная ошибка.")
    ).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Сделать клип" }));
    expect(await screen.findByText("Клип готов.")).toBeTruthy();
  });

  it("показывает неизвестные статус и источник в истории", async () => {
    apiMocks.getHistory.mockResolvedValueOnce([
      historyEntry({ status: "queued", source: "custom" }),
    ]);

    renderPage();
    await waitForSettings();
    const historyCard = await screen.findByTestId("voice-clips-history-card");

    expect(await within(historyCard).findByText("queued")).toBeTruthy();
    expect(within(historyCard).getByText("custom")).toBeTruthy();
  });

  it("игнорирует повторный submit настроек во время сохранения", async () => {
    const pending = deferred<VoiceClipSettingsDto>();
    apiMocks.updateSettings.mockReturnValueOnce(pending.promise);

    renderPage();
    await waitForSettings();
    const form = screen.getByLabelText("Ключевые фразы").closest("form");
    expect(form).not.toBeNull();

    fireEvent.submit(form!);
    expect(apiMocks.updateSettings).toHaveBeenCalledTimes(1);
    fireEvent.submit(form!);
    expect(apiMocks.updateSettings).toHaveBeenCalledTimes(1);

    await act(async () => {
      pending.resolve(settingsDto());
    });
    expect(await screen.findByText("Настройки сохранены.")).toBeTruthy();
  });

  it("не обновляет настройки и авто-триггер после размонтирования", async () => {
    const pendingSettings = deferred<VoiceClipSettingsDto>();
    apiMocks.getSettings.mockReturnValueOnce(pendingSettings.promise);
    const first = renderPage();
    await waitFor(() => expect(apiMocks.getSettings).toHaveBeenCalledTimes(1));
    first.unmount();
    await act(async () => {
      pendingSettings.resolve(settingsDto());
      await Promise.resolve();
    });

    const rejectedSettings = deferred<VoiceClipSettingsDto>();
    apiMocks.getSettings.mockReturnValueOnce(rejectedSettings.promise);
    const second = renderPage();
    await waitFor(() => expect(apiMocks.getSettings).toHaveBeenCalledTimes(2));
    second.unmount();
    await act(async () => {
      rejectedSettings.reject(new Error("late settings"));
      await Promise.resolve();
    });

    const pendingTrigger = deferred<{
      entry: VoiceClipHistoryEntryDto;
      cooldownRemainingSeconds: number;
    }>();
    apiMocks.trigger.mockReturnValueOnce(pendingTrigger.promise);
    const third = renderPage();
    await waitForSettings();
    const engine = await startListening();
    engineEvent(engine, {
      type: "commit",
      words: [
        { text: "привет", start: 0, end: 0 },
        { text: "мир", start: 0, end: 0 },
      ],
    });
    await waitFor(() => expect(apiMocks.trigger).toHaveBeenCalledTimes(1));
    third.unmount();
    await act(async () => {
      pendingTrigger.resolve({
        entry: historyEntry(),
        cooldownRemainingSeconds: 10,
      });
      await Promise.resolve();
    });

    const rejectedTrigger = deferred<{
      entry: VoiceClipHistoryEntryDto;
      cooldownRemainingSeconds: number;
    }>();
    apiMocks.trigger.mockReturnValueOnce(rejectedTrigger.promise);
    asrMocks.engines.length = 0;
    asrMocks.microphones.length = 0;
    const fourth = renderPage();
    await waitForSettings();
    const engine2 = await startListening();
    engineEvent(engine2, {
      type: "commit",
      words: [
        { text: "привет", start: 0, end: 0 },
        { text: "мир", start: 0, end: 0 },
      ],
    });
    await waitFor(() => expect(apiMocks.trigger).toHaveBeenCalledTimes(2));
    fourth.unmount();
    await act(async () => {
      rejectedTrigger.reject(new Error("late trigger"));
      await Promise.resolve();
    });
  });
});
