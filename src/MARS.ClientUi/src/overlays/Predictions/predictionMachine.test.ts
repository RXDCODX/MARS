import { describe, expect, it } from "vitest";

import {
  applyLivePrediction,
  applySnapshotPrediction,
  computeSecondsRemaining,
  expirePredictionResult,
  initialPredictionMachineState,
  RESULT_DISPLAY_MS,
  selectPredictionOverlayView,
  type PredictionMachineState,
} from "./predictionMachine";
import type { PredictionPhase, PredictionState } from "./types";

const NOW = Date.parse("2026-12-26T12:00:00.000Z");

function prediction(overrides: Partial<PredictionState> = {}): PredictionState {
  return {
    id: "pred-1",
    title: "Кто победит?",
    phase: "active",
    startedAt: "2026-12-26T12:00:00.000Z",
    locksAt: "2026-12-26T12:01:00.000Z",
    endedAt: null,
    winningOutcomeId: null,
    outcomes: [
      { id: "out-1", title: "Да", color: "blue", channelPoints: 100 },
      { id: "out-2", title: "Нет", color: "pink", channelPoints: 50 },
    ],
    ...overrides,
  };
}

function withPoints(state: PredictionState, first: number, second: number) {
  return {
    ...state,
    outcomes: [
      { ...state.outcomes[0], channelPoints: first },
      { ...state.outcomes[1], channelPoints: second },
    ],
  };
}

describe("initial machine state", () => {
  it("has no view", () => {
    expect(
      selectPredictionOverlayView(initialPredictionMachineState, NOW)
    ).toBeNull();
  });
});

