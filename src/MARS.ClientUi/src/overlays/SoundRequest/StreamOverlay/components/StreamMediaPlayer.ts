import type { CSSProperties } from "react";

import {
  StreamPlayerDiagnostics,
  describePlayerError,
  playerDebugEnabled,
} from "./playerDebug";

export interface StreamMediaPlayerView {
  width: string | number;
  height: string | number;
  style?: CSSProperties;
  /** По умолчанию contain; cover растягивает кадр на оставшееся место без полос. */
  objectFit?: CSSProperties["objectFit"];
}

export interface StreamMediaPlayerSyncState {
  sourceKey: string;
  sourceUrl?: string;
  isPlaying: boolean;
  isMainPlayer: boolean;
  isMuted: boolean;
  volume: number;
  seekRevision: number;
  confirmedSeconds: number;
  durationSeconds: number;
  view: StreamMediaPlayerView;
}

export interface StreamMediaPlayerHandlers {
  onStarted: () => void;
  onEnded: () => void;
  onError: () => void;
  onTimeUpdate: (seconds: number) => void;
}

const isAutoplayBlocked = (error: unknown): boolean => {
  if (typeof error !== "object" || error === null) {
    return false;
  }

  return (error as { name?: string }).name === "NotAllowedError";
};

/**
 * Собственный медиаплеер SoundRequest.
 *
 * Владеет одним постоянным `<video>`-элементом и управляет им императивно,
 * вне React-рендера: частые обновления прогресса не пересоздают элемент и не
 * дёргают атрибуты. На паузе вызывается только `pause()` — источник и буфер не
 * сбрасываются, элемент не удаляется. В скрытых режимах элемент остаётся в
 * своей раскладке и просто получает `opacity: 0` через CSS.
 */
export class StreamMediaPlayer {
  private readonly video: HTMLVideoElement;
  private readonly handlers: StreamMediaPlayerHandlers;
  private readonly diagnostics: StreamPlayerDiagnostics | null = null;
  private isAttached = false;
  private sourceKey: string | null = null;
  private sourceUrl: string | null = null;
  private seekRevision = 0;
  private pendingSeekSeconds: number | null = null;
  private durationSeconds = 0;
  private isPlaying = false;
  private requestedPlaying = false;
  private isMainPlayer = true;
  private logicalMuted = false;
  private fallbackMuted = false;
  private hasEnded = false;
  private hasStarted = false;
  private lastLoggedVolume: number | null = null;
  private viewSignature = "";
  private gestureCleanup: (() => void) | null = null;

  constructor(handlers: StreamMediaPlayerHandlers) {
    this.handlers = handlers;
    this.video = document.createElement("video");
    this.video.controls = false;
    this.video.playsInline = true;
    this.video.preload = "auto";
    this.video.style.width = "100%";
    this.video.style.height = "100%";
    this.video.style.objectFit = "contain";
    this.video.style.display = "block";

    if (playerDebugEnabled()) {
      this.diagnostics = new StreamPlayerDiagnostics(this.video);
      this.diagnostics.log("engine:created", {
        preload: this.video.preload,
        playsInline: this.video.playsInline,
      });
    }

    this.video.addEventListener("timeupdate", this.handleTimeUpdate);
    this.video.addEventListener("loadedmetadata", this.handleLoadedMetadata);
    this.video.addEventListener("canplay", this.handleCanPlay);
    this.video.addEventListener("ended", this.handleEnded);
    this.video.addEventListener("error", this.handleError);
    this.video.addEventListener("pause", this.handlePause);
    this.video.addEventListener("play", this.handlePlay);
  }

  logDebug(type: string, data?: Record<string, unknown>): void {
    this.diagnostics?.log(type, data);
  }

  attach(host: HTMLElement): void {
    this.isAttached = true;

    if (this.video.parentElement !== host) {
      host.appendChild(this.video);
    }

    this.diagnostics?.start();
    this.diagnostics?.log("engine:attach", {
      hostClass: host.className ?? null,
      videoConnected: this.video.isConnected,
      isPlaying: this.isPlaying,
      sourceUrl: this.sourceUrl,
    });

    if (this.isPlaying) {
      this.ensurePlayback("attach");
    }
  }

  detach(): void {
    this.diagnostics?.log("engine:detach", {
      videoConnected: this.video.isConnected,
      isPlaying: this.isPlaying,
      currentTime: this.video.currentTime,
    });
    this.isAttached = false;
    this.clearGestureRestore();
    this.video.pause();
    this.diagnostics?.stop();
  }

  getCurrentTime(): number {
    const seconds = this.video.currentTime;
    return Number.isFinite(seconds) && seconds >= 0 ? seconds : 0;
  }

  setVolume(volume: number): void {
    this.applyVolume(volume);
  }

