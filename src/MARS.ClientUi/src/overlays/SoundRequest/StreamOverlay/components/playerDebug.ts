/**
 * Диагностика SoundRequest-плеера для отладки лагов и подвисаний.
 *
 * Включается автоматически в dev-окружении (import.meta.env.DEV), на локальном
 * dev-стенде (localhost / 127.0.0.1) и принудительно через:
 *   - ?playerDebug=1 или ?playerDebug=0 в URL;
 *   - localStorage "mars:sr-player-debug" = "1"/"0";
 *   - VITE_SR_PLAYER_DEBUG=true|false при сборке.
 *
 * Пишет структурированные строки `[SRPlayer] {...}` в консоль браузера и
 * держит кольцевой буфер фактов в `window.__srPlayerDebug`. Полный снимок:
 *   await window.__srPlayerDebug.copy()
 * или
 *   window.__srPlayerDebug.snapshot()
 */

export const SR_PLAYER_DEBUG_PREFIX = "[SRPlayer]";
const STORAGE_KEY = "mars:sr-player-debug";
const MAX_ENTRIES = 500;
const SAMPLE_INTERVAL_MS = 1000;
const SUMMARY_INTERVAL_MS = 5000;
const RAF_GAP_LOG_MS = 60;
const FRAME_GAP_LOG_MS = 120;
const DRIFT_LOG_MS = 0.15;
const LOG_THROTTLE_MS = 500;

export function describePlayerError(error: unknown): {
  name?: string;
  message?: string;
  code?: string | number;
} {
  if (typeof error === "object" && error !== null) {
    const record = error as {
      name?: unknown;
      message?: unknown;
      code?: unknown;
    };
    return {
      name: typeof record.name === "string" ? record.name : undefined,
      message: typeof record.message === "string" ? record.message : undefined,
      code:
        typeof record.code === "string" || typeof record.code === "number"
          ? record.code
          : undefined,
    };
  }

  return { message: String(error) };
}

function readRuntimeOverride(): boolean | null {
  try {
    const params = new URLSearchParams(globalThis.location?.search ?? "");
    const queryValue = params.get("playerDebug");
    if (queryValue !== null) {
      return queryValue !== "0" && queryValue !== "false";
    }

    const stored = globalThis.localStorage?.getItem(STORAGE_KEY);
    if (stored !== null) {
      return stored !== "0" && stored !== "false";
    }
  } catch {
    return null;
  }

  return null;
}

function isLocalDevHost(): boolean {
  try {
    const hostname = globalThis.location?.hostname ?? "";
    return (
      hostname === "localhost" ||
      hostname === "127.0.0.1" ||
      hostname === "::1" ||
      hostname === "[::1]"
    );
  } catch {
    return false;
  }
}

export function playerDebugEnabled(): boolean {
  const runtimeOverride = readRuntimeOverride();
  if (runtimeOverride !== null) {
    return runtimeOverride;
  }

  const buildOverride = import.meta.env.VITE_SR_PLAYER_DEBUG;
  if (buildOverride === "true") {
    return true;
  }
  if (buildOverride === "false") {
    return false;
  }

  if (import.meta.env.MODE === "test") {
    return false;
  }

  return Boolean(import.meta.env.DEV) || isLocalDevHost();
}

interface SrPlayerDebugEntry {
  t: number;
  at: string;
  level: "info" | "warn" | "error";
  type: string;
  data?: Record<string, unknown>;
}

export interface StreamPlayerDebugApi {
  snapshot: () => Record<string, unknown>;
  copy: () => Promise<boolean>;
  dump: () => void;
  reset: () => void;
}

interface VideoQuality {
  total: number;
  dropped: number;
  corrupted: number;
}

interface PerformanceMemory {
  usedJSHeapSize: number;
  totalJSHeapSize: number;
  jsHeapSizeLimit: number;
}

type DebugGlobal = typeof globalThis & {
  __srPlayerDebug?: StreamPlayerDebugApi;
};

const round = (value: number, digits = 3): number => {
  if (!Number.isFinite(value)) {
    return 0;
  }
  const factor = 10 ** digits;
  return Math.round(value * factor) / factor;
};

const stringify = (value: unknown): string => {
  try {
    return JSON.stringify(value);
  } catch {
    return String(value);
  }
};

