export type PredictionPhase = "active" | "locked" | "resolved" | "canceled";

export type PredictionCue = "start" | "lock" | "win" | "cancel";

export interface PredictionOutcome {
  id: string;
  title: string;
  color: string;
  channelPoints: number;
}

export interface PredictionState {
  id: string;
  title: string;
  phase: PredictionPhase;
  startedAt: string | null;
  locksAt: string | null;
  endedAt: string | null;
  winningOutcomeId: string | null;
  outcomes: PredictionOutcome[];
}

const PREDICTION_PHASES = new Set<string>([
  "active",
  "locked",
  "resolved",
  "canceled",
]);

function isRecord(value: unknown): value is Record<string, unknown> {
  return value !== null && typeof value === "object" && !Array.isArray(value);
}

function readNonEmptyString(value: unknown): string | null {
  return typeof value === "string" && value.trim().length > 0 ? value : null;
}

function readOptionalString(value: unknown): string | null {
  return readNonEmptyString(value);
}

function readOutcome(value: unknown): PredictionOutcome | null {
  if (!isRecord(value)) {
    return null;
  }

  const id = readNonEmptyString(value.id);
  const title = readNonEmptyString(value.title);

  if (id === null || title === null) {
    return null;
  }

  const channelPoints =
    typeof value.channelPoints === "number" &&
    Number.isFinite(value.channelPoints)
      ? value.channelPoints
      : 0;

  return {
    id,
    title,
    color: typeof value.color === "string" ? value.color : "",
    channelPoints,
  };
}

function parsePrediction(value: unknown): PredictionState | null {
  if (!isRecord(value)) {
    return null;
  }

  const id = readNonEmptyString(value.id);
  const title = readNonEmptyString(value.title);

  if (
    id === null ||
    title === null ||
    typeof value.phase !== "string" ||
    !PREDICTION_PHASES.has(value.phase)
  ) {
    return null;
  }

  if (!Array.isArray(value.outcomes) || value.outcomes.length === 0) {
    return null;
  }

  const outcomes: PredictionOutcome[] = [];

  for (const item of value.outcomes) {
    const outcome = readOutcome(item);

    if (outcome === null) {
      return null;
    }

    outcomes.push(outcome);
  }

  return {
    id,
    title,
    phase: value.phase as PredictionPhase,
    startedAt: readOptionalString(value.startedAt),
    locksAt: readOptionalString(value.locksAt),
    endedAt: readOptionalString(value.endedAt),
    winningOutcomeId: readOptionalString(value.winningOutcomeId),
    outcomes,
  };
}

/** Parses a prediction hub event payload, ignoring unknown envelope fields. */
export function parsePredictionEvent(payload: unknown): PredictionState | null {
  return parsePrediction(payload);
}

export type PredictionSnapshotParseResult =
  | { status: "ok"; prediction: PredictionState | null }
  | { status: "failed" };

/**
 * Parses a `GET /api/Twitch/predictions/current` response (`{ prediction }`).
 *
 * Only an explicit `{ prediction: null }` is a valid empty snapshot.
 * A non-null prediction that fails validation, a missing field or an invalid
 * envelope is a failed snapshot, never a reason to hide the overlay.
 */
export function parsePredictionSnapshot(
  payload: unknown
): PredictionSnapshotParseResult {
  if (!isRecord(payload) || !("prediction" in payload)) {
    return { status: "failed" };
  }

  const rawPrediction = payload.prediction;

  if (rawPrediction === null) {
    return { status: "ok", prediction: null };
  }

  const prediction = parsePrediction(rawPrediction);

  if (prediction === null) {
    return { status: "failed" };
  }

  return { status: "ok", prediction };
}