  /**
   * Применяет снимок состояния. Ничего не делает с media, если изменился
   * только прогресс: перемотка выполняется лишь по новой версии `seekRevision`
   * или при смене источника.
   */
  sync(state: StreamMediaPlayerSyncState): void {
    const previous = {
      sourceKey: this.sourceKey,
      sourceUrl: this.sourceUrl,
      seekRevision: this.seekRevision,
      isPlaying: this.isPlaying,
      requestedPlaying: this.requestedPlaying,
      isMainPlayer: this.isMainPlayer,
      logicalMuted: this.logicalMuted,
    };

    this.isMainPlayer = state.isMainPlayer;
    this.logicalMuted = state.isMuted;
    this.durationSeconds = state.durationSeconds;
    this.requestedPlaying = state.isPlaying;
    this.applyVolume(state.volume);
    this.applyView(state.view);

    if (state.isMainPlayer !== previous.isMainPlayer) {
      this.diagnostics?.log("state:main-player", {
        value: state.isMainPlayer,
      });
    }
    if (state.isMuted !== previous.logicalMuted) {
      this.diagnostics?.log("state:muted-flag", { value: state.isMuted });
    }

    const nextSourceUrl = state.sourceUrl ?? null;
    const sourceChanged =
      state.sourceKey !== this.sourceKey || nextSourceUrl !== this.sourceUrl;
    let restart = false;

    if (sourceChanged) {
      this.sourceKey = state.sourceKey;
      this.sourceUrl = nextSourceUrl;
      this.seekRevision = state.seekRevision;
      this.pendingSeekSeconds = state.confirmedSeconds;
      this.hasEnded = false;
      this.hasStarted = false;
      this.setFallbackMuted(false);
      this.diagnostics?.log("state:source-change", {
        previousSourceKey: previous.sourceKey,
        sourceKey: state.sourceKey,
        previousSourceUrl: previous.sourceUrl,
        sourceUrl: nextSourceUrl,
        confirmedSeconds: state.confirmedSeconds,
        seekRevision: state.seekRevision,
        durationSeconds: state.durationSeconds,
      });
      this.applySource(nextSourceUrl);
      this.applyPendingSeek();
      restart = true;
    } else if (state.seekRevision !== this.seekRevision) {
      this.seekRevision = state.seekRevision;
      this.pendingSeekSeconds = state.confirmedSeconds;
      this.hasEnded = false;
      this.diagnostics?.log("state:seek-revision", {
        previousSeekRevision: previous.seekRevision,
        seekRevision: state.seekRevision,
        targetSeconds: state.confirmedSeconds,
      });
      restart = this.applyPendingSeek();
    }

    this.applyMuted();

    const wasPlaying = this.isPlaying;
    this.isPlaying = state.isPlaying && Boolean(nextSourceUrl);

    if (
      state.isPlaying !== previous.requestedPlaying ||
      this.isPlaying !== previous.isPlaying
    ) {
      this.diagnostics?.log("state:playing", {
        requested: state.isPlaying,
        effective: this.isPlaying,
        hasSource: Boolean(nextSourceUrl),
        isMainPlayer: this.isMainPlayer,
      });
    }

    if (
      !sourceChanged &&
      wasPlaying &&
      !this.isPlaying &&
      this.isMainPlayer &&
      this.sourceUrl
    ) {
      this.reportExactProgress();
    }

    if (!this.isPlaying) {
      this.video.pause();
    } else if (restart || !wasPlaying) {
      this.ensurePlayback(restart ? "sync-restart" : "sync-start");
    }
  }

  private applySource(url: string | null): void {
    const video = this.video;

    if (!url) {
      const hadSource = video.hasAttribute("src");
      this.diagnostics?.log("source:clear", { hadSource });
      video.pause();
      if (hadSource) {
        video.removeAttribute("src");
        video.load();
      }
      return;
    }

    if (video.getAttribute("src") !== url) {
      this.diagnostics?.log("source:load", { url, sameUrl: false });
      video.src = url;
      return;
    }

    // Тот же файл, но новый элемент очереди: перезапускаем с начала/позиции.
    this.diagnostics?.log("source:reload-same-url", { url });
    video.load();
  }

