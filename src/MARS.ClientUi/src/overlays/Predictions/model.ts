import type { PredictionOutcome, PredictionState } from "./types";

export interface PredictionShare {
  outcomeId: string;
  title: string;
  color: string;
  points: number;
  pointsLabel: string;
  percentage: number;
  percentageLabel: string;
  widthPercent: number;
}

const compactPointsFormatter = new Intl.NumberFormat("en-US", {
  notation: "compact",
  maximumFractionDigits: 1,
});

export function formatPoints(points: number): string {
  if (!Number.isFinite(points)) {
    return "0";
  }

  if (Math.abs(points) < 1000) {
    return String(points);
  }

  return compactPointsFormatter.format(points);
}

export function formatCountdown(seconds: number): string {
  if (!Number.isFinite(seconds)) {
    return "00:00";
  }

  const totalSeconds = Math.max(0, Math.floor(seconds));
  const minutes = Math.floor(totalSeconds / 60);
  const remainder = totalSeconds % 60;

  return `${String(minutes).padStart(2, "0")}:${String(remainder).padStart(2, "0")}`;
}

function normalizePoints(channelPoints: number): number {
  return Number.isFinite(channelPoints) && channelPoints > 0
    ? channelPoints
    : 0;
}

function allocateIntegerPercentages(points: number[], total: number): number[] {
  const exact = points.map(value => (value / total) * 100);
  const floors = exact.map(value => Math.floor(value));
  const remaining = 100 - floors.reduce((sum, value) => sum + value, 0);

  const order = exact
    .map((value, index) => ({
      index,
      remainder: value - Math.floor(value),
    }))
    .sort(
      (left, right) =>
        right.remainder - left.remainder || left.index - right.index
    );

  for (let seat = 0; seat < remaining; seat += 1) {
    const entry = order[seat];

    if (entry !== undefined) {
      floors[entry.index] += 1;
    }
  }

  return floors;
}

function splitEvenly(count: number): number[] {
  if (count === 0) {
    return [];
  }

  const base = Math.floor(100 / count);
  const remainder = 100 - base * count;

  return Array.from({ length: count }, (_, index) =>
    index >= count - remainder ? base + 1 : base
  );
}

export function computePredictionShares(
  outcomes: readonly PredictionOutcome[]
): PredictionShare[] {
  const points = outcomes.map(outcome =>
    normalizePoints(outcome.channelPoints)
  );
  const total = points.reduce((sum, value) => sum + value, 0);

  if (total === 0) {
    const percentages = splitEvenly(outcomes.length);
    const widthPercent = outcomes.length > 0 ? 100 / outcomes.length : 0;

    return outcomes.map((outcome, index) => {
      const percentage = percentages[index] ?? 0;

      return {
        outcomeId: outcome.id,
        title: outcome.title,
        color: outcome.color,
        points: 0,
        pointsLabel: formatPoints(0),
        percentage,
        percentageLabel: `${percentage}%`,
        widthPercent,
      };
    });
  }

  const percentages = allocateIntegerPercentages(points, total);

  return outcomes.map((outcome, index) => {
    const outcomePoints = points[index] ?? 0;
    const percentage = percentages[index] ?? 0;
    const percentageLabel =
      outcomePoints === 0 ? "0%" : percentage === 0 ? "<1%" : `${percentage}%`;

    return {
      outcomeId: outcome.id,
      title: outcome.title,
      color: outcome.color,
      points: outcomePoints,
      pointsLabel: formatPoints(outcomePoints),
      percentage,
      percentageLabel,
      widthPercent: (outcomePoints / total) * 100,
    };
  });
}

export function resolveWinnerOutcomeId(
  prediction: Pick<PredictionState, "winningOutcomeId" | "outcomes">
): string | null {
  const winnerId = prediction.winningOutcomeId;

  if (winnerId === null) {
    return null;
  }

  return prediction.outcomes.some(outcome => outcome.id === winnerId)
    ? winnerId
    : null;
}
