export const formatBytes = (bytes?: number | null): string => {
  if (!bytes || bytes <= 0) return "0 B";
  const k = 1024;
  const sizes = ["B", "KB", "MB", "GB", "TB"];
  const index = Math.min(
    sizes.length - 1,
    Math.floor(Math.log(bytes) / Math.log(k))
  );
  return `${Number((bytes / Math.pow(k, index)).toFixed(2))} ${sizes[index]}`;
};

/** Git-тег сборки (`1.2.3` → `v1.2.3`); dev-сборка без тега — undefined. */
export const formatVersionTag = (
  version?: string | null
): string | undefined => {
  const trimmed = version?.trim();
  if (!trimmed || trimmed === "0.0.0-dev") return undefined;
  return `v${trimmed.replace(/^v/, "")}`;
};

export const formatUptime = (seconds?: number | null): string => {
  if (!seconds || seconds <= 0) return "0с";
  const days = Math.floor(seconds / 86_400);
  const hours = Math.floor((seconds % 86_400) / 3600);
  const minutes = Math.floor((seconds % 3600) / 60);
  const secs = Math.floor(seconds % 60);
  const parts: string[] = [];
  if (days > 0) parts.push(`${days}д`);
  if (hours > 0) parts.push(`${hours}ч`);
  if (minutes > 0) parts.push(`${minutes}м`);
  parts.push(`${secs}с`);
  return parts.join(" ");
};

export const formatRelativeTime = (isoDate?: string): string => {
  if (!isoDate) return "нет данных";
  const date = new Date(isoDate);
  const now = new Date();
  const diffMs = now.getTime() - date.getTime();
  const diffSec = Math.floor(diffMs / 1000);
  if (diffSec < 60) return `${diffSec}с назад`;
  const diffMin = Math.floor(diffSec / 60);
  if (diffMin < 60) return `${diffMin}м назад`;
  const diffH = Math.floor(diffMin / 60);
  if (diffH < 24) return `${diffH}ч назад`;
  const diffD = Math.floor(diffH / 24);
  return `${diffD}д назад`;
};

/** Цвет индикатора загрузки зависит от порога, а не от темы. */
export const progressStrokeColor = (percent: number): string => {
  if (percent > 80) return "var(--site-text-danger)";
  if (percent > 60) return "var(--site-text-warning)";
  return "var(--site-text-success)";
};
