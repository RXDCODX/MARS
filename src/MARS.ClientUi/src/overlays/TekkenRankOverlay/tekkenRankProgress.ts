import type { TekkenOverlayDto } from "@/shared/api/tekken";

import {
  findTekkenRankById,
  findTekkenRankByName,
  TEKKEN_MAX_RANK_ID,
  TEKKEN_PROGRESSION_START_RANK_ID,
  type TekkenRank,
} from "./tekkenRanks";

export type TekkenRankOverlayMode = "progress" | "max" | "below-tgs";

export interface ResolvedTekkenRank {
  rank: TekkenRank | null;
  id: number | null;
  name: string | null;
}

export interface TekkenRankProgressView {
  mode: TekkenRankOverlayMode;
  points: number | null;
  formattedPoints: string;
  rankId: number | null;
  rankName: string | null;
  currentRank: TekkenRank | null;
  nextRank: TekkenRank | null;
  nextRankName: string | null;
  currentBoundLabel: string | null;
  nextBoundLabel: string | null;
  progressPercent: number;
  showBar: boolean;
  showMarker: boolean;
  isMax: boolean;
  characterId: string | null;
  characterName: string | null;
}

const INTEGER_FORMATTER = new Intl.NumberFormat("ru-RU", {
  maximumFractionDigits: 0,
});

export function parseRankPoints(value: unknown): number | null {
  if (typeof value !== "number" || !Number.isFinite(value) || value < 0) {
    return null;
  }

  return Math.trunc(value);
}

/** Русский формат очков с пробелами: `356 305`; для отсутствующих — `—`. */
export function formatRankPoints(value: number | null): string {
  const parsed = parseRankPoints(value);

  if (parsed === null) {
    return "—";
  }

  return INTEGER_FORMATTER.format(parsed).replace(/[\u00A0\u202F]/g, " ");
}

export function resolveRankPoints(
  data: Pick<TekkenOverlayDto, "stats" | "target">
): number | null {
  return (
    parseRankPoints(data.stats?.currentRankPoint) ??
    parseRankPoints(data.target?.mainCharaRankPoint)
  );
}

function parseText(value: unknown): string | null {
  if (typeof value !== "string") {
    return null;
  }

  const trimmed = value.trim();

  return trimmed.length > 0 ? trimmed : null;
}

function parseRankId(value: unknown): number | null {
  if (typeof value !== "number" || !Number.isInteger(value) || value < 0) {
    return null;
  }

  return value;
}

export function resolveTekkenRank(
  data: Pick<TekkenOverlayDto, "stats" | "target">
): ResolvedTekkenRank {
  const idFromApi =
    parseRankId(data.stats?.currentRank) ??
    parseRankId(data.target?.mainCharaRank);
  const nameFromApi =
    parseText(data.stats?.currentRankName) ??
    parseText(data.target?.mainCharaRankName);

  const rank =
    findTekkenRankById(idFromApi) ?? findTekkenRankByName(nameFromApi) ?? null;

  return {
    rank,
    id: rank?.id ?? idFromApi,
    name: nameFromApi ?? rank?.name ?? null,
  };
}

function clampPercent(value: number): number {
  return Math.min(100, Math.max(0, value));
}

export function buildTekkenRankProgress(
  data: TekkenOverlayDto
): TekkenRankProgressView {
  const resolved = resolveTekkenRank(data);
  const points = resolveRankPoints(data);
  const formattedPoints = formatRankPoints(points);
  const rank = resolved.rank;
  const characterId = parseText(data.target?.mainCharaId);
  const characterName = parseText(data.target?.mainCharaName);

  const base = {
    points,
    formattedPoints,
    rankId: resolved.id,
    rankName: resolved.name,
    currentRank: rank,
    nextRank: null,
    nextRankName: null,
    currentBoundLabel: null,
    nextBoundLabel: null,
    progressPercent: 0,
    showBar: false,
    showMarker: false,
    isMax: false,
    characterId,
    characterName,
  } satisfies Omit<TekkenRankProgressView, "mode">;

  if (
    !rank ||
    rank.minPoints === null ||
    (resolved.id ?? rank.id) < TEKKEN_PROGRESSION_START_RANK_ID
  ) {
    return { ...base, mode: "below-tgs" };
  }

  if (rank.id === TEKKEN_MAX_RANK_ID) {
    return {
      ...base,
      mode: "max",
      nextRank: null,
      progressPercent: 100,
      showBar: true,
      showMarker: points !== null,
      isMax: true,
    };
  }

  if (rank.maxPoints === null) {
    return { ...base, mode: "below-tgs" };
  }

  const nextRank =
    rank.nextRankId === null ? null : findTekkenRankById(rank.nextRankId);
  const progressPercent =
    points === null
      ? 0
      : clampPercent(
          ((points - rank.minPoints) / (rank.maxPoints - rank.minPoints)) * 100
        );

  return {
    ...base,
    mode: "progress",
    nextRank,
    nextRankName: nextRank?.name ?? null,
    currentBoundLabel: formatRankPoints(rank.maxPoints),
    nextBoundLabel: nextRank?.maxPoints
      ? formatRankPoints(nextRank.maxPoints)
      : null,
    progressPercent,
    showBar: true,
    showMarker: points !== null,
  };
}
