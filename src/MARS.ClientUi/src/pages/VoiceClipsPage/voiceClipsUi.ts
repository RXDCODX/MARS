/* eslint-disable unicorn/filename-case -- каталог страницы назван по компоненту, как остальные страницы */

import type {
  UpdateVoiceClipSettingsRequest,
  VoiceClipLanguage,
  VoiceClipSettingsDto,
} from "@/shared/api/manual/voiceClips";
import type {
  AsrEvent,
  AsrLoadProgress,
  AsrProgressPhase,
  AsrWord,
} from "@/shared/asr";

export const MAX_VOICE_CLIP_PHRASES = 50;
export const MAX_VOICE_CLIP_PHRASE_LENGTH = 200;
export const MIN_COOLDOWN_SECONDS = 0;
export const MAX_COOLDOWN_SECONDS = 3600;
export const MIN_SENSITIVITY = 0;
export const MAX_SENSITIVITY = 100;
export const MANUAL_CLIP_PHRASE = "Ручной клип";
export const MICROPHONE_STORAGE_KEY = "voiceClips.microphoneId";
export const MAX_VOICE_CLIP_NOTIFICATION_TEMPLATE_LENGTH = 1000;
export const VOICE_CLIP_NOTIFICATION_PLACEHOLDERS = [
  "phrase",
  "clipUrl",
  "editUrl",
  "clipId",
  "source",
  "createdAt",
] as const;

const KNOWN_NOTIFICATION_PLACEHOLDERS = new Set<string>(
  VOICE_CLIP_NOTIFICATION_PLACEHOLDERS
);
const NOTIFICATION_PLACEHOLDER_PATTERN = /\{([^{}]*)\}/g;
const NOTIFICATION_TEMPLATE_LABELS = {
  twitch: "Шаблон для чата Twitch",
  telegram: "Шаблон для Telegram",
} as const;

export interface VoiceClipSettingsFormValues {
  phrasesText: string;
  language: VoiceClipLanguage;
  cooldownSeconds: number | undefined;
  sensitivity: number;
  notifyTwitchChat: boolean;
  notifyTelegram: boolean;
  twitchNotificationTemplate: string;
  telegramNotificationTemplate: string;
}

export interface VoiceClipSettingsValidation {
  request: UpdateVoiceClipSettingsRequest | undefined;
  errors: string[];
  phrases: string[];
}

export function validateNotificationTemplate(
  template: string,
  channel: keyof typeof NOTIFICATION_TEMPLATE_LABELS,
  isEnabled: boolean
): string[] {
  const label = NOTIFICATION_TEMPLATE_LABELS[channel];
  const errors: string[] = [];

  if (template.length > MAX_VOICE_CLIP_NOTIFICATION_TEMPLATE_LENGTH) {
    errors.push(
      `${label}: не длиннее ${MAX_VOICE_CLIP_NOTIFICATION_TEMPLATE_LENGTH} символов (сейчас ${template.length}).`
    );
  }

  if (isEnabled && template.trim().length === 0) {
    errors.push(
      `${label}: заполните шаблон или отключите уведомления для этого канала.`
    );
  }

  const unknown = new Set<string>();
  for (const match of template.matchAll(NOTIFICATION_PLACEHOLDER_PATTERN)) {
    const name = match[1];
    if (!KNOWN_NOTIFICATION_PLACEHOLDERS.has(name)) {
      unknown.add(name);
    }
  }

  if (unknown.size > 0) {
    errors.push(
      `${label}: неизвестные переменные ${[...unknown].map(name => `{${name}}`).join(", ")}. Допустимые: ${VOICE_CLIP_NOTIFICATION_PLACEHOLDERS.map(name => `{${name}}`).join(", ")}.`
    );
  }

  return errors;
}

export function settingsToForm(
  settings: VoiceClipSettingsDto
): VoiceClipSettingsFormValues {
  return {
    phrasesText: settings.phrases.join("\n"),
    language: settings.language === "en" ? "en" : "ru",
    cooldownSeconds: settings.cooldownSeconds,
    sensitivity: settings.sensitivity,
    notifyTwitchChat: settings.notifyTwitchChat,
    notifyTelegram: settings.notifyTelegram,
    twitchNotificationTemplate: settings.twitchNotificationTemplate,
    telegramNotificationTemplate: settings.telegramNotificationTemplate,
  };
}