  private applyPendingSeek(): boolean {
    const target = this.pendingSeekSeconds;
    if (target === null || !this.sourceUrl) {
      return false;
    }

    const video = this.video;
    const maximum =
      Number.isFinite(video.duration) && video.duration > 0
        ? video.duration
        : this.durationSeconds;
    const clamped =
      maximum > 0
        ? Math.min(Math.max(target, 0), maximum)
        : Math.max(target, 0);
    const previousTime = video.currentTime;

    try {
      if (Math.abs(video.currentTime - clamped) > 0.05) {
        video.currentTime = clamped;
      }
      this.pendingSeekSeconds = null;
      this.hasEnded = false;
      this.diagnostics?.log("seek:applied", {
        targetSeconds: target,
        clampedSeconds: clamped,
        previousTime,
        currentTime: video.currentTime,
        changed: Math.abs(previousTime - clamped) > 0.05,
        readyState: video.readyState,
        networkState: video.networkState,
      });
      return true;
    } catch (error) {
      // Метаданные ещё не готовы: повторим на loadedmetadata.
      this.diagnostics?.warn("seek:failed", {
        targetSeconds: target,
        error: describePlayerError(error),
        readyState: video.readyState,
      });
      console.warn("[SoundRequest] Не удалось применить перемотку:", error);
      return false;
    }
  }

  private applyVolume(volume: number): void {
    if (!Number.isFinite(volume)) {
      return;
    }

    const normalized = Math.min(Math.max(volume / 100, 0), 1);
    if (
      this.lastLoggedVolume === null ||
      Math.abs(this.lastLoggedVolume - normalized) > 0.001
    ) {
      this.diagnostics?.log("state:volume", {
        percent: volume,
        normalized,
        previous: this.lastLoggedVolume,
        mediaVolume: this.video.volume,
      });
      this.lastLoggedVolume = normalized;
    }
    if (Math.abs(this.video.volume - normalized) > 0.001) {
      this.video.volume = normalized;
    }
  }

  private applyMuted(): void {
    const muted = !this.isMainPlayer || this.logicalMuted || this.fallbackMuted;
    if (this.video.muted !== muted) {
      this.video.muted = muted;
      this.diagnostics?.log("media:muted", {
        muted,
        logicalMuted: this.logicalMuted,
        fallbackMuted: this.fallbackMuted,
        isMainPlayer: this.isMainPlayer,
      });
    }
  }

  private applyView(view: StreamMediaPlayerView): void {
    const signature = [
      view.width,
      view.height,
      view.objectFit ?? "contain",
      JSON.stringify(view.style ?? {}),
    ].join("|");

    if (signature === this.viewSignature) {
      return;
    }
    this.viewSignature = signature;

    this.diagnostics?.log("state:view", {
      width: view.width,
      height: view.height,
      objectFit: view.objectFit ?? "contain",
      style: view.style ?? null,
    });

    const style = this.video.style;
    style.width =
      typeof view.width === "number" ? `${view.width}px` : view.width;
    style.height =
      typeof view.height === "number" ? `${view.height}px` : view.height;
    style.objectFit = view.objectFit ?? "contain";
    if (view.style) {
      Object.assign(style, view.style);
    }
  }

  private ensurePlayback(reason: string): void {
    if (!this.isAttached || !this.isPlaying || !this.sourceUrl) {
      this.diagnostics?.log("play:skip", {
        reason,
        attached: this.isAttached,
        isPlaying: this.isPlaying,
        hasSource: Boolean(this.sourceUrl),
      });
      return;
    }

    const video = this.video;
    if (this.hasEnded || video.ended) {
      this.diagnostics?.log("play:skip", {
        reason,
        hasEnded: this.hasEnded,
        ended: video.ended,
      });
      return;
    }

    this.applyMuted();
    this.diagnostics?.log("play:call", {
      reason,
      currentTime: video.currentTime,
      paused: video.paused,
      readyState: video.readyState,
      networkState: video.networkState,
      muted: video.muted,
      fallbackMuted: this.fallbackMuted,
      logicalMuted: this.logicalMuted,
      isMainPlayer: this.isMainPlayer,
    });

    const startedAt = performance.now();
    try {
      const promise = video.play();
      if (promise && typeof promise.then === "function") {
        promise.then(
          () => {
            this.diagnostics?.log("play:resolved", {
              reason,
              elapsedMs: Math.round(performance.now() - startedAt),
              currentTime: video.currentTime,
              paused: video.paused,
              readyState: video.readyState,
              networkState: video.networkState,
              muted: video.muted,
              fallbackMuted: this.fallbackMuted,
            });
          },
          error => {
            this.diagnostics?.warn("play:rejected", {
              reason,
              elapsedMs: Math.round(performance.now() - startedAt),
              error: describePlayerError(error),
              muted: video.muted,
              fallbackMuted: this.fallbackMuted,
              isMainPlayer: this.isMainPlayer,
              readyState: video.readyState,
              networkState: video.networkState,
            });
            if (this.isAttached) {
              this.handlePlayFailure(error);
            }
          }
        );
      }
    } catch (error) {
      this.diagnostics?.warn("play:threw", {
        reason,
        error: describePlayerError(error),
      });
      this.handlePlayFailure(error);
    }
  }

