/* eslint-disable unicorn/filename-case -- имя задано контрактом адаптера */
import type { AsrEngine, AsrEngineOptions, AsrLanguage } from "./types";
import { AsrError } from "./types";
import type {
  MainToWorkerMessage,
  WorkerToMainMessage,
} from "./worker-protocol";

interface PendingMessage {
  message: MainToWorkerMessage;
  transfer?: Transferable[];
}

interface Waiter {
  resolve: () => void;
  reject: (error: AsrError) => void;
}

/** Базовый URL каталога `tinyasr/` с учётом `BASE_URL` сборки Vite. */
export function resolveTinyAsrAssetsBaseUrl(
  baseUrl: string = import.meta.env.BASE_URL
): string {
  const base = baseUrl || "/";
  try {
    const origin = globalThis.location?.href ?? "http://localhost/";
    return new URL("tinyasr/", new URL(base, origin)).href;
  } catch {
    return base.endsWith("/") ? `${base}tinyasr/` : `${base}/tinyasr/`;
  }
}

function normalizeAssetsBaseUrl(baseUrl: string): string {
  try {
    const origin = globalThis.location?.href ?? "http://localhost/";
    const resolved = new URL(baseUrl, origin).href;
    return resolved.endsWith("/") ? resolved : `${resolved}/`;
  } catch {
    return baseUrl.endsWith("/") ? baseUrl : `${baseUrl}/`;
  }
}

/**
 * Обёртка над Worker с tinyasr (single-thread WASM). Держит очередь
 * сообщений до готовности модели и переводит ошибки worker'а в AsrError.
 */
export class TinyAsrEngine implements AsrEngine {
  private readonly options: AsrEngineOptions;
  private readonly assetsBaseUrl: string;

  private worker: Worker | undefined;
  private initPromise: Promise<void> | undefined;
  private resolveInit: (() => void) | undefined;
  private rejectInit: ((error: AsrError) => void) | undefined;
  private ready = false;
  private disposed = false;
  private failure: AsrError | undefined;

  private outbox: PendingMessage[] = [];
  private readonly startWaiters: Waiter[] = [];
  private readonly finishWaiters: Waiter[] = [];

  private readonly handleWorkerMessage = (
    event: MessageEvent<WorkerToMainMessage>
  ): void => {
    this.handleMessage(event.data);
  };

  private readonly handleWorkerError = (event: ErrorEvent): void => {
    event.preventDefault();
    this.fail(
      new AsrError(
        "worker",
        event.message
          ? `Не удалось запустить модуль распознавания речи: ${event.message}`
          : "Не удалось запустить модуль распознавания речи."
      )
    );
  };

  private readonly handleWorkerMessageError = (): void => {
    this.fail(
      new AsrError(
        "worker",
        "Не удалось передать данные в модуль распознавания речи."
      )
    );
  };

  constructor(options: AsrEngineOptions = {}) {
    this.options = options;
    this.assetsBaseUrl = normalizeAssetsBaseUrl(
      options.assetsBaseUrl ?? resolveTinyAsrAssetsBaseUrl()
    );
  }

  private startWorker(): void {
    let worker: Worker;
    try {
      worker = new Worker(new URL("tinyAsr.worker.ts", import.meta.url), {
        type: "module",
      });
    } catch {
      this.fail(
        new AsrError(
          "unsupported",
          "Браузер не поддерживает Web Workers, необходимые для распознавания речи."
        )
      );
      return;
    }

    this.worker = worker;
    worker.addEventListener("message", this.handleWorkerMessage);
    worker.addEventListener("error", this.handleWorkerError);
    worker.addEventListener("messageerror", this.handleWorkerMessageError);
    worker.postMessage({
      type: "init",
      assetsBaseUrl: this.assetsBaseUrl,
    } satisfies MainToWorkerMessage);
  }

  private handleMessage(message: WorkerToMainMessage): void {
    if (this.disposed) return;
    switch (message.type) {
      case "ready": {
        this.ready = true;
        const resolveInit = this.resolveInit;
        this.resolveInit = undefined;
        this.rejectInit = undefined;
        resolveInit?.();
        this.flushOutbox();
        break;
      }
      case "progress": {
        this.options.onProgress?.(message.progress);
        break;
      }
      case "started": {
        this.startWaiters.shift()?.resolve();
        this.options.onEvent?.({ type: "reset" });
        break;
      }
      case "events": {
        for (const event of message.events) {
          this.options.onEvent?.(event);
        }
        break;
      }
      case "stopped": {
        this.finishWaiters.shift()?.resolve();
        break;
      }
      case "error": {
        this.fail(new AsrError(message.code, message.message));
        break;
      }
    }
  }

