/* eslint-disable unicorn/no-null -- контракт API использует null для отсутствующих полей */
import { describe, expect, it, vi } from "vitest";

import type { AsrEvent } from "@/shared/asr";

import {
  applyAsrEvent,
  cooldownDeadlineFromSettings,
  deadlineFromRemainingSeconds,
  EMPTY_TRANSCRIPT,
  formatDateTime,
  formatDuration,
  formatLoadProgress,
  hasMediaDevices,
  isTranscriptEmpty,
  normalizePhrasesForDisplay,
  parsePhrasesInput,
  progressPhaseLabel,
  readStoredMicrophoneId,
  settingsToForm,
  storeMicrophoneId,
  transcriptWords,
  validateNotificationTemplate,
  validateSettingsForm,
  voiceClipSourceLabel,
  voiceClipStatusLabel,
} from "./voiceClipsUi";

const word = (text: string) => ({ text, start: 0, end: 0 });

describe("parsePhrasesInput", () => {
  it("убирает пробелы, пустые строки и дубли без учёта регистра", () => {
    const result = parsePhrasesInput(
      "  Привет мир \n\nпривет мир\n  Вторая фраза  \n"
    );

    expect(result).toEqual({
      phrases: ["Привет мир", "Вторая фраза"],
      errors: [],
    });
  });

  it("запрещает больше 50 фраз и фразы длиннее 200 символов", () => {
    const many = Array.from({ length: 51 }, (_, index) => `фраза ${index}`);
    expect(parsePhrasesInput(many.join("\n")).errors.join(" ")).toMatch(
      /не более 50/
    );
    expect(parsePhrasesInput("а".repeat(201)).errors.join(" ")).toMatch(
      /не длиннее 200/
    );
  });
});

describe("validateSettingsForm", () => {
  it("формирует запрос из валидной формы", () => {
    const result = validateSettingsForm({
      phrasesText: " раз \n\nРАЗ \n два ",
      language: "en",
      cooldownSeconds: 90,
      sensitivity: 80,
      notifyTwitchChat: true,
      notifyTelegram: false,
      twitchNotificationTemplate: "Клип: {clipUrl}",
      telegramNotificationTemplate: "",
    });

    expect(result.errors).toEqual([]);
    expect(result.request).toEqual({
      phrases: ["раз", "два"],
      language: "en",
      cooldownSeconds: 90,
      sensitivity: 80,
      notifyTwitchChat: true,
      notifyTelegram: false,
      twitchNotificationTemplate: "Клип: {clipUrl}",
      telegramNotificationTemplate: "",
    });
  });

  it("отклоняет недопустимый кулдаун и чувствительность", () => {
    const result = validateSettingsForm({
      phrasesText: "",
      language: "ru",
      cooldownSeconds: 3601,
      sensitivity: 101,
      notifyTwitchChat: false,
      notifyTelegram: false,
      twitchNotificationTemplate: "",
      telegramNotificationTemplate: "",
    });

    expect(result.request).toBeUndefined();
    expect(result.errors.join(" ")).toMatch(/Кулдаун/);
    expect(result.errors.join(" ")).toMatch(/Чувствительность/);
  });

  it("проверяет шаблоны уведомлений в форме сохранения", () => {
    const result = validateSettingsForm({
      phrasesText: "",
      language: "ru",
      cooldownSeconds: 60,
      sensitivity: 70,
      notifyTwitchChat: true,
      notifyTelegram: true,
      twitchNotificationTemplate: " ".repeat(3),
      telegramNotificationTemplate: "Привет, {unknown}!",
    });

    expect(result.request).toBeUndefined();
    expect(result.errors.join("\n")).toContain(
      "Шаблон для чата Twitch: заполните шаблон или отключите уведомления для этого канала."
    );
    expect(result.errors.join("\n")).toContain(
      "Шаблон для Telegram: неизвестные переменные {unknown}."
    );
  });
});

