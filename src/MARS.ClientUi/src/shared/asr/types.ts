export type AsrLanguage = "ru" | "en";

export interface AsrWord {
  text: string;
  start: number;
  end: number;
  join?: boolean;
}

export type AsrEvent =
  | { type: "commit"; words: AsrWord[] }
  | { type: "replace"; words: AsrWord[] }
  | { type: "partial"; open: AsrWord[]; tail: AsrWord[] }
  | { type: "reset" };

export type AsrErrorCode =
  | "unsupported"
  | "worker"
  | "asset"
  | "model"
  | "session"
  | "permission"
  | "no-device"
  | "device-busy"
  | "decode"
  | "disposed"
  | "unknown";

export class AsrError extends Error {
  readonly code: AsrErrorCode;

  constructor(code: AsrErrorCode, message: string) {
    super(message);
    this.name = "AsrError";
    this.code = code;
  }
}

export type AsrProgressPhase = "wasm" | "vad" | "model";

export interface AsrLoadProgress {
  phase: AsrProgressPhase;
  loadedBytes: number;
  totalBytes: number | undefined;
}

export interface AsrEngineOptions {
  /** Базовый URL каталога с wasm/моделями; по умолчанию `${BASE_URL}tinyasr/`. */
  assetsBaseUrl?: string;
  onEvent?: (event: AsrEvent) => void;
  onError?: (error: AsrError) => void;
  onProgress?: (progress: AsrLoadProgress) => void;
}

/**
 * Контракт движка распознавания речи. UI работает только с ним, поэтому
 * движок можно заменить (другая модель, облако), не меняя страницу.
 *
 * Порядок вызовов: `init()` → `start(lang)` → `push(16кГц PCM)`* → `finish()`.
 * `push` принимает моно Float32Array на 16 кГц; движок копирует буфер.
 * `start` рассылает событие `reset` перед первыми словами новой сессии.
 */
export interface AsrEngine {
  init(): Promise<void>;
  start(language: AsrLanguage): Promise<void>;
  push(samples: Float32Array): void;
  finish(): Promise<void>;
  dispose(): void;
}
