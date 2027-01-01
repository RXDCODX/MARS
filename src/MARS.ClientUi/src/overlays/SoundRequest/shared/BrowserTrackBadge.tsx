import type { BrowserTrackViewModel } from "./browserTrack";
import styles from "./BrowserTrackBadge.module.scss";

interface BrowserTrackBadgeProperties {
  view: Pick<BrowserTrackViewModel, "badgeLabel" | "platformLabel" | "source">;
  className?: string;
}

/** Метка источника «Браузер · <платформа>» для трека из браузера. */
export function BrowserTrackBadge({
  view,
  className,
}: BrowserTrackBadgeProperties) {
  return (
    <span
      className={[styles.badge, className].filter(Boolean).join(" ")}
      data-testid="browser-track-badge"
      data-source={view.source}
      aria-label={`Источник: ${view.badgeLabel} · ${view.platformLabel}`}
    >
      <span className={styles.badgeLabel}>{view.badgeLabel}</span>
      <span aria-hidden="true">·</span>
      <span>{view.platformLabel}</span>
    </span>
  );
}