const readBuffered = (video: HTMLVideoElement): [number, number][] => {
  const ranges: [number, number][] = [];
  try {
    for (let index = 0; index < video.buffered.length; index += 1) {
      ranges.push([
        round(video.buffered.start(index), 2),
        round(video.buffered.end(index), 2),
      ]);
    }
  } catch {
    // Буфер ещё не создан.
  }
  return ranges;
};

const readQuality = (video: HTMLVideoElement): VideoQuality | null => {
  try {
    const quality = video.getVideoPlaybackQuality?.();
    if (!quality) {
      return null;
    }
    return {
      total: quality.totalVideoFrames,
      dropped: quality.droppedVideoFrames,
      corrupted: quality.corruptedVideoFrames,
    };
  } catch {
    return null;
  }
};

export class StreamPlayerDiagnostics {
  private readonly video: HTMLVideoElement;
  private readonly entries: SrPlayerDebugEntry[] = [];
  private readonly startedAtIso = new Date().toISOString();
  private readonly t0 = performance.now();

  private running = false;
  private api: StreamPlayerDebugApi | null = null;
  private rafId: number | null = null;
  private vfcId: number | null = null;
  private sampleTimer: ReturnType<typeof setInterval> | null = null;
  private observer: PerformanceObserver | null = null;

  private lastSampleAt = 0;
  private lastSampleCt = 0;
  private lastQuality: VideoQuality | null = null;
  private lastRafAt: number | null = null;
  private lastRafLogAt = 0;
  private lastVfcAt: number | null = null;
  private lastVfcLogAt = 0;
  private lastSummaryAt = 0;
  private timeupdateCount = 0;

  private sessionWallSec = 0;
  private sessionPlayedSec = 0;
  private sessionSamples = 0;
  private sessionVfcFrames = 0;
  private sessionVfcLongGaps = 0;
  private sessionVfcMaxGap = 0;
  private sessionRafSlow50 = 0;
  private sessionRafSlow100 = 0;

  private windowWallSec = 0;
  private windowPlayedSec = 0;
  private windowSamples = 0;
  private windowTimeupdateCount = 0;
  private windowVfcFrames = 0;
  private windowVfcGapSum = 0;
  private windowVfcGapCount = 0;
  private windowVfcMaxGap = 0;
  private windowVfcLongGaps = 0;
  private windowRafFrames = 0;
  private windowRafMaxGap = 0;
  private windowRafSlow50 = 0;
  private windowRafSlow100 = 0;

  constructor(video: HTMLVideoElement) {
    this.video = video;
  }

  log(type: string, data?: Record<string, unknown>): void {
    this.push("info", type, data);
  }

  warn(type: string, data?: Record<string, unknown>): void {
    this.push("warn", type, data);
  }

  error(type: string, data?: Record<string, unknown>): void {
    this.push("error", type, data);
  }

  start(): void {
    if (this.running) {
      return;
    }

    this.running = true;
    this.resetRunState();
    this.attachListeners();
    this.installApi();

    this.log("session:start", {
      env: this.environmentSnapshot(),
      layout: this.layoutSnapshot(),
      video: this.mediaSnapshot(),
      debugApi: "window.__srPlayerDebug",
    });

    this.startRaf();
    this.startVideoFrameCallback();
    this.startLongTaskObserver();
    this.sampleTimer = globalThis.setInterval(
      () => this.sample(),
      SAMPLE_INTERVAL_MS
    );
  }

  stop(): void {
    if (!this.running) {
      return;
    }

    this.log("session:stop", {
      session: this.sessionSnapshot(),
      media: this.mediaSnapshot(),
      layout: this.layoutSnapshot(),
    });

    this.running = false;
    if (this.rafId !== null) {
      globalThis.cancelAnimationFrame(this.rafId);
      this.rafId = null;
    }
    if (this.vfcId !== null) {
      this.video.cancelVideoFrameCallback?.(this.vfcId);
      this.vfcId = null;
    }
    if (this.sampleTimer !== null) {
      globalThis.clearInterval(this.sampleTimer);
      this.sampleTimer = null;
    }
    this.observer?.disconnect();
    this.observer = null;
    this.removeListeners();
    this.removeApi();
  }

