/* eslint-disable unicorn/filename-case -- каталог оверлея назван по компоненту, как остальные оверлеи */

export const OVERLAY_MICROPHONE_STORAGE_KEY = "voiceClipsOverlay.microphoneId";
export const VOICE_CLIPS_SETTINGS_POLL_MS = 30_000;
export const VOICE_ACTIVATION_POLL_MS = 2000;
export const VOICE_CLIPS_RETRY_DELAYS_MS = [
  2000, 5000, 10_000, 30_000,
] as const;

export type VoiceClipsOverlayStatusKind =
  | "loading-settings"
  | "loading-model"
  | "listening"
  | "waiting-phrases"
  | "paused"
  | "retry"
  | "error";

export interface VoiceClipsOverlayStatus {
  kind: VoiceClipsOverlayStatusKind;
  text: string;
}

export type OverlayTriggerStatus =
  | "creating"
  | "ready"
  | "failed"
  | "cooldown"
  | "error";

export interface OverlayLastTrigger {
  phrase: string;
  status: OverlayTriggerStatus;
  message?: string;
  clipUrl?: string;
  editUrl?: string;
}

export function isVoiceClipsOverlayDebug(
  search: string = globalThis.location?.search ?? ""
): boolean {
  return new URLSearchParams(search).get("debug") === "1";
}

export function readOverlayMicrophoneId(): string {
  try {
    return localStorage.getItem(OVERLAY_MICROPHONE_STORAGE_KEY) ?? "";
  } catch {
    return "";
  }
}

export function storeOverlayMicrophoneId(deviceId: string): void {
  try {
    if (deviceId) {
      localStorage.setItem(OVERLAY_MICROPHONE_STORAGE_KEY, deviceId);
    } else {
      localStorage.removeItem(OVERLAY_MICROPHONE_STORAGE_KEY);
    }
  } catch {
    // Приватный режим или запрет хранилища: выбор живёт до перезагрузки.
  }
}

export function activeOverlayPhrases(phrases: readonly string[]): string[] {
  return phrases.filter(phrase => phrase.trim().length > 0);
}

export function isSamePhraseList(
  left: readonly string[],
  right: readonly string[]
): boolean {
  return (
    left.length === right.length &&
    left.every((phrase, index) => phrase === right[index])
  );
}

export function commitWordsText(words: readonly { text: string }[]): string {
  return words
    .map(word => word.text)
    .join(" ")
    .trim();
}

export function overlayRetryDelay(attempt: number): number {
  const index = Math.min(
    Math.max(0, attempt),
    VOICE_CLIPS_RETRY_DELAYS_MS.length - 1
  );
  return VOICE_CLIPS_RETRY_DELAYS_MS[index]!;
}

export function overlayLanguageLabel(language: "ru" | "en"): string {
  return language === "en" ? "English" : "Русский";
}

export function overlayTriggerStatusFromEntry(
  status: string
): OverlayTriggerStatus {
  switch (status) {
    case "creating":
    case "ready":
    case "failed": {
      return status;
    }
    default: {
      return "error";
    }
  }
}

export function overlayTriggerStatusLabel(
  status: OverlayTriggerStatus
): string {
  switch (status) {
    case "creating": {
      return "Создаётся";
    }
    case "ready": {
      return "Готов";
    }
    case "failed": {
      return "Ошибка";
    }
    case "cooldown": {
      return "Кулдаун";
    }
    case "error": {
      return "Ошибка запроса";
    }
  }
}