describe("validateNotificationTemplate", () => {
  it("разрешает пустой шаблон выключенного канала", () => {
    expect(validateNotificationTemplate("", "telegram", false)).toEqual([]);
    expect(
      validateNotificationTemplate(" ".repeat(3), "telegram", false)
    ).toEqual([]);
  });

  it("запрещает пустой или пробельный шаблон включённого канала", () => {
    expect(validateNotificationTemplate("", "twitch", true)).toEqual([
      "Шаблон для чата Twitch: заполните шаблон или отключите уведомления для этого канала.",
    ]);
    expect(validateNotificationTemplate(" \n ", "telegram", true)).toEqual([
      "Шаблон для Telegram: заполните шаблон или отключите уведомления для этого канала.",
    ]);
  });

  it("проверяет длину и все известные переменные", () => {
    const valid = "{phrase} {clipUrl} {editUrl} {clipId} {source} {createdAt}";
    expect(validateNotificationTemplate(valid, "twitch", true)).toEqual([]);
    expect(
      validateNotificationTemplate("а".repeat(1001), "telegram", false)
    ).toEqual(["Шаблон для Telegram: не длиннее 1000 символов (сейчас 1001)."]);
    expect(
      validateNotificationTemplate("а".repeat(1000), "telegram", false)
    ).toEqual([]);
  });

  it("запрещает неизвестные переменные с учётом регистра даже у выключенного канала", () => {
    expect(
      validateNotificationTemplate(
        "{Phrase} {phrase} {clipUrl} {foo} {foo}",
        "telegram",
        false
      )
    ).toEqual([
      "Шаблон для Telegram: неизвестные переменные {Phrase}, {foo}. Допустимые: {phrase}, {clipUrl}, {editUrl}, {clipId}, {source}, {createdAt}.",
    ]);
    expect(validateNotificationTemplate("{}", "twitch", false)).toEqual([
      "Шаблон для чата Twitch: неизвестные переменные {}. Допустимые: {phrase}, {clipUrl}, {editUrl}, {clipId}, {source}, {createdAt}.",
    ]);
  });
});

describe("транскрипт из событий ASR", () => {
  it("сводит commit/replace/partial/reset", () => {
    let state = EMPTY_TRANSCRIPT;
    expect(isTranscriptEmpty(state)).toBe(true);

    state = applyAsrEvent(state, { type: "commit", words: [word("Привет")] });
    state = applyAsrEvent(state, {
      type: "replace",
      words: [word("мир"), word("как")],
    });
    state = applyAsrEvent(state, {
      type: "partial",
      open: [word("дела")],
      tail: [word("друзья")],
    });

    expect(transcriptWords(state).map(item => item.text)).toEqual([
      "Привет",
      "мир",
      "как",
      "дела",
      "друзья",
    ]);

    state = applyAsrEvent(state, { type: "partial", open: [], tail: [] });
    expect(transcriptWords(state).map(item => item.text)).toEqual([
      "Привет",
      "мир",
      "как",
    ]);

    const event: AsrEvent = { type: "reset" };
    state = applyAsrEvent(state, event);
    expect(isTranscriptEmpty(state)).toBe(true);
  });
});

describe("кулдаун", () => {
  it("отсчитывает от remaining, а без него — от времени последнего триггера", () => {
    const now = Date.parse("2026-12-28T10:00:00Z");

    expect(
      cooldownDeadlineFromSettings(
        {
          cooldownRemainingSeconds: 25,
          cooldownSeconds: 60,
          lastAutoTriggeredAtUtc: "2026-12-28T09:59:35Z",
        },
        now
      )
    ).toBe(now + 25_000);

    expect(
      cooldownDeadlineFromSettings(
        {
          cooldownRemainingSeconds: 0,
          cooldownSeconds: 60,
          lastAutoTriggeredAtUtc: "2026-12-28T09:59:25Z",
        },
        now
      )
    ).toBe(now + 25_000);

    expect(
      cooldownDeadlineFromSettings(
        {
          cooldownRemainingSeconds: 0,
          cooldownSeconds: 60,
          lastAutoTriggeredAtUtc: null,
        },
        now
      )
    ).toBeUndefined();
  });

  it("форматирует длительность", () => {
    expect(formatDuration(0)).toBe("0 с");
    expect(formatDuration(45)).toBe("45 с");
    expect(formatDuration(60)).toBe("1:00");
    expect(formatDuration(125)).toBe("2:05");
  });

  it("вычисляет дедлайн из оставшихся секунд и отбрасывает некорректные значения", () => {
    expect(deadlineFromRemainingSeconds(2.2, 1000)).toBe(4000);
    expect(deadlineFromRemainingSeconds(0, 1000)).toBeUndefined();
    expect(deadlineFromRemainingSeconds(-1, 1000)).toBeUndefined();
    expect(deadlineFromRemainingSeconds(Infinity, 1000)).toBeUndefined();
  });
});

