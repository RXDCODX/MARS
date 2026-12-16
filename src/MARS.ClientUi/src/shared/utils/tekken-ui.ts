import type { TekkenStatsDto, TekkenTargetDto } from "@/shared/api/tekken";

export const DEFAULT_POLL_INTERVAL_SECONDS = 45;
export const MIN_POLL_INTERVAL_SECONDS = 15;
export const MAX_POLL_INTERVAL_SECONDS = 600;

/** Целое число секунд в допустимом диапазоне или `null` при ошибке ввода. */
export function parsePollInterval(value: string): number | null {
  const trimmed = value.trim();

  if (!/^\d+$/.test(trimmed)) {
    return null;
  }

  const parsed = Number(trimmed);

  if (
    !Number.isSafeInteger(parsed) ||
    parsed < MIN_POLL_INTERVAL_SECONDS ||
    parsed > MAX_POLL_INTERVAL_SECONDS
  ) {
    return null;
  }

  return parsed;
}

/** Знаковые очки: `${+}120`, `-45`, `0`. */
export function formatSignedPoints(value: number): string {
  return value > 0 ? `+${value}` : String(value);
}

/** Потерянные очки приходят положительной величиной, показываем со знаком минус. */
export function formatLostPoints(value: number): string {
  return value > 0 ? `-${value}` : "0";
}

export function formatRank(
  target: TekkenTargetDto | null,
  stats?: TekkenStatsDto | null
): string {
  const name = target?.mainCharaRankName ?? stats?.currentRankName;
  const point = target?.mainCharaRankPoint ?? stats?.currentRankPoint;
  const parts: string[] = [];

  if (name) {
    parts.push(name);
  }

  if (point !== null && point !== undefined) {
    parts.push(`${point} очков`);
  }

  return parts.length > 0 ? parts.join(" · ") : "—";
}

export function formatUpdatedTime(value: string | null): string | null {
  if (!value) {
    return null;
  }

  const date = new Date(value);

  if (Number.isNaN(date.getTime())) {
    return null;
  }

  return date.toLocaleTimeString("ru-RU", {
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
  });
}

export function formatDateTime(value: string | null): string {
  if (!value) {
    return "—";
  }

  const date = new Date(value);

  return Number.isNaN(date.getTime()) ? "—" : date.toLocaleString("ru-RU");
}