  private handlePlayFailure(error: unknown): void {
    const blocked = isAutoplayBlocked(error);
    if (!this.isPlaying) {
      this.diagnostics?.log("play:failure-ignored", {
        reason: "not-playing",
        blocked,
      });
      return;
    }

    const video = this.video;
    if (blocked && !video.muted && this.isMainPlayer && !this.fallbackMuted) {
      this.diagnostics?.log("play:failure-fallback", {
        blocked,
        muted: video.muted,
        isMainPlayer: this.isMainPlayer,
        fallbackMuted: this.fallbackMuted,
      });
      this.setFallbackMuted(true);
      this.applyMuted();
      this.retryPlayMuted();
    } else {
      this.diagnostics?.log("play:failure-handled", {
        blocked,
        muted: video.muted,
        isMainPlayer: this.isMainPlayer,
        fallbackMuted: this.fallbackMuted,
      });
    }
  }

  private retryPlayMuted(): void {
    this.diagnostics?.log("play:retry-muted", {
      currentTime: this.video.currentTime,
      muted: this.video.muted,
      readyState: this.video.readyState,
      networkState: this.video.networkState,
    });
    let retryStartedAt = 0;
    try {
      retryStartedAt = performance.now();
      const promise = this.video.play();
      if (promise && typeof promise.then === "function") {
        promise.then(
          () => {
            this.diagnostics?.log("play:retry-resolved", {
              elapsedMs: Math.round(performance.now() - retryStartedAt),
              muted: this.video.muted,
              paused: this.video.paused,
              readyState: this.video.readyState,
            });
          },
          error => {
            this.diagnostics?.warn("play:retry-rejected", {
              elapsedMs: Math.round(performance.now() - retryStartedAt),
              error: describePlayerError(error),
              muted: this.video.muted,
              readyState: this.video.readyState,
            });
          }
        );
      }
    } catch (error) {
      // Синхронный отказ оставляем до следующего события готовности/жеста.
      this.diagnostics?.warn("play:retry-threw", {
        error: describePlayerError(error),
      });
    }
  }

  private setFallbackMuted(value: boolean): void {
    if (this.fallbackMuted === value) {
      return;
    }
    this.fallbackMuted = value;
    this.diagnostics?.log("fallback:changed", { fallbackMuted: value });

    if (value) {
      this.registerGestureRestore();
    } else {
      this.clearGestureRestore();
    }
  }

  private registerGestureRestore(): void {
    if (this.gestureCleanup) {
      return;
    }

    const restoreSound = (event: Event) => {
      this.diagnostics?.log("gesture:restore", {
        eventType: event.type,
        fallbackMuted: this.fallbackMuted,
        logicalMuted: this.logicalMuted,
        isMainPlayer: this.isMainPlayer,
        currentTime: this.video.currentTime,
        muted: this.video.muted,
      });
      this.clearGestureRestore();
      this.fallbackMuted = false;
      this.applyMuted();
      this.ensurePlayback("gesture-restore");
    };

    document.addEventListener("pointerdown", restoreSound, { once: true });
    document.addEventListener("keydown", restoreSound, { once: true });
    this.gestureCleanup = () => {
      document.removeEventListener("pointerdown", restoreSound);
      document.removeEventListener("keydown", restoreSound);
    };
  }

  private clearGestureRestore(): void {
    this.gestureCleanup?.();
    this.gestureCleanup = null;
  }

  private reportExactProgress(): void {
    const seconds = this.video.currentTime;
    if (Number.isFinite(seconds) && seconds >= 0) {
      this.handlers.onTimeUpdate(seconds);
    }
  }

  private readonly handleTimeUpdate = (): void => {
    if (!this.isMainPlayer || !this.sourceUrl) {
      return;
    }

    const seconds = this.video.currentTime;
    if (!Number.isFinite(seconds) || seconds < 0) {
      return;
    }

    this.handlers.onTimeUpdate(seconds);
  };

  private readonly handleLoadedMetadata = (): void => {
    this.applyPendingSeek();
    if (this.isPlaying) {
      this.ensurePlayback("loadedmetadata");
    }
  };

  private readonly handleCanPlay = (): void => {
    if (this.isPlaying) {
      this.ensurePlayback("canplay");
    }
  };

  private readonly handleEnded = (): void => {
    this.hasEnded = true;
    if (this.isMainPlayer) {
      this.handlers.onEnded();
    }
  };

  private readonly handleError = (): void => {
    if (this.isMainPlayer) {
      this.handlers.onError();
    }
  };

  private readonly handlePause = (): void => {
    if (
      !this.isAttached ||
      !this.isPlaying ||
      this.hasEnded ||
      this.video.ended
    ) {
      return;
    }

    this.ensurePlayback("internal-pause");
  };

  private readonly handlePlay = (): void => {
    this.hasEnded = false;
    if (this.isMainPlayer && !this.hasStarted) {
      this.hasStarted = true;
      this.handlers.onStarted();
    }
  };
}