  snapshot(): Record<string, unknown> {
    return {
      version: 1,
      startedAt: this.startedAtIso,
      now: new Date().toISOString(),
      running: this.running,
      environment: this.environmentSnapshot(),
      layout: this.layoutSnapshot(),
      media: this.mediaSnapshot(),
      counters: {
        session: this.sessionSnapshot(),
        timeupdateCount: this.timeupdateCount,
        entries: this.entries.length,
      },
      entries: this.entries.slice(),
    };
  }

  reset(): void {
    this.entries.length = 0;
    this.timeupdateCount = 0;
    this.resetRunState();
    this.log("debug:reset");
  }

  async copy(): Promise<boolean> {
    const text = JSON.stringify(this.snapshot(), null, 2);
    try {
      if (navigator.clipboard?.writeText) {
        await navigator.clipboard.writeText(text);
        this.log("debug:copied", { bytes: text.length });
        return true;
      }
    } catch (error) {
      this.warn("debug:copy-failed", { error: describePlayerError(error) });
    }

    console.info(`${SR_PLAYER_DEBUG_PREFIX} snapshot`, text);
    return false;
  }

  private push(
    level: SrPlayerDebugEntry["level"],
    type: string,
    data?: Record<string, unknown>
  ): void {
    const entry: SrPlayerDebugEntry = {
      t: round(performance.now() - this.t0, 1),
      at: new Date().toISOString(),
      level,
      type,
      ...(data ? { data } : {}),
    };
    this.entries.push(entry);
    if (this.entries.length > MAX_ENTRIES) {
      this.entries.splice(0, this.entries.length - MAX_ENTRIES);
    }

    const line = stringify({
      t: entry.t,
      type,
      ...(data ? { data } : {}),
    });
    if (level === "error") {
      console.error(`${SR_PLAYER_DEBUG_PREFIX} ${line}`);
    } else if (level === "warn") {
      console.warn(`${SR_PLAYER_DEBUG_PREFIX} ${line}`);
    } else {
      console.info(`${SR_PLAYER_DEBUG_PREFIX} ${line}`);
    }
  }

  private installApi(): void {
    const api: StreamPlayerDebugApi = {
      snapshot: () => this.snapshot(),
      copy: () => this.copy(),
      dump: () => {
        console.info(
          `${SR_PLAYER_DEBUG_PREFIX} snapshot`,
          JSON.stringify(this.snapshot(), null, 2)
        );
      },
      reset: () => this.reset(),
    };
    this.api = api;
    (globalThis as DebugGlobal).__srPlayerDebug = api;
  }

  private removeApi(): void {
    const global = globalThis as DebugGlobal;
    if (this.api && global.__srPlayerDebug === this.api) {
      delete global.__srPlayerDebug;
    }
    this.api = null;
  }

  private resetRunState(): void {
    const now = performance.now();
    this.lastSampleAt = now;
    this.lastSampleCt = this.video.currentTime;
    this.lastQuality = readQuality(this.video);
    this.lastRafAt = null;
    this.lastVfcAt = null;
    this.lastSummaryAt = now;
    this.lastRafLogAt = 0;
    this.lastVfcLogAt = 0;

    this.sessionWallSec = 0;
    this.sessionPlayedSec = 0;
    this.sessionSamples = 0;
    this.sessionVfcFrames = 0;
    this.sessionVfcLongGaps = 0;
    this.sessionVfcMaxGap = 0;
    this.sessionRafSlow50 = 0;
    this.sessionRafSlow100 = 0;

    this.windowWallSec = 0;
    this.windowPlayedSec = 0;
    this.windowSamples = 0;
    this.windowTimeupdateCount = 0;
    this.windowVfcFrames = 0;
    this.windowVfcGapSum = 0;
    this.windowVfcGapCount = 0;
    this.windowVfcMaxGap = 0;
    this.windowVfcLongGaps = 0;
    this.windowRafFrames = 0;
    this.windowRafMaxGap = 0;
    this.windowRafSlow50 = 0;
    this.windowRafSlow100 = 0;
  }

  private resetBaselines(): void {
    this.lastSampleAt = performance.now();
    this.lastSampleCt = this.video.currentTime;
    this.lastQuality = readQuality(this.video);
    this.lastRafAt = null;
    this.lastVfcAt = null;
  }

