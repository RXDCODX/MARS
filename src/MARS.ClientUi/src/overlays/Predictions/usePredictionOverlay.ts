import { useCallback, useEffect, useMemo, useRef, useState } from "react";

import { useOverlayEvent } from "@/shared/api/realtime/useOverlayEvent";
import { useOverlayHubStore } from "@/shared/stores/overlayHubStore";

import {
  applyLivePrediction,
  applySnapshotPrediction,
  COUNTDOWN_TICK_MS,
  expirePredictionResult,
  initialPredictionMachineState,
  type PredictionMachineState,
  type PredictionOverlayView,
  selectPredictionOverlayView,
} from "./predictionMachine";
import { fetchPredictionSnapshot } from "./predictionSnapshot";
import { playPredictionCue } from "./sound";
import { parsePredictionEvent } from "./types";

export type { PredictionOverlayView } from "./predictionMachine";

export function usePredictionOverlay(): PredictionOverlayView | null {
  const [state, setState] = useState<PredictionMachineState>(
    initialPredictionMachineState
  );
  const [nowMs, setNowMs] = useState(() => Date.now());
  const stateRef = useRef(state);
  const snapshotRequestRef = useRef(0);
  const isConnected = useOverlayHubStore(store => store.isConnected);
  const previousConnectedRef = useRef(isConnected);

  const commit = useCallback((next: PredictionMachineState) => {
    if (next === stateRef.current) {
      return;
    }

    stateRef.current = next;
    setState(next);
  }, []);

  const loadSnapshot = useCallback(
    (signal?: AbortSignal) => {
      const requestId = ++snapshotRequestRef.current;
      const generation = stateRef.current.liveGeneration;

      void fetchPredictionSnapshot(signal)
        .then(result => {
          if (
            signal?.aborted === true ||
            requestId !== snapshotRequestRef.current ||
            result.status !== "ok"
          ) {
            return;
          }

          const current = stateRef.current;

          if (current.liveGeneration !== generation) {
            return;
          }

          const next = applySnapshotPrediction(
            current,
            result.prediction,
            generation
          );

          if (next === current) {
            return;
          }

          commit(next);
          setNowMs(Date.now());
        })
        .catch(() => undefined);
    },
    [commit]
  );

  const handlePredictionEvent = useCallback(
    (payload: unknown) => {
      const prediction = parsePredictionEvent(payload);

      if (prediction === null) {
        return;
      }

      const now = Date.now();
      const transition = applyLivePrediction(stateRef.current, prediction, now);

      commit(transition.state);
      setNowMs(now);

      if (transition.cue !== null) {
        playPredictionCue(transition.cue);
      }
    },
    [commit]
  );

  useOverlayEvent("Prediction", handlePredictionEvent);

  useEffect(() => {
    const controller = new AbortController();
    loadSnapshot(controller.signal);

    return () => {
      controller.abort();
      snapshotRequestRef.current += 1;
    };
  }, [loadSnapshot]);

  useEffect(() => {
    const wasConnected = previousConnectedRef.current;
    previousConnectedRef.current = isConnected;

    if (!isConnected || wasConnected) {
      return;
    }

    const controller = new AbortController();
    loadSnapshot(controller.signal);

    return () => {
      controller.abort();
    };
  }, [isConnected, loadSnapshot]);

  useEffect(() => {
    if (state.display !== "active") {
      return;
    }

    const timer = setInterval(() => {
      setNowMs(Date.now());
    }, COUNTDOWN_TICK_MS);

    return () => {
      clearInterval(timer);
    };
  }, [state.display]);

  useEffect(() => {
    if (state.display !== "result" || state.resultExpiresAt === null) {
      return;
    }

    const delay = Math.max(0, state.resultExpiresAt - Date.now());
    const timer = setTimeout(() => {
      const now = Date.now();
      commit(expirePredictionResult(stateRef.current, now));
      setNowMs(now);
    }, delay);

    return () => {
      clearTimeout(timer);
    };
  }, [state.display, state.resultExpiresAt, commit]);

  return useMemo(
    () => selectPredictionOverlayView(state, nowMs),
    [state, nowMs]
  );
}
