import { useCallback, useMemo } from "react";

import { useTrustedProgress } from "../../shared/useTrustedProgress";
import { parseDurationToSeconds } from "../utils";

interface UseTrackProgressProperties {
  durationSec: number;
  isPlaying: boolean;
  trackId?: string;
  /** ISO 8601 или hh:mm:ss из состояния сервера. */
  initialProgress?: string;
  /** Покадровый callback для прямой записи CSS-переменной без ререндера. */
  onFrame?: (progressRatio: number) => void;
}

const parseProgressSeconds = (initialProgress?: string): number => {
  if (!initialProgress || typeof initialProgress !== "string") {
    return 0;
  }

  try {
    return parseDurationToSeconds(initialProgress);
  } catch {
    return 0;
  }
};

const clampRatio = (ratio: number): number => {
  if (!Number.isFinite(ratio)) {
    return 0;
  }

  return Math.min(Math.max(ratio, 0), 1);
};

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
  const confirmedSeconds = useMemo(
    () => (trackKey ? parseProgressSeconds(initialProgress) : 0),
    [initialProgress, trackKey]
  );
  const handleUpdate = useCallback(
    (seconds: number) => {
      onFrame?.(durationSec > 0 ? clampRatio(seconds / durationSec) : 0);
    },
    [durationSec, onFrame]
  );
  const currentSeconds = useTrustedProgress({
    durationSeconds: durationSec,
    confirmedSeconds,
    isPlaying,
    trackKey,
    enabled: Boolean(trackKey),
    onUpdate: handleUpdate,
  });

  return trackKey ? clampRatio(currentSeconds / durationSec) : 0;
}
