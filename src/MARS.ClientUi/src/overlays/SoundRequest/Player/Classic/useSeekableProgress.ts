import type { KeyboardEvent, PointerEvent } from "react";
import { useCallback, useEffect, useRef } from "react";

import { usePlayerStore } from "../stores/usePlayerStore";

const SEEK_THROTTLE_MS = 150;
const PREVIEW_RELEASE_MS = 260;

export function useSeekableProgress(
  durationSeconds: number,
  getCurrentRatio?: () => number,
  isDisabled = false
) {
  const getRatioReference = useRef(getCurrentRatio);
  getRatioReference.current = getCurrentRatio;

  const setSeekPreviewRatio = usePlayerStore(
    state => state.setSeekPreviewRatio
  );
  const actions = usePlayerStore(state => state.actions);
  const lastSentAtReference = useRef(0);
  const clearTimerReference = useRef<ReturnType<typeof setTimeout> | null>(
    null
  );
  const isDraggingReference = useRef(false);

  useEffect(
    () => () => {
      if (clearTimerReference.current) {
        clearTimeout(clearTimerReference.current);
      }
      usePlayerStore.getState().setSeekPreviewRatio(null);
    },
    []
  );

  const schedulePreviewRelease = useCallback(() => {
    if (clearTimerReference.current) {
      clearTimeout(clearTimerReference.current);
    }

    clearTimerReference.current = setTimeout(() => {
      clearTimerReference.current = null;
      usePlayerStore.getState().setSeekPreviewRatio(null);
    }, PREVIEW_RELEASE_MS);
  }, []);

  const commit = useCallback(
    (ratio: number, force: boolean) => {
      if (isDisabled || !Number.isFinite(ratio) || durationSeconds <= 0) {
        return;
      }

      const clamped = Math.min(Math.max(ratio, 0), 1);
      setSeekPreviewRatio(clamped);

      const now = Date.now();
      if (!force && now - lastSentAtReference.current < SEEK_THROTTLE_MS) {
        return;
      }

      lastSentAtReference.current = now;
      actions?.handleSeek?.(clamped * durationSeconds);
    },
    [actions, isDisabled, durationSeconds, setSeekPreviewRatio]
  );

  const ratioFromEvent = useCallback((event: PointerEvent<Element>) => {
    const bounds = event.currentTarget.getBoundingClientRect();
    if (bounds.width <= 0) {
      return 0;
    }
    return (event.clientX - bounds.left) / bounds.width;
  }, []);

  const handlePointerDown = useCallback(
    (event: PointerEvent<Element>) => {
      if (isDisabled || event.button !== 0 || durationSeconds <= 0) {
        return;
      }

      event.preventDefault();
      isDraggingReference.current = true;
      event.currentTarget.setPointerCapture?.(event.pointerId);
      commit(ratioFromEvent(event), true);
    },
    [commit, isDisabled, durationSeconds, ratioFromEvent]
  );

  const handlePointerMove = useCallback(
    (event: PointerEvent<Element>) => {
      if (isDisabled || !isDraggingReference.current || durationSeconds <= 0) {
        return;
      }

      event.preventDefault();
      commit(ratioFromEvent(event), false);
    },
    [commit, durationSeconds, isDisabled, ratioFromEvent]
  );

  const finishPointer = useCallback(
    (event: PointerEvent<Element>, commitFinal: boolean) => {
      if (!isDraggingReference.current) {
        return;
      }

      isDraggingReference.current = false;
      if (event.currentTarget.hasPointerCapture?.(event.pointerId)) {
        event.currentTarget.releasePointerCapture?.(event.pointerId);
      }

      if (commitFinal) {
        commit(ratioFromEvent(event), true);
      }
      schedulePreviewRelease();
    },
    [commit, ratioFromEvent, schedulePreviewRelease]
  );

  const handlePointerUp = useCallback(
    (event: PointerEvent<Element>) => finishPointer(event, true),
    [finishPointer]
  );

  const handlePointerCancel = useCallback(
    (event: PointerEvent<Element>) => finishPointer(event, false),
    [finishPointer]
  );

  const handleKeyDown = useCallback(
    (event: KeyboardEvent<Element>) => {
      if (isDisabled || durationSeconds <= 0) {
        return;
      }

      const current =
        usePlayerStore.getState().seekPreviewRatio ??
        getRatioReference.current?.() ??
        0;
      const step = 5 / durationSeconds;
      let target: number | null = null;

      if (event.key === "ArrowLeft") {
        target = current - step;
      } else if (event.key === "ArrowRight") {
        target = current + step;
      } else if (event.key === "Home") {
        target = 0;
      } else if (event.key === "End") {
        target = 1;
      }

      if (target === null) {
        return;
      }

      event.preventDefault();
      commit(target, true);
      schedulePreviewRelease();
    },
    [commit, durationSeconds, isDisabled, schedulePreviewRelease]
  );

  return {
    onPointerDown: handlePointerDown,
    onPointerMove: handlePointerMove,
    onPointerUp: handlePointerUp,
    onPointerCancel: handlePointerCancel,
    onKeyDown: handleKeyDown,
  };
}
