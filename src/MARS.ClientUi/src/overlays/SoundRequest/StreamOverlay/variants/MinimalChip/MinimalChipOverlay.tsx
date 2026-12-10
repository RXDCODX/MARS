import { OverlayIdle, OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./MinimalChipOverlay.module.scss";

/**
 * Вариант «Minimal Chip»: видео на весь кадр, в углу — маленький чип с треком,
 * внизу — линия прогресса в два пикселя.
 *
 * Минимум графики: вариант для нарезок и моментов, где плашка не должна
 * перекрывать картинку.
 */
export function MinimalChipOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return <OverlayIdle />;
  }

  return (
    <div className={styles.root} data-testid="sr-overlay-minimal-chip">
      {info.isVideoMode && <OverlayVideo className={styles.video} />}

      <div className={styles.chip}>
        <span className={styles.dot} aria-hidden="true" />
        <span className={styles.title}>{info.title}</span>
        <span className={styles.requester}>{info.requester}</span>
      </div>

      <OverlayProgress
        ratio={info.progressRatio}
        thickness={2}
        className={styles.progress}
      />
    </div>
  );
}
