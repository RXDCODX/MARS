import { resolveWinnerOutcomeId } from "./model";
import type { PredictionCue, PredictionState } from "./types";

export const RESULT_DISPLAY_MS = 5_000;
export const COUNTDOWN_TICK_MS = 250;

export type PredictionDisplay = "active" | "locked" | "result";

export interface PredictionOverlayView {
  prediction: PredictionState;
  display: PredictionDisplay;
  secondsRemaining: number | null;
  winnerOutcomeId: string | null;
}

export interface PredictionMachineState {
  prediction: PredictionState | null;
  display: PredictionDisplay | null;
  resultExpiresAt: number | null;
  liveGeneration: number;
  terminalIds: readonly string[];
}

export const initialPredictionMachineState: PredictionMachineState = {
  prediction: null,
  display: null,
  resultExpiresAt: null,
  liveGeneration: 0,
  terminalIds: [],
};

export interface PredictionLiveTransition {
  state: PredictionMachineState;
  cue: PredictionCue | null;
}

function addTerminalId(ids: readonly string[], id: string): readonly string[] {
  return ids.includes(id) ? ids : [...ids, id];
}

export function computeSecondsRemaining(
  locksAt: string | null,
  nowMs: number
): number | null {
  if (locksAt === null) {
    return null;
  }

  const parsed = Date.parse(locksAt);

  if (!Number.isFinite(parsed)) {
    return null;
  }

  return Math.max(0, Math.ceil((parsed - nowMs) / 1000));
}

export function applyLivePrediction(
  state: PredictionMachineState,
  prediction: PredictionState | null,
  nowMs: number
): PredictionLiveTransition {
  if (prediction === null) {
    return { state, cue: null };
  }

  const liveGeneration = state.liveGeneration + 1;
  const generationOnly = { ...state, liveGeneration };

  if (state.terminalIds.includes(prediction.id)) {
    return { state: generationOnly, cue: null };
  }

  const samePrediction = state.prediction?.id === prediction.id;

  if (!samePrediction) {
    switch (prediction.phase) {
      case "resolved":
        return {
          state: {
            ...generationOnly,
            prediction,
            display: "result",
            resultExpiresAt: nowMs + RESULT_DISPLAY_MS,
            terminalIds: addTerminalId(state.terminalIds, prediction.id),
          },
          cue: "win",
        };
      case "canceled":
        return {
          state: {
            ...generationOnly,
            prediction: null,
            display: null,
            resultExpiresAt: null,
            terminalIds: addTerminalId(state.terminalIds, prediction.id),
          },
          cue: "cancel",
        };
      case "locked":
        return {
          state: {
            ...generationOnly,
            prediction,
            display: "locked",
            resultExpiresAt: null,
          },
          cue: "start",
        };
      case "active":
        return {
          state: {
            ...generationOnly,
            prediction,
            display: "active",
            resultExpiresAt: null,
          },
          cue: "start",
        };
    }
  }

  if (state.display === "result") {
    return { state: generationOnly, cue: null };
  }

  switch (prediction.phase) {
    case "canceled":
      return {
        state: {
          ...generationOnly,
          prediction: null,
          display: null,
          resultExpiresAt: null,
          terminalIds: addTerminalId(state.terminalIds, prediction.id),
        },
        cue: "cancel",
      };
    case "resolved":
      return {
        state: {
          ...generationOnly,
          prediction,
          display: "result",
          resultExpiresAt: nowMs + RESULT_DISPLAY_MS,
          terminalIds: addTerminalId(state.terminalIds, prediction.id),
        },
        cue: "win",
      };
    case "active":
      if (state.display === "locked") {
        return { state: generationOnly, cue: null };
      }

      return {
        state: {
          ...generationOnly,
          prediction,
          display: "active",
          resultExpiresAt: null,
        },
        cue: null,
      };
    case "locked":
      return {
        state: {
          ...generationOnly,
          prediction,
          display: "locked",
          resultExpiresAt: null,
        },
        cue: state.display === "active" ? "lock" : null,
      };
  }
}

export function applySnapshotPrediction(
  state: PredictionMachineState,
  prediction: PredictionState | null,
  liveGenerationAtRequestStart: number
): PredictionMachineState {
  if (state.liveGeneration !== liveGenerationAtRequestStart) {
    return state;
  }

  if (prediction === null) {
    if (state.display === "result") {
      return state;
    }

    if (
      state.prediction === null &&
      state.display === null &&
      state.resultExpiresAt === null
    ) {
      return state;
    }

    return {
      ...state,
      prediction: null,
      display: null,
      resultExpiresAt: null,
    };
  }

  if (prediction.phase !== "active" && prediction.phase !== "locked") {
    return state;
  }

  if (state.terminalIds.includes(prediction.id) || state.display === "result") {
    return state;
  }

  if (
    state.prediction?.id === prediction.id &&
    state.display === "locked" &&
    prediction.phase === "active"
  ) {
    return state;
  }

  return {
    ...state,
    prediction,
    display: prediction.phase,
    resultExpiresAt: null,
  };
}

export function expirePredictionResult(
  state: PredictionMachineState,
  nowMs: number
): PredictionMachineState {
  if (
    state.display !== "result" ||
    state.resultExpiresAt === null ||
    nowMs < state.resultExpiresAt
  ) {
    return state;
  }

  return {
    ...state,
    prediction: null,
    display: null,
    resultExpiresAt: null,
  };
}

export function selectPredictionOverlayView(
  state: PredictionMachineState,
  nowMs: number
): PredictionOverlayView | null {
  const { prediction, display } = state;

  if (prediction === null || display === null) {
    return null;
  }

  if (display === "result") {
    if (state.resultExpiresAt !== null && nowMs >= state.resultExpiresAt) {
      return null;
    }

    return {
      prediction,
      display,
      secondsRemaining: null,
      winnerOutcomeId: resolveWinnerOutcomeId(prediction),
    };
  }

  if (display === "locked") {
    return {
      prediction,
      display,
      secondsRemaining: null,
      winnerOutcomeId: null,
    };
  }

  return {
    prediction,
    display,
    secondsRemaining: computeSecondsRemaining(prediction.locksAt, nowMs),
    winnerOutcomeId: null,
  };
}