  private enqueue(
    message: MainToWorkerMessage,
    transfer?: Transferable[]
  ): void {
    if (this.ready && this.worker) {
      if (transfer) this.worker.postMessage(message, transfer);
      else this.worker.postMessage(message);
      return;
    }
    this.outbox.push({ message, transfer });
  }

  private flushOutbox(): void {
    const items = this.outbox;
    this.outbox = [];
    for (const { message, transfer } of items) {
      if (!this.worker) return;
      if (transfer) this.worker.postMessage(message, transfer);
      else this.worker.postMessage(message);
    }
  }

  private fail(error: AsrError): void {
    if (this.disposed) return;
    if (!this.ready) {
      this.failure = error;
      this.outbox = [];
      const rejectInit = this.rejectInit;
      this.resolveInit = undefined;
      this.rejectInit = undefined;
      rejectInit?.(error);
    }
    this.rejectWaiters(error);
    this.options.onError?.(error);
  }

  private rejectWaiters(error: AsrError): void {
    const startWaiters = [...this.startWaiters];
    this.startWaiters.length = 0;
    for (const waiter of startWaiters) waiter.reject(error);

    const finishWaiters = [...this.finishWaiters];
    this.finishWaiters.length = 0;
    for (const waiter of finishWaiters) waiter.reject(error);
  }

  init(): Promise<void> {
    if (this.disposed) {
      return Promise.reject(
        new AsrError("disposed", "Движок распознавания речи уже освобождён.")
      );
    }
    if (this.failure) return Promise.reject(this.failure);
    if (!this.initPromise) {
      this.initPromise = new Promise<void>((resolve, reject) => {
        this.resolveInit = () => resolve();
        this.rejectInit = error => reject(error);
      });
      // Ошибку получают и onError, и вызывающий; ошибка не должна стать unhandled rejection.
      // eslint-disable-next-line unicorn/prefer-await -- это подавление rejection, а не ожидание
      this.initPromise.catch(() => {});
      this.startWorker();
    }
    return this.initPromise;
  }

  start(language: AsrLanguage): Promise<void> {
    if (this.disposed) {
      return Promise.reject(
        new AsrError("disposed", "Движок распознавания речи уже освобождён.")
      );
    }
    if (this.failure) return Promise.reject(this.failure);
    if (language !== "ru" && language !== "en") {
      return Promise.reject(
        new AsrError(
          "session",
          `Язык распознавания «${String(language)}» не поддерживается.`
        )
      );
    }

    const promise = new Promise<void>((resolve, reject) => {
      this.startWaiters.push({ resolve, reject });
    });
    void this.init();
    if (!this.disposed && !this.failure) {
      this.enqueue({ type: "start", language });
    }
    return promise;
  }

  push(samples: Float32Array): void {
    if (this.disposed || this.failure || !this.initPromise) return;
    if (samples.length === 0) return;
    const copy = new Float32Array(samples);
    this.enqueue({ type: "audio", pcm: copy }, [copy.buffer]);
  }

  finish(): Promise<void> {
    if (this.disposed) return Promise.resolve();
    if (this.failure) return Promise.reject(this.failure);
    if (!this.initPromise) return Promise.resolve();
    const promise = new Promise<void>((resolve, reject) => {
      this.finishWaiters.push({ resolve, reject });
    });
    this.enqueue({ type: "stop" });
    return promise;
  }

  dispose(): void {
    if (this.disposed) return;
    this.disposed = true;
    this.ready = false;
    this.outbox = [];

    const worker = this.worker;
    this.worker = undefined;
    if (worker) {
      worker.removeEventListener("message", this.handleWorkerMessage);
      worker.removeEventListener("error", this.handleWorkerError);
      worker.removeEventListener("messageerror", this.handleWorkerMessageError);
      worker.terminate();
    }

    const error = new AsrError("disposed", "Распознавание речи остановлено.");
    const rejectInit = this.rejectInit;
    this.resolveInit = undefined;
    this.rejectInit = undefined;
    rejectInit?.(error);
    this.rejectWaiters(error);
  }
}
