import { afterEach, describe, expect, it, vi } from "vitest";

import {
  activeOverlayPhrases,
  isSamePhraseList,
  isVoiceClipsOverlayDebug,
  OVERLAY_MICROPHONE_STORAGE_KEY,
  overlayLanguageLabel,
  overlayRetryDelay,
  overlayTriggerStatusFromEntry,
  overlayTriggerStatusLabel,
  readOverlayMicrophoneId,
  storeOverlayMicrophoneId,
} from "./voiceClipsOverlayUi";

describe("voiceClipsOverlayUi", () => {
  afterEach(() => {
    localStorage.clear();
    vi.restoreAllMocks();
  });

  it("определяет debug-режим только при ?debug=1", () => {
    expect(isVoiceClipsOverlayDebug("")).toBe(false);
    expect(isVoiceClipsOverlayDebug("?debug=0")).toBe(false);
    expect(isVoiceClipsOverlayDebug("?debug=true")).toBe(false);
    expect(isVoiceClipsOverlayDebug("?debug=1")).toBe(true);
    expect(isVoiceClipsOverlayDebug("?foo=bar&debug=1")).toBe(true);
  });

  it("читает, сохраняет и удаляет выбранный микрофон оверлея", () => {
    expect(readOverlayMicrophoneId()).toBe("");

    storeOverlayMicrophoneId("mic-2");
    expect(localStorage.getItem(OVERLAY_MICROPHONE_STORAGE_KEY)).toBe("mic-2");
    expect(readOverlayMicrophoneId()).toBe("mic-2");

    storeOverlayMicrophoneId("");
    expect(localStorage.getItem(OVERLAY_MICROPHONE_STORAGE_KEY)).toBeNull();
    expect(readOverlayMicrophoneId()).toBe("");
  });

  it("переживает запрет localStorage", () => {
    vi.spyOn(Storage.prototype, "getItem").mockImplementation(() => {
      throw new Error("denied");
    });
    vi.spyOn(Storage.prototype, "setItem").mockImplementation(() => {
      throw new Error("denied");
    });
    vi.spyOn(Storage.prototype, "removeItem").mockImplementation(() => {
      throw new Error("denied");
    });

    expect(readOverlayMicrophoneId()).toBe("");
    expect(() => storeOverlayMicrophoneId("mic-1")).not.toThrow();
    expect(() => storeOverlayMicrophoneId("")).not.toThrow();
  });

  it("фильтрует активные фразы и сравнивает списки", () => {
    expect(
      activeOverlayPhrases(["привет", " ".repeat(3), "", " вторая фраза "])
    ).toEqual(["привет", " вторая фраза "]);
    expect(isSamePhraseList(["a", "b"], ["a", "b"])).toBe(true);
    expect(isSamePhraseList(["a"], ["a", "b"])).toBe(false);
    expect(isSamePhraseList(["a", "b"], ["a", "c"])).toBe(false);
  });

  it("возвращает задержки ретрая по попыткам с ограничением", () => {
    expect(overlayRetryDelay(-1)).toBe(2000);
    expect(overlayRetryDelay(0)).toBe(2000);
    expect(overlayRetryDelay(1)).toBe(5000);
    expect(overlayRetryDelay(2)).toBe(10_000);
    expect(overlayRetryDelay(3)).toBe(30_000);
    expect(overlayRetryDelay(99)).toBe(30_000);
  });

  it("подписывает язык и статусы триггера", () => {
    expect(overlayLanguageLabel("ru")).toBe("Русский");
    expect(overlayLanguageLabel("en")).toBe("English");

    expect(overlayTriggerStatusFromEntry("creating")).toBe("creating");
    expect(overlayTriggerStatusFromEntry("ready")).toBe("ready");
    expect(overlayTriggerStatusFromEntry("failed")).toBe("failed");
    expect(overlayTriggerStatusFromEntry("unknown")).toBe("error");

    expect(overlayTriggerStatusLabel("creating")).toBe("Создаётся");
    expect(overlayTriggerStatusLabel("ready")).toBe("Готов");
    expect(overlayTriggerStatusLabel("failed")).toBe("Ошибка");
    expect(overlayTriggerStatusLabel("cooldown")).toBe("Кулдаун");
    expect(overlayTriggerStatusLabel("error")).toBe("Ошибка запроса");
  });
});
