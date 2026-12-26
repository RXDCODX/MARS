import { describe, expect, it } from "vitest";

import {
  parsePredictionEvent,
  parsePredictionSnapshot,
  type PredictionState,
} from "./types";

const activePrediction: PredictionState = {
  id: "pred-1",
  title: "Кто победит?",
  phase: "active",
  startedAt: "2026-12-26T12:00:00.000Z",
  locksAt: "2026-12-26T12:01:00.000Z",
  endedAt: null,
  winningOutcomeId: null,
  outcomes: [
    {
      id: "out-1",
      title: "Да",
      color: "blue",
      channelPoints: 1250,
    },
    {
      id: "out-2",
      title: "Нет",
      color: "pink",
      channelPoints: 300,
    },
  ],
};

describe("parsePredictionEvent", () => {
  it("parses a realistic camelCase hub payload with envelope extras", () => {
    const payload = {
      ...activePrediction,
      correlationId: "corr-123",
      ackTimeoutMs: 5000,
      outcomes: [
        {
          ...activePrediction.outcomes[0],
          extraOutcomeField: "ignored",
        },
        activePrediction.outcomes[1],
      ],
    };

    expect(parsePredictionEvent(payload)).toEqual(activePrediction);
  });

  it("accepts resolved and canceled payloads", () => {
    expect(
      parsePredictionEvent({
        ...activePrediction,
        phase: "resolved",
        endedAt: "2026-12-26T12:02:00.000Z",
        winningOutcomeId: "out-1",
      })
    ).toEqual({
      ...activePrediction,
      phase: "resolved",
      endedAt: "2026-12-26T12:02:00.000Z",
      winningOutcomeId: "out-1",
    });

    expect(
      parsePredictionEvent({
        ...activePrediction,
        phase: "canceled",
        endedAt: "2026-12-26T12:02:00.000Z",
      })?.phase
    ).toBe("canceled");
  });

  it.each([
    ["null", null],
    ["primitive", "prediction"],
    ["array", []],
    ["empty object", {}],
    ["missing id", { ...activePrediction, id: undefined }],
    ["blank id", { ...activePrediction, id: "   " }],
    ["non-string id", { ...activePrediction, id: 123 }],
    ["missing title", { ...activePrediction, title: undefined }],
    ["blank title", { ...activePrediction, title: "" }],
    ["missing phase", { ...activePrediction, phase: undefined }],
    ["unknown phase", { ...activePrediction, phase: "open" }],
    ["uppercase phase", { ...activePrediction, phase: "ACTIVE" }],
    ["missing outcomes", { ...activePrediction, outcomes: undefined }],
    ["non-array outcomes", { ...activePrediction, outcomes: {} }],
    ["empty outcomes", { ...activePrediction, outcomes: [] }],
    [
      "outcome without id",
      {
        ...activePrediction,
        outcomes: [{ ...activePrediction.outcomes[0], id: "" }],
      },
    ],
    [
      "outcome without title",
      {
        ...activePrediction,
        outcomes: [{ ...activePrediction.outcomes[0], title: null }],
      },
    ],
    ["non-object outcome", { ...activePrediction, outcomes: [null] }],
  ])("returns null for %s", (_label, payload) => {
    expect(parsePredictionEvent(payload)).toBeNull();
  });

  it("normalizes non-numeric points and missing optional fields", () => {
    const parsed = parsePredictionEvent({
      id: "pred-2",
      title: "Без времени",
      phase: "locked",
      startedAt: 123,
      locksAt: "",
      endedAt: null,
      winningOutcomeId: ["out-1"],
      outcomes: [
        {
          id: "out-1",
          title: "Первый",
          color: "green",
          channelPoints: "1250",
        },
        {
          id: "out-2",
          title: "Второй",
          channelPoints: Number.NaN,
        },
      ],
    });

    expect(parsed).toEqual({
      id: "pred-2",
      title: "Без времени",
      phase: "locked",
      startedAt: null,
      locksAt: null,
      endedAt: null,
      winningOutcomeId: null,
      outcomes: [
        {
          id: "out-1",
          title: "Первый",
          color: "green",
          channelPoints: 0,
        },
        {
          id: "out-2",
          title: "Второй",
          color: "",
          channelPoints: 0,
        },
      ],
    });
  });
});

describe("parsePredictionSnapshot", () => {
  it("unwraps the prediction field", () => {
    expect(
      parsePredictionSnapshot({
        prediction: activePrediction,
        extra: "ignored",
      })
    ).toEqual({ status: "ok", prediction: activePrediction });
  });

  it("returns an ok-null snapshot only for an explicit null prediction", () => {
    expect(parsePredictionSnapshot({ prediction: null })).toEqual({
      status: "ok",
      prediction: null,
    });
  });

  it.each([
    ["missing field", {}],
    ["null envelope", null],
    ["array envelope", []],
    ["wire prediction without envelope", activePrediction],
    ["undefined prediction", { prediction: undefined }],
    ["primitive prediction", { prediction: "prediction" }],
    ["array prediction", { prediction: [] }],
    ["empty object prediction", { prediction: {} }],
    [
      "malformed non-null prediction",
      { prediction: { ...activePrediction, phase: "unknown" } },
    ],
    [
      "malformed outcomes",
      { prediction: { ...activePrediction, outcomes: [] } },
    ],
  ])("returns failed for %s", (_label, payload) => {
    expect(parsePredictionSnapshot(payload)).toEqual({ status: "failed" });
  });
});
