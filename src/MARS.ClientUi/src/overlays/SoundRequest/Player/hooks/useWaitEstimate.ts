import { useCallback } from "react";
import { useShallow } from "zustand/react/shallow";

import type { QueueItem } from "@/shared/api";

import { usePlayerStore } from "../stores/usePlayerStore";
import { parseDurationToSeconds } from "../utils";

export const formatCompactWait = (seconds: number): string => {
  const safe = Math.max(0, Math.round(seconds));
  const display = Math.max(1, safe);

  if (display < 60) {
    return `~${display} сек`;
  }

  const totalMinutes = Math.round(display / 60);
  if (totalMinutes < 60) {
    return `~${totalMinutes} мин`;
  }

  const hours = Math.floor(totalMinutes / 60);
  const minutes = totalMinutes % 60;
  return minutes > 0
    ? `~${hours} ч ${String(minutes).padStart(2, "0")} мин`
    : `~${hours} ч`;
};

export const estimateWaitSeconds = (
  queue: readonly QueueItem[],
  currentQueueItemId: string | undefined,
  currentTrackDurationSeconds: number,
  currentElapsedSeconds: number,
  target: QueueItem | undefined
): number | null => {
  if (!target) {
    return null;
  }

  if (target.id === currentQueueItemId || target.queueOrder <= 0) {
    return target.id === currentQueueItemId ? 0 : null;
  }

  let wait = Math.max(
    currentTrackDurationSeconds - Math.max(0, currentElapsedSeconds),
    0
  );

  for (const item of queue) {
    if (item.id === target.id || item.id === currentQueueItemId) {
      continue;
    }

    if (item.queueOrder > 0 && item.queueOrder < target.queueOrder) {
      wait += parseDurationToSeconds(item.track?.duration ?? "PT0S");
    }
  }

  return wait;
};

export const useWaitEstimator = (
  currentTrackDurationSeconds: number,
  currentElapsedSeconds: number
): ((item: QueueItem | undefined) => string | null) => {
  const { queue, currentQueueItemId } = usePlayerStore(
    useShallow(state => ({
      queue: state.queue,
      currentQueueItemId: state.playerState?.currentQueueItem?.id,
    }))
  );

  return useCallback(
    (item: QueueItem | undefined) => {
      if (!item) {
        return null;
      }

      if (item.id === currentQueueItemId) {
        return "сейчас";
      }

      if (item.queueOrder <= 0) {
        return null;
      }

      const seconds = estimateWaitSeconds(
        queue,
        currentQueueItemId,
        currentTrackDurationSeconds,
        currentElapsedSeconds,
        item
      );

      return seconds === null ? null : formatCompactWait(seconds);
    },
    [
      queue,
      currentQueueItemId,
      currentTrackDurationSeconds,
      currentElapsedSeconds,
    ]
  );
};

export const getQueueWaitLabel = (
  queue: readonly QueueItem[],
  currentQueueItem: QueueItem | null | undefined,
  elapsedSeconds: number,
  item: QueueItem | undefined
): string | null => {
  if (!item) {
    return null;
  }

  if (item.id === currentQueueItem?.id) {
    return "сейчас";
  }

  if (item.queueOrder <= 0) {
    return null;
  }

  const duration = parseDurationToSeconds(
    currentQueueItem?.track?.duration ?? "PT0S"
  );
  const seconds = estimateWaitSeconds(
    queue,
    currentQueueItem?.id,
    duration,
    elapsedSeconds,
    item
  );

  return seconds === null ? null : formatCompactWait(seconds);
};

export const useQueueWaitLabels = (): ((
  item: QueueItem | undefined
) => string | null) => {
  const { queue, currentQueueItem, elapsedSeconds } = usePlayerStore(
    useShallow(state => ({
      queue: state.queue,
      currentQueueItem: state.playerState?.currentQueueItem,
      elapsedSeconds: state.playbackElapsedSeconds,
    }))
  );

  return useCallback(
    (item: QueueItem | undefined) =>
      getQueueWaitLabel(queue, currentQueueItem, elapsedSeconds, item),
    [currentQueueItem, elapsedSeconds, queue]
  );
};
