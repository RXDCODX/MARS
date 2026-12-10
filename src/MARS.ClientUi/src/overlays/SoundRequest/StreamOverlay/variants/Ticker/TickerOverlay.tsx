import { CustomMarquee } from "../../components/CustomMarquee";

import { OverlayIdle, OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./TickerOverlay.module.scss";

/**
 * Вариант «Ticker»: бегущая строка по верхнему краю и тонкая линия прогресса по
 * нижнему. Видео не перекрывается ничем, кроме двух узких полос — вариант для
 * кадров, где важна каждая деталь картинки.
 */
export function TickerOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return <OverlayIdle />;
  }

  return (
    <div className={styles.root} data-testid="sr-overlay-ticker">
      {info.isVideoMode && <OverlayVideo className={styles.video} />}

      <div className={styles.ticker}>
        <CustomMarquee speed={70} trailingGapCount={4}>
          <span className={styles.item}>
            <span className={styles.requester}>{info.requester}</span>
            <span className={styles.separator} aria-hidden="true">
              ●
            </span>
            <span className={styles.track}>
              {info.authors} — {info.title}
            </span>
            <span className={styles.separator} aria-hidden="true">
              ●
            </span>
            <span className={styles.time}>
              {info.elapsedLabel} / {info.durationLabel}
            </span>
          </span>
        </CustomMarquee>
      </div>

      <OverlayProgress
        ratio={info.progressRatio}
        thickness={4}
        className={styles.progress}
      />
    </div>
  );
}