  private attachListeners(): void {
    for (const type of [
      "loadstart",
      "loadedmetadata",
      "loadeddata",
      "canplay",
      "canplaythrough",
      "playing",
      "waiting",
      "stalled",
      "suspend",
      "seeking",
      "seeked",
      "pause",
      "play",
      "ended",
      "error",
      "ratechange",
      "durationchange",
      "emptied",
    ]) {
      this.video.addEventListener(type, this.handleMediaEvent);
    }
    this.video.addEventListener("timeupdate", this.handleTimeUpdate);
    document.addEventListener("visibilitychange", this.handleVisibilityChange);
    globalThis.addEventListener("focus", this.handleFocus);
    globalThis.addEventListener("blur", this.handleBlur);
    globalThis.addEventListener("error", this.handleWindowError);
    globalThis.addEventListener(
      "unhandledrejection",
      this.handleUnhandledRejection
    );
  }

  private removeListeners(): void {
    for (const type of [
      "loadstart",
      "loadedmetadata",
      "loadeddata",
      "canplay",
      "canplaythrough",
      "playing",
      "waiting",
      "stalled",
      "suspend",
      "seeking",
      "seeked",
      "pause",
      "play",
      "ended",
      "error",
      "ratechange",
      "durationchange",
      "emptied",
    ]) {
      this.video.removeEventListener(type, this.handleMediaEvent);
    }
    this.video.removeEventListener("timeupdate", this.handleTimeUpdate);
    document.removeEventListener(
      "visibilitychange",
      this.handleVisibilityChange
    );
    globalThis.removeEventListener("focus", this.handleFocus);
    globalThis.removeEventListener("blur", this.handleBlur);
    globalThis.removeEventListener("error", this.handleWindowError);
    globalThis.removeEventListener(
      "unhandledrejection",
      this.handleUnhandledRejection
    );
  }

  private readonly handleMediaEvent = (event: Event): void => {
    const type = event.type;
    const data = this.mediaSnapshot();
    if (type === "error") {
      this.error(`media:${type}`, data);
    } else if (type === "waiting" || type === "stalled") {
      this.warn(`media:${type}`, data);
    } else {
      this.log(`media:${type}`, data);
    }

    if (
      type === "play" ||
      type === "playing" ||
      type === "pause" ||
      type === "seeking" ||
      type === "seeked" ||
      type === "loadedmetadata" ||
      type === "ended" ||
      type === "emptied" ||
      type === "ratechange"
    ) {
      this.resetBaselines();
    }
  };

  private readonly handleTimeUpdate = (): void => {
    this.timeupdateCount += 1;
    this.windowTimeupdateCount += 1;
  };

  private readonly handleVisibilityChange = (): void => {
    this.log("page:visibility", {
      state: document.visibilityState,
      hidden: document.hidden,
      hasFocus: document.hasFocus(),
      ...this.compactContext(),
    });
    this.resetBaselines();
  };

  private readonly handleFocus = (): void => {
    this.log("page:focus", {
      hasFocus: document.hasFocus(),
      visibility: document.visibilityState,
    });
  };

  private readonly handleBlur = (): void => {
    this.log("page:blur", {
      hasFocus: document.hasFocus(),
      visibility: document.visibilityState,
    });
  };

  private readonly handleWindowError = (event: ErrorEvent): void => {
    this.error("window:error", {
      message: event.message,
      filename: event.filename,
      lineno: event.lineno,
      colno: event.colno,
      error: describePlayerError(event.error),
    });
  };

  private readonly handleUnhandledRejection = (
    event: PromiseRejectionEvent
  ): void => {
    this.warn("window:unhandled-rejection", {
      reason: describePlayerError(event.reason),
    });
  };

  private startRaf(): void {
    const tick = (now: number): void => {
      if (!this.running) {
        return;
      }

      if (document.visibilityState === "visible") {
        if (this.lastRafAt !== null) {
          const gap = now - this.lastRafAt;
          if (gap > 0) {
            this.windowRafFrames += 1;
            this.windowRafMaxGap = Math.max(this.windowRafMaxGap, gap);
            if (gap > 50) {
              this.windowRafSlow50 += 1;
              this.sessionRafSlow50 += 1;
            }
            if (gap > 100) {
              this.windowRafSlow100 += 1;
              this.sessionRafSlow100 += 1;
            }
            if (
              gap > RAF_GAP_LOG_MS &&
              now - this.lastRafLogAt > LOG_THROTTLE_MS
            ) {
              this.lastRafLogAt = now;
              this.warn("lag:raf-gap", {
                gapMs: round(gap, 1),
                ...this.compactContext(),
              });
            }
          }
        }
        this.lastRafAt = now;
      } else {
        this.lastRafAt = null;
      }

      this.rafId = globalThis.requestAnimationFrame(tick);
    };

    this.rafId = globalThis.requestAnimationFrame(tick);
  }

