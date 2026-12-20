import type { CSSProperties } from "react";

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
  private isAttached = false;
  private sourceKey: string | null = null;
  private sourceUrl: string | null = null;
  private seekRevision = 0;
  private pendingSeekSeconds: number | null = null;
  private durationSeconds = 0;
  private isPlaying = false;
  private isMainPlayer = true;
  private logicalMuted = false;
  private fallbackMuted = false;
  private hasEnded = false;
  private hasStarted = false;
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

    this.video.addEventListener("timeupdate", this.handleTimeUpdate);
    this.video.addEventListener("loadedmetadata", this.handleLoadedMetadata);
    this.video.addEventListener("canplay", this.handleCanPlay);
    this.video.addEventListener("ended", this.handleEnded);
    this.video.addEventListener("error", this.handleError);
    this.video.addEventListener("pause", this.handlePause);
    this.video.addEventListener("play", this.handlePlay);
  }

  attach(host: HTMLElement): void {
    this.isAttached = true;

    if (this.video.parentElement !== host) {
      host.appendChild(this.video);
    }

    if (this.isPlaying) {
      this.ensurePlayback();
    }
  }

  detach(): void {
    this.isAttached = false;
    this.clearGestureRestore();
    this.video.pause();
  }

  getCurrentTime(): number {
    const seconds = this.video.currentTime;
    return Number.isFinite(seconds) && seconds >= 0 ? seconds : 0;
  }

  /**
   * Применяет снимок состояния. Ничего не делает с media, если изменился
   * только прогресс: перемотка выполняется лишь по новой версии `seekRevision`
   * или при смене источника.
   */
  sync(state: StreamMediaPlayerSyncState): void {
    this.isMainPlayer = state.isMainPlayer;
    this.logicalMuted = state.isMuted;
    this.durationSeconds = state.durationSeconds;
    this.applyVolume(state.volume);
    this.applyView(state.view);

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
      this.applySource(nextSourceUrl);
      this.applyPendingSeek();
      restart = true;
    } else if (state.seekRevision !== this.seekRevision) {
      this.seekRevision = state.seekRevision;
      this.pendingSeekSeconds = state.confirmedSeconds;
      this.hasEnded = false;
      restart = this.applyPendingSeek();
    }

    this.applyMuted();

    const wasPlaying = this.isPlaying;
    this.isPlaying = state.isPlaying && Boolean(nextSourceUrl);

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
      this.ensurePlayback();
    }
  }

  private applySource(url: string | null): void {
    const video = this.video;

    if (!url) {
      video.pause();
      if (video.hasAttribute("src")) {
        video.removeAttribute("src");
        video.load();
      }
      return;
    }

    if (video.getAttribute("src") !== url) {
      video.src = url;
      return;
    }

    // Тот же файл, но новый элемент очереди: перезапускаем с начала/позиции.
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

    try {
      if (Math.abs(video.currentTime - clamped) > 0.05) {
        video.currentTime = clamped;
      }
      this.pendingSeekSeconds = null;
      this.hasEnded = false;
      return true;
    } catch (error) {
      // Метаданные ещё не готовы: повторим на loadedmetadata.
      console.warn("[SoundRequest] Не удалось применить перемотку:", error);
      return false;
    }
  }

  private applyVolume(volume: number): void {
    if (!Number.isFinite(volume)) {
      return;
    }

    const normalized = Math.min(Math.max(volume / 100, 0), 1);
    if (Math.abs(this.video.volume - normalized) > 0.001) {
      this.video.volume = normalized;
    }
  }

  private applyMuted(): void {
    const muted = !this.isMainPlayer || this.logicalMuted || this.fallbackMuted;
    if (this.video.muted !== muted) {
      this.video.muted = muted;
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

  private ensurePlayback(): void {
    if (!this.isAttached || !this.isPlaying || !this.sourceUrl) {
      return;
    }

    const video = this.video;
    if (this.hasEnded || video.ended) {
      return;
    }

    this.applyMuted();

    try {
      const promise = video.play();
      if (promise && typeof promise.catch === "function") {
        promise.catch(error => {
          if (this.isAttached) {
            this.handlePlayFailure(error);
          }
        });
      }
    } catch (error) {
      this.handlePlayFailure(error);
    }
  }

  private handlePlayFailure(error: unknown): void {
    if (!this.isPlaying) {
      return;
    }

    const video = this.video;
    if (
      isAutoplayBlocked(error) &&
      !video.muted &&
      this.isMainPlayer &&
      !this.fallbackMuted
    ) {
      this.setFallbackMuted(true);
      this.applyMuted();
      this.retryPlayMuted();
    }
  }

  private retryPlayMuted(): void {
    try {
      const promise = this.video.play();
      if (promise && typeof promise.catch === "function") {
        promise.catch(() => {
          // Браузер может отклонить и muted-play; повторим на жесте/готовности.
        });
      }
    } catch {
      // Синхронный отказ оставляем до следующего события готовности/жеста.
    }
  }

  private setFallbackMuted(value: boolean): void {
    if (this.fallbackMuted === value) {
      return;
    }
    this.fallbackMuted = value;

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

    const restoreSound = () => {
      this.clearGestureRestore();
      this.fallbackMuted = false;
      this.applyMuted();
      this.ensurePlayback();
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
      this.ensurePlayback();
    }
  };

  private readonly handleCanPlay = (): void => {
    if (this.isPlaying) {
      this.ensurePlayback();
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

    this.ensurePlayback();
  };

  private readonly handlePlay = (): void => {
    this.hasEnded = false;
    if (this.isMainPlayer && !this.hasStarted) {
      this.hasStarted = true;
      this.handlers.onStarted();
    }
  };
}
