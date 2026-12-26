import { describe, expect, it } from "vitest";

import {
  computePredictionShares,
  formatCountdown,
  formatPoints,
  resolveWinnerOutcomeId,
} from "./model";
import type { PredictionOutcome } from "./types";

function outcome(
  id: string,
  channelPoints: number,
  title = id,
  color = "blue"
): PredictionOutcome {
  return { id, channelPoints, title, color };
}

describe("formatPoints", () => {
  it("keeps values under 1000 exact and compacts larger values with Intl", () => {
    expect(formatPoints(0)).toBe("0");
    expect(formatPoints(999)).toBe("999");
    expect(formatPoints(1000)).toBe("1K");
    expect(formatPoints(1250)).toBe("1.3K");
    expect(formatPoints(300)).toBe("300");
    expect(formatPoints(1_000_000)).toBe("1M");
  });

  it("falls back to zero for non-finite input", () => {
    expect(formatPoints(Number.NaN)).toBe("0");
    expect(formatPoints(Number.POSITIVE_INFINITY)).toBe("0");
  });
});

describe("formatCountdown", () => {
  it("formats seconds as MM:SS and clamps invalid or negative values", () => {
    expect(formatCountdown(0)).toBe("00:00");
    expect(formatCountdown(6)).toBe("00:06");
    expect(formatCountdown(65)).toBe("01:05");
    expect(formatCountdown(3600)).toBe("60:00");
    expect(formatCountdown(-5)).toBe("00:00");
    expect(formatCountdown(Number.NaN)).toBe("00:00");
  });
});

describe("computePredictionShares", () => {
  it("computes exact widths and largest-remainder integer percentages", () => {
    const shares = computePredictionShares([
      outcome("a", 500, "Пятьсот"),
      outcome("b", 300, "Триста"),
      outcome("c", 200, "Двести"),
    ]);

    expect(shares).toEqual([
      {
        outcomeId: "a",
        title: "Пятьсот",
        color: "blue",
        points: 500,
        pointsLabel: "500",
        percentage: 50,
        percentageLabel: "50%",
        widthPercent: 50,
      },
      {
        outcomeId: "b",
        title: "Триста",
        color: "blue",
        points: 300,
        pointsLabel: "300",
        percentage: 30,
        percentageLabel: "30%",
        widthPercent: 30,
      },
      {
        outcomeId: "c",
        title: "Двести",
        color: "blue",
        points: 200,
        pointsLabel: "200",
        percentage: 20,
        percentageLabel: "20%",
        widthPercent: 20,
      },
    ]);
  });

  it("uses largest remainder and stable input order for ties", () => {
    const shares = computePredictionShares([
      outcome("a", 1),
      outcome("b", 1),
      outcome("c", 1),
    ]);

    expect(shares.map(share => share.percentage)).toEqual([34, 33, 33]);
    for (const share of shares) {
      expect(share.widthPercent).toBeCloseTo(100 / 3, 10);
    }
    expect(shares.map(share => share.percentageLabel)).toEqual([
      "34%",
      "33%",
      "33%",
    ]);
  });

  it("keeps zero-point outcomes at 0% and labels tiny nonzero shares as <1%", () => {
    const withZero = computePredictionShares([
      outcome("a", 1000),
      outcome("b", 0),
    ]);

    expect(withZero.map(share => share.percentage)).toEqual([100, 0]);
    expect(withZero.map(share => share.percentageLabel)).toEqual([
      "100%",
      "0%",
    ]);
    expect(withZero.map(share => share.pointsLabel)).toEqual(["1K", "0"]);
    expect(withZero.map(share => share.widthPercent)).toEqual([100, 0]);

    const tiny = computePredictionShares([
      outcome("big", 9999),
      outcome("small", 1),
    ]);

    expect(tiny.map(share => share.percentage)).toEqual([100, 0]);
    expect(tiny.map(share => share.percentageLabel)).toEqual(["100%", "<1%"]);
    expect(tiny[1].widthPercent).toBeCloseTo(0.01, 10);
  });

  it("splits zero-total predictions evenly with integer percentages summing to 100", () => {
    const empty = computePredictionShares([]);
    expect(empty).toEqual([]);

    const single = computePredictionShares([outcome("only", 0)]);
    expect(single[0]).toMatchObject({
      percentage: 100,
      percentageLabel: "100%",
      widthPercent: 100,
      points: 0,
      pointsLabel: "0",
    });

    const pair = computePredictionShares([outcome("a", 0), outcome("b", 0)]);
    expect(pair.map(share => share.percentage)).toEqual([50, 50]);
    expect(pair.map(share => share.percentageLabel)).toEqual(["50%", "50%"]);
    expect(pair.map(share => share.widthPercent)).toEqual([50, 50]);

    const triple = computePredictionShares([
      outcome("a", 0),
      outcome("b", 0),
      outcome("c", 0),
    ]);
    expect(triple.map(share => share.percentage)).toEqual([33, 33, 34]);
    expect(triple.map(share => share.percentageLabel)).toEqual([
      "33%",
      "33%",
      "34%",
    ]);
    expect(triple.every(share => share.widthPercent === 100 / 3)).toBe(true);

    const six = computePredictionShares(
      Array.from({ length: 6 }, (_, index) => outcome(`o${index}`, 0))
    );
    expect(six.reduce((sum, share) => sum + share.percentage, 0)).toBe(100);
    expect(six.every(share => share.widthPercent === 100 / 6)).toBe(true);
  });

  it("formats large point totals with compact labels", () => {
    const shares = computePredictionShares([
      outcome("a", 1250),
      outcome("b", 8750),
    ]);

    expect(shares.map(share => share.pointsLabel)).toEqual(["1.3K", "8.8K"]);
    expect(shares.map(share => share.percentage)).toEqual([13, 87]);
  });
});

describe("resolveWinnerOutcomeId", () => {
  const base = {
    outcomes: [outcome("out-1", 10), outcome("out-2", 20)],
  };

  it("returns a matching outcome id", () => {
    expect(resolveWinnerOutcomeId({ ...base, winningOutcomeId: "out-2" })).toBe(
      "out-2"
    );
  });

  it("returns null for a missing or unknown winner", () => {
    expect(
      resolveWinnerOutcomeId({ ...base, winningOutcomeId: null })
    ).toBeNull();
    expect(
      resolveWinnerOutcomeId({ ...base, winningOutcomeId: "missing" })
    ).toBeNull();
  });
});