  private startVideoFrameCallback(): void {
    const video = this.video;
    if (typeof video.requestVideoFrameCallback !== "function") {
      return;
    }

    const onFrame = (
      now: number,
      metadata: {
        mediaTime?: number;
        presentedFrames?: number;
        processingDuration?: number;
      }
    ): void => {
      if (!this.running) {
        return;
      }

      this.windowVfcFrames += 1;
      this.sessionVfcFrames += 1;
      if (this.lastVfcAt !== null) {
        const gap = now - this.lastVfcAt;
        if (gap > 0) {
          this.windowVfcGapSum += gap;
          this.windowVfcGapCount += 1;
          this.windowVfcMaxGap = Math.max(this.windowVfcMaxGap, gap);
          this.sessionVfcMaxGap = Math.max(this.sessionVfcMaxGap, gap);
          if (gap > FRAME_GAP_LOG_MS) {
            this.windowVfcLongGaps += 1;
            this.sessionVfcLongGaps += 1;
            if (now - this.lastVfcLogAt > LOG_THROTTLE_MS) {
              this.lastVfcLogAt = now;
              this.warn("lag:video-frame-gap", {
                gapMs: round(gap, 1),
                mediaTime: metadata.mediaTime,
                presentedFrames: metadata.presentedFrames,
                processingDurationMs:
                  metadata.processingDuration === undefined
                    ? undefined
                    : round(metadata.processingDuration * 1000, 2),
                ...this.compactContext(),
              });
            }
          }
        }
      }
      this.lastVfcAt = now;
      this.vfcId = video.requestVideoFrameCallback?.(onFrame) ?? null;
    };

    this.vfcId = video.requestVideoFrameCallback?.(onFrame) ?? null;
  }

  private startLongTaskObserver(): void {
    if (typeof PerformanceObserver === "undefined") {
      return;
    }

    try {
      const observer = new PerformanceObserver(list => {
        if (document.visibilityState !== "visible") {
          return;
        }
        for (const entry of list.getEntries()) {
          this.warn("lag:long-task", {
            durationMs: round(entry.duration, 1),
            startTimeMs: round(entry.startTime, 1),
            name: entry.name,
            ...this.compactContext(),
          });
        }
      });
      observer.observe({ entryTypes: ["longtask"] });
      this.observer = observer;
    } catch {
      // Firefox/часть браузеров не поддерживают longtask.
    }
  }

  private sample(): void {
    if (!this.running) {
      return;
    }

    const now = performance.now();
    const video = this.video;
    if (document.visibilityState !== "visible" || video.paused || video.ended) {
      this.lastSampleAt = now;
      this.lastSampleCt = video.currentTime;
      this.lastQuality = readQuality(video);
      return;
    }

    const wallSec = (now - this.lastSampleAt) / 1000;
    const playedSec = video.currentTime - this.lastSampleCt;
    if (wallSec > 0 && wallSec <= 120) {
      const driftSec = wallSec - playedSec;
      this.sessionWallSec += wallSec;
      this.sessionPlayedSec += playedSec;
      this.sessionSamples += 1;
      this.windowWallSec += wallSec;
      this.windowPlayedSec += playedSec;
      this.windowSamples += 1;

      if (wallSec > 2) {
        this.warn("lag:sampling-gap", {
          wallSec: round(wallSec, 2),
          playedSec: round(playedSec, 3),
          ...this.compactContext(),
        });
      }

      if (Math.abs(driftSec) > DRIFT_LOG_MS) {
        this.warn("lag:clock-drift", {
          wallSec: round(wallSec, 2),
          playedSec: round(playedSec, 3),
          driftSec: round(driftSec, 3),
          ...this.compactContext(),
        });
      }
    }

    const quality = readQuality(video);
    if (quality && this.lastQuality) {
      const droppedDelta = quality.dropped - this.lastQuality.dropped;
      const corruptedDelta = quality.corrupted - this.lastQuality.corrupted;
      if (droppedDelta > 0 || corruptedDelta > 0) {
        this.warn("lag:dropped-frames", {
          droppedDelta,
          droppedTotal: quality.dropped,
          corruptedDelta,
          corruptedTotal: quality.corrupted,
          totalDelta: quality.total - this.lastQuality.total,
          totalFrames: quality.total,
          ...this.compactContext(),
        });
      }
    }
    this.lastQuality = quality;
    this.lastSampleAt = now;
    this.lastSampleCt = video.currentTime;

    if (now - this.lastSummaryAt >= SUMMARY_INTERVAL_MS) {
      this.emitSummary(now);
    }
  }