export function parsePhrasesInput(raw: string): {
  phrases: string[];
  errors: string[];
} {
  const seen = new Set<string>();
  const phrases: string[] = [];

  for (const line of raw.split(/\r?\n/)) {
    const phrase = line.trim();
    if (phrase.length === 0) continue;

    const key = phrase.toLocaleLowerCase("ru-RU");
    if (seen.has(key)) continue;

    seen.add(key);
    phrases.push(phrase);
  }

  const errors: string[] = [];

  if (phrases.length > MAX_VOICE_CLIP_PHRASES) {
    errors.push(
      `Укажите не более ${MAX_VOICE_CLIP_PHRASES} фраз (сейчас ${phrases.length}).`
    );
  }

  if (phrases.some(phrase => phrase.length > MAX_VOICE_CLIP_PHRASE_LENGTH)) {
    errors.push(
      `Каждая фраза должна быть не длиннее ${MAX_VOICE_CLIP_PHRASE_LENGTH} символов.`
    );
  }

  return { phrases, errors };
}

export function validateSettingsForm(
  values: VoiceClipSettingsFormValues
): VoiceClipSettingsValidation {
  const { phrases, errors: phraseErrors } = parsePhrasesInput(
    values.phrasesText
  );
  const errors = [...phraseErrors];

  if (values.language !== "ru" && values.language !== "en") {
    errors.push("Выберите язык распознавания: русский или английский.");
  }

  if (
    values.cooldownSeconds === undefined ||
    !Number.isFinite(values.cooldownSeconds) ||
    !Number.isSafeInteger(values.cooldownSeconds) ||
    values.cooldownSeconds < MIN_COOLDOWN_SECONDS ||
    values.cooldownSeconds > MAX_COOLDOWN_SECONDS
  ) {
    errors.push(
      `Кулдаун должен быть целым числом от ${MIN_COOLDOWN_SECONDS} до ${MAX_COOLDOWN_SECONDS} секунд.`
    );
  }

  if (
    !Number.isFinite(values.sensitivity) ||
    !Number.isSafeInteger(values.sensitivity) ||
    values.sensitivity < MIN_SENSITIVITY ||
    values.sensitivity > MAX_SENSITIVITY
  ) {
    errors.push(
      `Чувствительность должна быть целым числом от ${MIN_SENSITIVITY} до ${MAX_SENSITIVITY}.`
    );
  }

  errors.push(
    ...validateNotificationTemplate(
      values.twitchNotificationTemplate,
      "twitch",
      values.notifyTwitchChat
    ),
    ...validateNotificationTemplate(
      values.telegramNotificationTemplate,
      "telegram",
      values.notifyTelegram
    )
  );

  if (errors.length > 0 || values.cooldownSeconds === undefined) {
    return { request: undefined, errors, phrases };
  }

  return {
    request: {
      phrases,
      language: values.language,
      cooldownSeconds: values.cooldownSeconds,
      sensitivity: values.sensitivity,
      notifyTwitchChat: values.notifyTwitchChat,
      notifyTelegram: values.notifyTelegram,
      twitchNotificationTemplate: values.twitchNotificationTemplate,
      telegramNotificationTemplate: values.telegramNotificationTemplate,
    },
    errors,
    phrases,
  };
}

export function normalizePhrasesForDisplay(
  phrases: readonly string[]
): string[] {
  const seen = new Set<string>();
  const result: string[] = [];

  for (const phrase of phrases) {
    const trimmed = phrase.trim();
    if (trimmed.length === 0) continue;

    const key = trimmed.toLocaleLowerCase("ru-RU");
    if (seen.has(key)) continue;

    seen.add(key);
    result.push(trimmed);
  }

  return result;
}

export interface CooldownSettingsSnapshot {
  cooldownRemainingSeconds: number;
  cooldownSeconds: number;
  lastAutoTriggeredAtUtc: string | null;
}

export function cooldownDeadlineFromSettings(
  settings: CooldownSettingsSnapshot,
  now: number = Date.now()
): number | undefined {
  const remaining = Math.max(0, Math.ceil(settings.cooldownRemainingSeconds));
  if (remaining > 0) {
    return now + remaining * 1000;
  }

  // Запасной путь, когда сервер не прислал остаток, но прислал время
  // последнего авто-триггера: отсчитываем от него.
  if (settings.lastAutoTriggeredAtUtc && settings.cooldownSeconds > 0) {
    const last = Date.parse(settings.lastAutoTriggeredAtUtc);
    if (Number.isFinite(last)) {
      const end = last + settings.cooldownSeconds * 1000;
      if (end > now) return end;
    }
  }

  return undefined;
}