describe("форма настроек и отображение", () => {
  it("преобразует настройки в форму и подставляет русский язык по умолчанию", () => {
    expect(
      settingsToForm({
        phrases: ["раз", "два"],
        language: "en",
        cooldownSeconds: 60,
        sensitivity: 70,
        lastAutoTriggeredAtUtc: null,
        cooldownRemainingSeconds: 0,
        notifyTwitchChat: true,
        notifyTelegram: false,
        twitchNotificationTemplate: "Twitch: {phrase}",
        telegramNotificationTemplate: "Telegram: {clipUrl}",
      })
    ).toEqual({
      phrasesText: "раз\nдва",
      language: "en",
      cooldownSeconds: 60,
      sensitivity: 70,
      notifyTwitchChat: true,
      notifyTelegram: false,
      twitchNotificationTemplate: "Twitch: {phrase}",
      telegramNotificationTemplate: "Telegram: {clipUrl}",
    });

    expect(
      settingsToForm({
        phrases: [],
        language: "de" as "ru",
        cooldownSeconds: 0,
        sensitivity: 0,
        lastAutoTriggeredAtUtc: null,
        cooldownRemainingSeconds: 0,
        notifyTwitchChat: false,
        notifyTelegram: true,
        twitchNotificationTemplate: "",
        telegramNotificationTemplate: "",
      }).language
    ).toBe("ru");
  });

  it("отклоняет неподдерживаемый язык формы", () => {
    const result = validateSettingsForm({
      phrasesText: "раз",
      language: "de" as "ru",
      cooldownSeconds: 60,
      sensitivity: 70,
      notifyTwitchChat: false,
      notifyTelegram: false,
      twitchNotificationTemplate: "",
      telegramNotificationTemplate: "",
    });
    expect(result.request).toBeUndefined();
    expect(result.errors).toContain(
      "Выберите язык распознавания: русский или английский."
    );
  });

  it("нормализует фразы для отображения: trim, пустые и дубли", () => {
    expect(
      normalizePhrasesForDisplay([
        "  Привет  ",
        "",
        " ".repeat(3),
        "привет",
        "Мир",
      ])
    ).toEqual(["Привет", "Мир"]);
  });

  it("подписывает источник, статус и фазу загрузки", () => {
    expect(voiceClipSourceLabel("auto")).toBe("Голос");
    expect(voiceClipSourceLabel("manual")).toBe("Вручную");
    expect(voiceClipSourceLabel("other")).toBe("other");
    expect(voiceClipStatusLabel("creating")).toBe("Создаётся");
    expect(voiceClipStatusLabel("ready")).toBe("Готов");
    expect(voiceClipStatusLabel("failed")).toBe("Ошибка");
    expect(voiceClipStatusLabel("other")).toBe("other");
    expect(progressPhaseLabel("wasm")).toBe("Загрузка модуля распознавания");
    expect(progressPhaseLabel("vad")).toBe("Загрузка детектора речи");
    expect(progressPhaseLabel("model")).toBe("Загрузка языковой модели");
  });

  it("форматирует прогресс загрузки с процентами и без общего размера", () => {
    expect(
      formatLoadProgress({ phase: "model", loadedBytes: 50, totalBytes: 100 })
    ).toBe("Загрузка языковой модели: 50%");
    expect(
      formatLoadProgress({
        phase: "wasm",
        loadedBytes: 10,
        totalBytes: undefined,
      })
    ).toBe("Загрузка модуля распознавания…");
    expect(
      formatLoadProgress({ phase: "vad", loadedBytes: -1, totalBytes: 10 })
    ).toBe("Загрузка детектора речи…");
  });

  it("возвращает исходную строку для некорректной даты и пустой commit не меняет состояние", () => {
    expect(formatDateTime("not-a-date")).toBe("not-a-date");
    expect(formatDateTime("2026-12-28T10:00:00Z")).not.toBe(
      "2026-12-28T10:00:00Z"
    );
    const state = { ...EMPTY_TRANSCRIPT };
    expect(applyAsrEvent(state, { type: "commit", words: [] })).toBe(state);
  });

  it("считает mediaDevices недоступными без navigator", () => {
    Object.defineProperty(navigator, "mediaDevices", {
      configurable: true,
      value: {
        getUserMedia: () => {},
        enumerateDevices: () => {},
      },
    });
    expect(hasMediaDevices()).toBe(true);
    try {
      vi.stubGlobal("navigator", undefined);
      expect(hasMediaDevices()).toBe(false);
    } finally {
      vi.unstubAllGlobals();
      Reflect.deleteProperty(navigator, "mediaDevices");
    }
  });

  it("читает и сохраняет выбранный микрофон, переживая ошибки localStorage", () => {
    localStorage.clear();
    expect(readStoredMicrophoneId()).toBe("");

    storeMicrophoneId("mic-1");
    expect(readStoredMicrophoneId()).toBe("mic-1");
    storeMicrophoneId("");
    expect(readStoredMicrophoneId()).toBe("");

    const getItem = vi
      .spyOn(Storage.prototype, "getItem")
      .mockImplementation(() => {
        throw new Error("storage denied");
      });
    try {
      expect(readStoredMicrophoneId()).toBe("");
    } finally {
      getItem.mockRestore();
    }

    const setItem = vi
      .spyOn(Storage.prototype, "setItem")
      .mockImplementation(() => {
        throw new Error("storage denied");
      });
    const removeItem = vi
      .spyOn(Storage.prototype, "removeItem")
      .mockImplementation(() => {
        throw new Error("storage denied");
      });
    try {
      expect(() => storeMicrophoneId("mic-2")).not.toThrow();
      expect(() => storeMicrophoneId("")).not.toThrow();
    } finally {
      setItem.mockRestore();
      removeItem.mockRestore();
    }
  });
});
