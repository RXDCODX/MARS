import { useEffect, useMemo, useRef, useState } from "react";

import { parseDurationToSeconds } from "../utils";

/** Шаг обновления React-состояния для подписей и кольцевых прогрессов. */
const PROGRESS_UI_STEP_MS = 200;
/** Дрейф больше этого порога означает перемотку, буферизацию или паузу на сервере. */
const RESYNC_THRESHOLD_SECONDS = 1.5;

interface UseTrackProgressProperties {
  durationSec: number;
  isPlaying: boolean;
  trackId?: string;
  /** ISO 8601 или hh:mm:ss из состояния сервера. */
  initialProgress?: string;
  /** Покадровый callback для прямой записи CSS-переменной без ререндера. */
  onFrame?: (progressRatio: number) => void;
}

interface ProgressAnchor {
  key: string;
  ratio: number;
  atMs: number;
  playing: boolean;
  initialProgress: string;
}

const clampRatio = (ratio: number): number => {
  if (!Number.isFinite(ratio)) {
    return 0;
  }

  return Math.min(Math.max(ratio, 0), 1);
};

const parseProgressRatio = (
  durationSec: number,
  initialProgress?: string
): number => {
  if (!initialProgress || !Number.isFinite(durationSec) || durationSec <= 0) {
    return 0;
  }

  try {
    return clampRatio(parseDurationToSeconds(initialProgress) / durationSec);
  } catch {
    return 0;
  }
};

const computeRatio = (
  anchor: ProgressAnchor,
  now: number,
  durationSec: number
): number => {
  if (!anchor.playing || !Number.isFinite(durationSec) || durationSec <= 0) {
    return clampRatio(anchor.ratio);
  }

  const elapsedSeconds = Math.max(0, now - anchor.atMs) / 1000;
  return clampRatio(anchor.ratio + elapsedSeconds / durationSec);
};

const createEmptyAnchor = (initialProgress = ""): ProgressAnchor => ({
  key: "",
  ratio: 0,
  atMs: Date.now(),
  playing: false,
  initialProgress,
});

export function useTrackProgress({
  durationSec,
  isPlaying,
  trackId,
  initialProgress,
  onFrame,
}: UseTrackProgressProperties) {
  const trackKey =
    trackId && Number.isFinite(durationSec) && durationSec > 0
      ? `${trackId}:${durationSec}`
      : "";
  const progressText = initialProgress ?? "";

  const initialRatio = useMemo(
    () => (trackKey ? parseProgressRatio(durationSec, progressText) : 0),
    [durationSec, progressText, trackKey]
  );

  const [progress, setProgress] = useState<number>(initialRatio);
  const anchorReference = useRef<ProgressAnchor>(
    trackKey
      ? {
          key: trackKey,
          ratio: initialRatio,
          atMs: Date.now(),
          playing: isPlaying,
          initialProgress: progressText,
        }
      : createEmptyAnchor(progressText)
  );
  const onFrameReference = useRef(onFrame);
  onFrameReference.current = onFrame;

  // Синхронизация с фактическим прогрессом сервера/трека.
  useEffect(() => {
    const now = Date.now();
    const previous = anchorReference.current;
    const isNewTrack = previous.key !== trackKey;

    if (!trackKey) {
      const empty = createEmptyAnchor(progressText);
      anchorReference.current = empty;
      setProgress(0);
      onFrameReference.current?.(0);
      return;
    }

    const serverRatio = parseProgressRatio(durationSec, progressText);
    let next: ProgressAnchor;

    if (isNewTrack) {
      next = {
        key: trackKey,
        ratio: serverRatio,
        atMs: now,
        playing: isPlaying,
        initialProgress: progressText,
      };
    } else {
      const previousRatio = computeRatio(previous, now, durationSec);
      const progressChanged = previous.initialProgress !== progressText;

      if (progressChanged) {
        const driftSeconds =
          Math.abs(previousRatio - serverRatio) * durationSec;

        if (!isPlaying || driftSeconds >= RESYNC_THRESHOLD_SECONDS) {
          next = {
            key: trackKey,
            ratio: serverRatio,
            atMs: now,
            playing: isPlaying,
            initialProgress: progressText,
          };
        } else {
          next = {
            ...previous,
            initialProgress: progressText,
            playing: isPlaying,
            atMs: isPlaying ? previous.atMs : now,
            ratio: isPlaying ? previous.ratio : previousRatio,
          };
        }
      } else if (previous.playing !== isPlaying) {
        // Пауза замораживает на текущей позиции, продолжение стартует с неё же.
        next = {
          ...previous,
          ratio: previousRatio,
          atMs: now,
          playing: isPlaying,
          initialProgress: progressText,
        };
      } else {
        next = previous;
      }
    }

    anchorReference.current = next;
    const nextRatio = computeRatio(next, now, durationSec);
    setProgress(nextRatio);
    onFrameReference.current?.(nextRatio);
  }, [durationSec, isPlaying, progressText, trackKey]);

  // Плавное движение и покадровая передача прогресса в UI.
  useEffect(() => {
    if (!trackKey || !durationSec) {
      return;
    }

    if (!isPlaying) {
      const frozenRatio = clampRatio(anchorReference.current.ratio);
      setProgress(frozenRatio);
      onFrameReference.current?.(frozenRatio);
      return;
    }

    let frameId = 0;
    let lastUiUpdate = 0;

    const tick = () => {
      const now = Date.now();
      const ratio = computeRatio(anchorReference.current, now, durationSec);

      onFrameReference.current?.(ratio);

      if (now - lastUiUpdate >= PROGRESS_UI_STEP_MS) {
        lastUiUpdate = now;
        setProgress(ratio);
      }

      frameId = requestAnimationFrame(tick);
    };

    frameId = requestAnimationFrame(tick);

    return () => cancelAnimationFrame(frameId);
  }, [durationSec, isPlaying, trackKey]);

  return progress;
}
