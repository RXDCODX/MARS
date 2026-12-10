import styles from "./OverlayPrimitives.module.scss";

interface OverlayProgressProperties {
  ratio: number;
  className?: string;
  /** Толщина полосы в пикселях. */
  thickness?: number;
}

/** Полоса прогресса трека для плашек оверлея. */
export function OverlayProgress({
  ratio,
  className,
  thickness = 4,
}: OverlayProgressProperties) {
  const percent = Math.round(Math.min(Math.max(ratio, 0), 1) * 100);

  return (
    <div
      className={[styles.progressTrack, className].filter(Boolean).join(" ")}
      style={{ height: thickness }}
      role="progressbar"
      aria-label="Прогресс трека"
      aria-valuemin={0}
      aria-valuemax={100}
      aria-valuenow={percent}
    >
      <span className={styles.progressFill} style={{ width: `${percent}%` }} />
    </div>
  );
}