export function deadlineFromRemainingSeconds(
  remainingSeconds: number,
  now: number = Date.now()
): number | undefined {
  if (!Number.isFinite(remainingSeconds) || remainingSeconds <= 0) {
    return undefined;
  }

  return now + Math.ceil(remainingSeconds) * 1000;
}

export function formatDuration(seconds: number): string {
  const total = Math.max(0, Math.ceil(seconds));
  const minutes = Math.floor(total / 60);
  const rest = total % 60;

  return minutes > 0
    ? `${minutes}:${String(rest).padStart(2, "0")}`
    : `${rest} с`;
}

export function formatDateTime(utc: string): string {
  const date = new Date(utc);
  if (Number.isNaN(date.getTime())) return utc;

  return date.toLocaleString("ru-RU", {
    dateStyle: "short",
    timeStyle: "medium",
  });
}

export function voiceClipSourceLabel(source: string): string {
  switch (source) {
    case "auto": {
      return "Голос";
    }
    case "manual": {
      return "Вручную";
    }
    default: {
      return source;
    }
  }
}

export function voiceClipStatusLabel(status: string): string {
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
    default: {
      return status;
    }
  }
}

export function progressPhaseLabel(phase: AsrProgressPhase): string {
  switch (phase) {
    case "wasm": {
      return "Загрузка модуля распознавания";
    }
    case "vad": {
      return "Загрузка детектора речи";
    }
    case "model": {
      return "Загрузка языковой модели";
    }
  }
}

export function formatLoadProgress(progress: AsrLoadProgress): string {
  const label = progressPhaseLabel(progress.phase);
  if (
    progress.totalBytes &&
    progress.totalBytes > 0 &&
    progress.loadedBytes >= 0
  ) {
    const percent = Math.min(
      100,
      Math.round((progress.loadedBytes / progress.totalBytes) * 100)
    );
    return `${label}: ${percent}%`;
  }

  return `${label}…`;
}

export interface TranscriptState {
  committed: AsrWord[];
  replaced: AsrWord[];
  open: AsrWord[];
  tail: AsrWord[];
}

export const EMPTY_TRANSCRIPT: TranscriptState = {
  committed: [],
  replaced: [],
  open: [],
  tail: [],
};

/**
 * Сводит поток событий tinyasr в видимый транскрипт:
 * commit добавляет слова, replace заменяет текущий абзац, partial задаёт
 * открытые и хвостовые слова, reset очищает сессию.
 */
export function applyAsrEvent(
  state: TranscriptState,
  event: AsrEvent
): TranscriptState {
  switch (event.type) {
    case "reset": {
      return EMPTY_TRANSCRIPT;
    }
    case "commit": {
      if (event.words.length === 0) return state;
      return {
        committed: [...state.committed, ...event.words],
        replaced: [],
        open: [],
        tail: [],
      };
    }
    case "replace": {
      return { ...state, replaced: event.words, open: [], tail: [] };
    }
    case "partial": {
      return { ...state, open: event.open, tail: event.tail };
    }
  }
}

export function transcriptWords(state: TranscriptState): AsrWord[] {
  return [...state.committed, ...state.replaced, ...state.open, ...state.tail];
}

export function isTranscriptEmpty(state: TranscriptState): boolean {
  return (
    state.committed.length === 0 &&
    state.replaced.length === 0 &&
    state.open.length === 0 &&
    state.tail.length === 0
  );
}

export function hasMediaDevices(): boolean {
  if (typeof navigator === "undefined") return false;

  return (
    typeof navigator.mediaDevices?.getUserMedia === "function" &&
    typeof navigator.mediaDevices?.enumerateDevices === "function"
  );
}

export function readStoredMicrophoneId(): string {
  try {
    return localStorage.getItem(MICROPHONE_STORAGE_KEY) ?? "";
  } catch {
    return "";
  }
}

export function storeMicrophoneId(deviceId: string): void {
  try {
    if (deviceId) {
      localStorage.setItem(MICROPHONE_STORAGE_KEY, deviceId);
    } else {
      localStorage.removeItem(MICROPHONE_STORAGE_KEY);
    }
  } catch {
    // Приватный режим или запрет хранилища: выбор живёт до перезагрузки.
  }
}