  private emitSummary(now: number): void {
    const windowMs = now - this.lastSummaryAt;
    const mediaResources = (
      performance.getEntriesByType("resource") as PerformanceResourceTiming[]
    ).filter(entry => /\/api\/SoundRequest\/cache\//.test(entry.name));
    const lastMedia = mediaResources.at(-1);
    const mediaResource = lastMedia
      ? {
          count: mediaResources.length,
          lastPath: (() => {
            try {
              return new URL(lastMedia.name).pathname;
            } catch {
              return lastMedia.name;
            }
          })(),
          durationMs: round(lastMedia.duration, 0),
          transferSize: lastMedia.transferSize,
          decodedBodySize: lastMedia.decodedBodySize,
          initiatorType: lastMedia.initiatorType,
        }
      : null;

    this.log("sample:summary", {
      windowMs: round(windowMs, 0),
      session: this.sessionSnapshot(),
      window: {
        wallSec: round(this.windowWallSec, 2),
        playedSec: round(this.windowPlayedSec, 3),
        driftSec: round(this.windowWallSec - this.windowPlayedSec, 3),
        samples: this.windowSamples,
        timeupdateEvents: this.windowTimeupdateCount,
      },
      media: this.mediaSnapshot(),
      layout: this.layoutSnapshot(),
      playback: {
        rvfcWindowFrames: this.windowVfcFrames,
        rvfcWindowAvgGapMs:
          this.windowVfcGapCount > 0
            ? round(this.windowVfcGapSum / this.windowVfcGapCount, 1)
            : null,
        rvfcWindowMaxGapMs: round(this.windowVfcMaxGap, 1),
        rvfcWindowLongGaps: this.windowVfcLongGaps,
        rvfcSessionFrames: this.sessionVfcFrames,
        rvfcSessionLongGaps: this.sessionVfcLongGaps,
        rvfcSessionMaxGapMs: round(this.sessionVfcMaxGap, 1),
        rafWindowFrames: this.windowRafFrames,
        rafWindowMaxGapMs: round(this.windowRafMaxGap, 1),
        rafWindowSlow50: this.windowRafSlow50,
        rafWindowSlow100: this.windowRafSlow100,
        rafSessionSlow50: this.sessionRafSlow50,
        rafSessionSlow100: this.sessionRafSlow100,
      },
      memory: this.memorySnapshot(),
      mediaRequests: mediaResource,
    });

    this.windowWallSec = 0;
    this.windowPlayedSec = 0;
    this.windowSamples = 0;
    this.windowTimeupdateCount = 0;
    this.windowVfcFrames = 0;
    this.windowVfcGapSum = 0;
    this.windowVfcGapCount = 0;
    this.windowVfcMaxGap = 0;
    this.windowVfcLongGaps = 0;
    this.windowRafFrames = 0;
    this.windowRafMaxGap = 0;
    this.windowRafSlow50 = 0;
    this.windowRafSlow100 = 0;
    this.lastSummaryAt = now;
  }

  private sessionSnapshot(): Record<string, number> {
    return {
      wallSec: round(this.sessionWallSec, 2),
      playedSec: round(this.sessionPlayedSec, 3),
      driftSec: round(this.sessionWallSec - this.sessionPlayedSec, 3),
      samples: this.sessionSamples,
      vfcFrames: this.sessionVfcFrames,
      vfcLongGaps: this.sessionVfcLongGaps,
      vfcMaxGapMs: round(this.sessionVfcMaxGap, 1),
      rafSlow50: this.sessionRafSlow50,
      rafSlow100: this.sessionRafSlow100,
    };
  }

  private mediaSnapshot(): Record<string, unknown> {
    const video = this.video;
    const buffered = readBuffered(video);
    const bufferEnd =
      buffered.length > 0 ? buffered[buffered.length - 1][1] : 0;
    const error = video.error;
    return {
      currentTime: round(video.currentTime, 3),
      duration: Number.isFinite(video.duration)
        ? round(video.duration, 3)
        : null,
      paused: video.paused,
      ended: video.ended,
      readyState: video.readyState,
      networkState: video.networkState,
      buffered,
      bufferAhead: round(Math.max(0, bufferEnd - video.currentTime), 2),
      videoWidth: video.videoWidth,
      videoHeight: video.videoHeight,
      muted: video.muted,
      volume: round(video.volume, 3),
      playbackRate: video.playbackRate,
      src: video.currentSrc || video.getAttribute("src") || null,
      error: error ? { code: error.code, message: error.message } : null,
      quality: readQuality(video),
    };
  }

  private compactContext(): Record<string, unknown> {
    const video = this.video;
    const buffered = readBuffered(video);
    const bufferEnd =
      buffered.length > 0 ? buffered[buffered.length - 1][1] : 0;
    return {
      currentTime: round(video.currentTime, 3),
      paused: video.paused,
      ended: video.ended,
      readyState: video.readyState,
      networkState: video.networkState,
      bufferAhead: round(Math.max(0, bufferEnd - video.currentTime), 2),
      muted: video.muted,
      volume: round(video.volume, 3),
      visibility: document.visibilityState,
      hasFocus: document.hasFocus(),
    };
  }

  private layoutSnapshot(): Record<string, unknown> {
    const video = this.video;
    const rect = video.getBoundingClientRect();
    return {
      viewport: [globalThis.innerWidth, globalThis.innerHeight],
      dpr: round(globalThis.devicePixelRatio, 2),
      screen: [globalThis.screen?.width ?? 0, globalThis.screen?.height ?? 0],
      videoRect: [
        round(rect.left, 1),
        round(rect.top, 1),
        round(rect.width, 1),
        round(rect.height, 1),
      ],
      hostClass: video.parentElement?.className ?? null,
    };
  }

  private memorySnapshot(): Record<string, number> | null {
    const memory = (performance as Performance & { memory?: PerformanceMemory })
      .memory;
    if (!memory) {
      return null;
    }
    return {
      usedMB: round(memory.usedJSHeapSize / 1024 / 1024, 1),
      totalMB: round(memory.totalJSHeapSize / 1024 / 1024, 1),
      limitMB: round(memory.jsHeapSizeLimit / 1024 / 1024, 1),
    };
  }

  private environmentSnapshot(): Record<string, unknown> {
    const navigatorWithExtras = navigator as Navigator & {
      deviceMemory?: number;
      connection?: {
        effectiveType?: string;
        downlink?: number;
        rtt?: number;
        saveData?: boolean;
      };
      userActivation?: { isActive?: boolean; hasBeenActive?: boolean };
    };
    return {
      href: globalThis.location?.href ?? "",
      userAgent: navigator.userAgent,
      hardwareConcurrency: navigator.hardwareConcurrency,
      deviceMemory: navigatorWithExtras.deviceMemory ?? null,
      dpr: round(globalThis.devicePixelRatio, 2),
      screen: [globalThis.screen?.width ?? 0, globalThis.screen?.height ?? 0],
      viewport: [globalThis.innerWidth, globalThis.innerHeight],
      visibility: document.visibilityState,
      hasFocus: document.hasFocus(),
      userActivation: navigatorWithExtras.userActivation
        ? {
            isActive: navigatorWithExtras.userActivation.isActive,
            hasBeenActive: navigatorWithExtras.userActivation.hasBeenActive,
          }
        : null,
      connection: navigatorWithExtras.connection
        ? {
            effectiveType: navigatorWithExtras.connection.effectiveType,
            downlink: navigatorWithExtras.connection.downlink,
            rtt: navigatorWithExtras.connection.rtt,
            saveData: navigatorWithExtras.connection.saveData,
          }
        : null,
      memory: this.memorySnapshot(),
      videoElement: {
        tag: this.video.tagName,
        controls: this.video.controls,
        preload: this.video.preload,
        autoplay: this.video.autoplay,
        playsInline: this.video.playsInline,
        style: {
          width: this.video.style.width,
          height: this.video.style.height,
          objectFit: this.video.style.objectFit,
          display: this.video.style.display,
        },
      },
    };
  }
}
