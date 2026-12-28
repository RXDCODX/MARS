/* eslint-disable unicorn/no-null -- контракт API использует null для отсутствующих полей */
import { describe, expect, it } from "vitest";

import type { AsrEvent } from "@/shared/asr";

import {
  applyAsrEvent,
  cooldownDeadlineFromSettings,
  EMPTY_TRANSCRIPT,
  formatDuration,
  isTranscriptEmpty,
  parsePhrasesInput,
  transcriptWords,
  validateSettingsForm,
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
    });

    expect(result.errors).toEqual([]);
    expect(result.request).toEqual({
      phrases: ["раз", "два"],
      language: "en",
      cooldownSeconds: 90,
      sensitivity: 80,
    });
  });

  it("отклоняет недопустимый кулдаун и чувствительность", () => {
    const result = validateSettingsForm({
      phrasesText: "",
      language: "ru",
      cooldownSeconds: 3601,
      sensitivity: 101,
    });

    expect(result.request).toBeUndefined();
    expect(result.errors.join(" ")).toMatch(/Кулдаун/);
    expect(result.errors.join(" ")).toMatch(/Чувствительность/);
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
});