describe("applyLivePrediction", () => {
  it("starts a new prediction with start cue and active countdown", () => {
    const { state, cue } = applyLivePrediction(
      initialPredictionMachineState,
      prediction({ locksAt: "2026-12-26T12:00:06.000Z" }),
      NOW
    );

    expect(cue).toBe("start");
    expect(state.liveGeneration).toBe(1);
    expect(selectPredictionOverlayView(state, NOW)).toEqual({
      prediction: prediction({ locksAt: "2026-12-26T12:00:06.000Z" }),
      display: "active",
      secondsRemaining: 6,
      winnerOutcomeId: null,
    });
  });

  it("updates active progress without a cue", () => {
    const first = applyLivePrediction(
      initialPredictionMachineState,
      prediction(),
      NOW
    ).state;
    const updated = prediction();
    const { state, cue } = applyLivePrediction(
      first,
      withPoints(updated, 500, 100),
      NOW + 1000
    );

    expect(cue).toBeNull();
    expect(state.prediction?.outcomes.map(o => o.channelPoints)).toEqual([
      500, 100,
    ]);
    expect(selectPredictionOverlayView(state, NOW + 1000)?.display).toBe(
      "active"
    );
  });

  it("locks active -> locked with lock cue and ignores late active progress", () => {
    const active = applyLivePrediction(
      initialPredictionMachineState,
      prediction(),
      NOW
    ).state;
    const locked = applyLivePrediction(
      active,
      prediction({
        phase: "locked",
        locksAt: "2026-12-26T12:00:30.000Z",
      }),
      NOW + 1000
    );
    const late = withPoints(prediction(), 999, 1);
    const afterLate = applyLivePrediction(locked.state, late, NOW + 2000);

    expect(locked.cue).toBe("lock");
    expect(locked.state.display).toBe("locked");
    expect(afterLate.cue).toBeNull();
    expect(afterLate.state.display).toBe("locked");
    expect(afterLate.state.prediction).toBe(locked.state.prediction);
    expect(afterLate.state.liveGeneration).toBe(3);
    expect(selectPredictionOverlayView(afterLate.state, NOW + 2000)).toEqual({
      prediction: locked.state.prediction,
      display: "locked",
      secondsRemaining: null,
      winnerOutcomeId: null,
    });
  });

  it("ignores duplicate parent updates with no cue", () => {
    const first = applyLivePrediction(
      initialPredictionMachineState,
      prediction(),
      NOW
    ).state;
    const duplicate = applyLivePrediction(first, prediction(), NOW + 100);

    expect(duplicate.cue).toBeNull();
    expect(duplicate.state.prediction).toEqual(first.prediction);
    expect(duplicate.state.liveGeneration).toBe(2);
  });

  it("resolves to result with win cue, winner and exact 5s expiry", () => {
    const active = applyLivePrediction(
      initialPredictionMachineState,
      prediction(),
      NOW
    ).state;
    const resolvedPayload = prediction({
      phase: "resolved",
      endedAt: "2026-12-26T12:02:00.000Z",
      winningOutcomeId: "out-2",
    });
    const resolved = applyLivePrediction(active, resolvedPayload, NOW + 1000);

    expect(resolved.cue).toBe("win");
    expect(resolved.state.display).toBe("result");
    expect(selectPredictionOverlayView(resolved.state, NOW + 1000)).toEqual({
      prediction: resolvedPayload,
      display: "result",
      secondsRemaining: null,
      winnerOutcomeId: "out-2",
    });
    expect(
      selectPredictionOverlayView(
        resolved.state,
        NOW + 1000 + RESULT_DISPLAY_MS - 1
      )
    ).not.toBeNull();
    expect(
      selectPredictionOverlayView(
        resolved.state,
        NOW + 1000 + RESULT_DISPLAY_MS
      )
    ).toBeNull();

    const duplicate = applyLivePrediction(
      resolved.state,
      resolvedPayload,
      NOW + 2000
    );
    expect(duplicate.cue).toBeNull();
    expect(duplicate.state.resultExpiresAt).toBe(
      resolved.state.resultExpiresAt
    );

    const expired = expirePredictionResult(
      resolved.state,
      NOW + 1000 + RESULT_DISPLAY_MS
    );
    expect(expired.prediction).toBeNull();
    expect(expired.display).toBeNull();
    expect(expired.resultExpiresAt).toBeNull();
    expect(
      expirePredictionResult(resolved.state, NOW + 1000 + RESULT_DISPLAY_MS - 1)
    ).toBe(resolved.state);
  });

  it("returns null winner when winningOutcomeId does not match an outcome", () => {
    const resolved = applyLivePrediction(
      initialPredictionMachineState,
      prediction({ phase: "resolved", winningOutcomeId: "missing" }),
      NOW
    ).state;

    expect(
      selectPredictionOverlayView(resolved, NOW)?.winnerOutcomeId
    ).toBeNull();
  });

  it("hides canceled immediately with cancel cue and treats it as terminal", () => {
    const active = applyLivePrediction(
      initialPredictionMachineState,
      prediction(),
      NOW
    ).state;
    const canceled = applyLivePrediction(
      active,
      prediction({ phase: "canceled", endedAt: "2026-12-26T12:00:10.000Z" }),
      NOW + 1000
    );

    expect(canceled.cue).toBe("cancel");
    expect(canceled.state.prediction).toBeNull();
    expect(canceled.state.display).toBeNull();
    expect(selectPredictionOverlayView(canceled.state, NOW + 1000)).toBeNull();

    const late = applyLivePrediction(canceled.state, prediction(), NOW + 2000);
    expect(late.cue).toBeNull();
    expect(late.state.prediction).toBeNull();
    expect(late.state.display).toBeNull();
  });

  it("replaces the current prediction on a new id, including during result", () => {
    const resolved = applyLivePrediction(
      initialPredictionMachineState,
      prediction({ phase: "resolved", winningOutcomeId: "out-1" }),
      NOW
    ).state;
    const next = prediction({
      id: "pred-2",
      title: "Новый прогноз",
      phase: "active",
      locksAt: "2026-12-26T12:05:00.000Z",
    });
    const transition = applyLivePrediction(resolved, next, NOW + 1000);

    expect(transition.cue).toBe("start");
    expect(transition.state.prediction?.id).toBe("pred-2");
    expect(transition.state.display).toBe("active");
    expect(transition.state.resultExpiresAt).toBeNull();
    expect(
      expirePredictionResult(transition.state, NOW + 1000 + RESULT_DISPLAY_MS)
        .prediction?.id
    ).toBe("pred-2");
  });

  it("converges rapid events to the final state", () => {
    let state: PredictionMachineState = initialPredictionMachineState;
    const cues: string[] = [];

    const events: Array<[PredictionState, number]> = [
      [prediction(), NOW],
      [withPoints(prediction(), 200, 50), NOW + 100],
      [prediction({ phase: "locked" }), NOW + 200],
      [prediction({ phase: "active" }), NOW + 250],
      [prediction({ phase: "locked" }), NOW + 300],
      [
        prediction({
          phase: "resolved",
          winningOutcomeId: "out-1",
        }),
        NOW + 400,
      ],
    ];

    for (const [event, now] of events) {
      const transition = applyLivePrediction(state, event, now);
      state = transition.state;

      if (transition.cue !== null) {
        cues.push(transition.cue);
      }
    }

    expect(cues).toEqual(["start", "lock", "win"]);
    expect(selectPredictionOverlayView(state, NOW + 400)).toEqual({
      prediction: prediction({ phase: "resolved", winningOutcomeId: "out-1" }),
      display: "result",
      secondsRemaining: null,
      winnerOutcomeId: "out-1",
    });
  });

  it("cancels a brand new id with cancel cue", () => {
    const canceled = applyLivePrediction(
      initialPredictionMachineState,
      prediction({ id: "pred-x", phase: "canceled" }),
      NOW
    );

    expect(canceled.cue).toBe("cancel");
    expect(canceled.state.prediction).toBeNull();
    expect(canceled.state.terminalIds).toContain("pred-x");
  });
});

