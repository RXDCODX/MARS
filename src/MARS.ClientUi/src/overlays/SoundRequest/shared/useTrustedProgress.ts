import { useEffect, useRef, useState } from "react";

/** Сколько полосе разрешено двигаться вперёд без свежего подтверждения. */
export const PROGRESS_TRUST_WINDOW_MS = 500;
const UI_UPDATE_INTERVAL_MS = 200;

interface ProgressAnchor {
  key: string;
  confirmedSeconds: number;
  positionSeconds: number;
  anchoredAtMs: number;
  playing: boolean;
}

interface UseTrustedProgressProperties {
  durationSeconds: number;
  confirmedSeconds: number;
  isPlaying: boolean;
  trackKey: string;
  enabled?: boolean;
  onUpdate?: (seconds: number) => void;
}

const clampSeconds = (seconds: number, durationSeconds: number): number => {
  if (!Number.isFinite(seconds)) {
    return 0;
  }

  const lowerBounded = Math.max(seconds, 0);
  if (!Number.isFinite(durationSeconds) || durationSeconds <= 0) {
    return lowerBounded;
  }

  return Math.min(lowerBounded, durationSeconds);
};

const estimateSeconds = (
  anchor: ProgressAnchor,
  nowMs: number,
  durationSeconds: number
): number => {
  if (!anchor.playing) {
    return clampSeconds(anchor.positionSeconds, durationSeconds);
  }

  const elapsedMs = Math.max(0, nowMs - anchor.anchoredAtMs);
  const trustedSeconds = Math.min(
    elapsedMs / 1000,
    PROGRESS_TRUST_WINDOW_MS / 1000
  );

  return clampSeconds(anchor.positionSeconds + trustedSeconds, durationSeconds);
};

/**
 * Прогресс от последнего подтверждённого значения.
 *
 * Полоса может опережать подтверждение не дольше 0.5 с и замирает, если новое
 * подтверждение не пришло. Подтверждённое значение всегда авторитетно: при
 * расхождении (включая откат назад) полоса сразу возвращается к нему.
 */
export function useTrustedProgress({
  durationSeconds,
  confirmedSeconds,
  isPlaying,
  trackKey,
  enabled = true,
  onUpdate,
}: UseTrustedProgressProperties): number {
  const hasTrackRange =
    Boolean(trackKey) &&
    Number.isFinite(durationSeconds) &&
    durationSeconds > 0;
  const valid = enabled && hasTrackRange;
  const safeConfirmed = clampSeconds(confirmedSeconds, durationSeconds);
  const [displaySeconds, setDisplaySeconds] = useState(safeConfirmed);
  const anchorReference = useRef<ProgressAnchor>({
    key: "",
    confirmedSeconds: safeConfirmed,
    positionSeconds: safeConfirmed,
    anchoredAtMs: 0,
    playing: isPlaying,
  });
  const onUpdateReference = useRef(onUpdate);

  useEffect(() => {
    onUpdateReference.current = onUpdate;
  }, [onUpdate]);

  useEffect(() => {
    const now = Date.now();

    if (!valid) {
      const fallback = enabled || !hasTrackRange ? 0 : safeConfirmed;
      anchorReference.current = {
        key: "",
        confirmedSeconds: safeConfirmed,
        positionSeconds: fallback,
        anchoredAtMs: now,
        playing: false,
      };
      setDisplaySeconds(fallback);
      onUpdateReference.current?.(fallback);
      return;
    }

    const previous = anchorReference.current;
    let next: ProgressAnchor | undefined;

    if (
      previous.key !== trackKey ||
      previous.confirmedSeconds !== safeConfirmed
    ) {
      next = {
        key: trackKey,
        confirmedSeconds: safeConfirmed,
        positionSeconds: safeConfirmed,
        anchoredAtMs: now,
        playing: isPlaying,
      };
    } else if (previous.playing !== isPlaying) {
      next = {
        ...previous,
        positionSeconds: estimateSeconds(previous, now, durationSeconds),
        anchoredAtMs: now,
        playing: isPlaying,
      };
    }

    if (!next) {
      return;
    }

    anchorReference.current = next;
    const current = estimateSeconds(next, now, durationSeconds);
    setDisplaySeconds(current);
    onUpdateReference.current?.(current);
  }, [
    durationSeconds,
    enabled,
    hasTrackRange,
    isPlaying,
    safeConfirmed,
    trackKey,
    valid,
  ]);

  useEffect(() => {
    if (valid && isPlaying) {
      let frameId = 0;
      let lastUiUpdate = 0;

      const tick = () => {
        const now = Date.now();
        const current = estimateSeconds(
          anchorReference.current,
          now,
          durationSeconds
        );
        onUpdateReference.current?.(current);

        if (now - lastUiUpdate >= UI_UPDATE_INTERVAL_MS) {
          lastUiUpdate = now;
          setDisplaySeconds(current);
        }

        frameId = requestAnimationFrame(tick);
      };

      frameId = requestAnimationFrame(tick);
      return () => cancelAnimationFrame(frameId);
    }

    const fallback = !valid && !enabled && hasTrackRange ? safeConfirmed : 0;
    const current = valid
      ? estimateSeconds(anchorReference.current, Date.now(), durationSeconds)
      : fallback;
    setDisplaySeconds(current);
    onUpdateReference.current?.(current);
  }, [
    durationSeconds,
    enabled,
    hasTrackRange,
    isPlaying,
    safeConfirmed,
    trackKey,
    valid,
  ]);

  return displaySeconds;
}