describe("active countdown", () => {
  it("uses ceil and stays active at 00:00 until lock/end arrives", () => {
    expect(computeSecondsRemaining("2026-12-26T12:00:06.000Z", NOW)).toBe(6);
    expect(computeSecondsRemaining("2026-12-26T12:00:06.100Z", NOW)).toBe(7);
    expect(computeSecondsRemaining("2026-12-26T11:59:59.000Z", NOW)).toBe(0);
    expect(computeSecondsRemaining(null, NOW)).toBeNull();
    expect(computeSecondsRemaining("not-a-date", NOW)).toBeNull();

    const active = applyLivePrediction(
      initialPredictionMachineState,
      prediction({ locksAt: "2026-12-26T12:00:01.000Z" }),
      NOW
    ).state;

    expect(selectPredictionOverlayView(active, NOW + 5000)).toEqual({
      prediction: prediction({ locksAt: "2026-12-26T12:00:01.000Z" }),
      display: "active",
      secondsRemaining: 0,
      winnerOutcomeId: null,
    });
  });

  it("returns null seconds when locksAt is missing or invalid", () => {
    for (const locksAt of [null, "invalid"]) {
      const active = applyLivePrediction(
        initialPredictionMachineState,
        prediction({ locksAt }),
        NOW
      ).state;

      expect(selectPredictionOverlayView(active, NOW)).toMatchObject({
        display: "active",
        secondsRemaining: null,
      });
    }
  });
});

describe("applySnapshotPrediction", () => {
  it("restores active and locked snapshots with generation 0", () => {
    const snapshot = prediction({ id: "snap-1" });
    const active = applySnapshotPrediction(
      initialPredictionMachineState,
      snapshot,
      0
    );

    expect(active.display).toBe("active");
    expect(active.liveGeneration).toBe(0);
    expect(selectPredictionOverlayView(active, NOW)?.prediction.id).toBe(
      "snap-1"
    );

    const locked = applySnapshotPrediction(
      active,
      { ...snapshot, phase: "locked" as PredictionPhase },
      0
    );
    expect(locked.display).toBe("locked");
  });

  it("ignores a snapshot taken before a newer live event", () => {
    const live = applyLivePrediction(
      initialPredictionMachineState,
      prediction({ id: "live-1" }),
      NOW
    ).state;
    const result = applySnapshotPrediction(
      live,
      prediction({ id: "snap-old" }),
      0
    );

    expect(result).toBe(live);
  });

  it("never reverts locked to active or overrides a live result", () => {
    const locked = applySnapshotPrediction(
      initialPredictionMachineState,
      prediction({ phase: "locked" }),
      0
    );
    const staleActive = applySnapshotPrediction(
      locked,
      prediction({ phase: "active" }),
      0
    );
    expect(staleActive).toBe(locked);

    const result = applyLivePrediction(
      initialPredictionMachineState,
      prediction({ phase: "resolved", winningOutcomeId: "out-1" }),
      NOW
    ).state;
    const snapshot = applySnapshotPrediction(
      result,
      prediction({ phase: "active" }),
      1
    );
    expect(snapshot).toBe(result);
  });

  it("ignores resolved/canceled snapshots and hides on empty snapshot", () => {
    const active = applySnapshotPrediction(
      initialPredictionMachineState,
      prediction({ id: "snap-1" }),
      0
    );

    expect(
      applySnapshotPrediction(
        active,
        prediction({ id: "snap-1", phase: "resolved" }),
        0
      )
    ).toBe(active);
    expect(
      applySnapshotPrediction(
        active,
        prediction({ id: "snap-1", phase: "canceled" }),
        0
      )
    ).toBe(active);

    const cleared = applySnapshotPrediction(active, null, 0);
    expect(cleared.prediction).toBeNull();
    expect(cleared.display).toBeNull();
  });

  it("does not restore a terminal id from a snapshot", () => {
    const resolved = applyLivePrediction(
      initialPredictionMachineState,
      prediction({
        id: "pred-1",
        phase: "resolved",
        winningOutcomeId: "out-1",
      }),
      NOW
    ).state;
    const expired = expirePredictionResult(resolved, NOW + RESULT_DISPLAY_MS);
    const stale = applySnapshotPrediction(
      expired,
      prediction({ id: "pred-1", phase: "active" }),
      1
    );

    expect(stale).toBe(expired);
  });
});
