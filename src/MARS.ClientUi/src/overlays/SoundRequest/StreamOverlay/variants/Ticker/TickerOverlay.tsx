import { CustomMarquee } from "../../components/CustomMarquee";

import { OverlayBackdrop, OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./TickerOverlay.module.scss";

/**
 * Вариант «Ticker»: бегущая строка по верхнему краю и толстая линия прогресса
 * по нижнему.
 *
 * В кадре 400×400 строка остаётся читаемой за счёт крупного шрифта, а видео
 * между двумя полосами не перекрывается статичной плашкой — это самый
 * «эфирный» вариант из набора.
 */
export function TickerOverlay() {
  const info = useOverlayInfo();

  if (info.isAudioOnly) {
    return null;
  }

  if (!info.hasTrack) {
    return null;
  }

  return (
    <div
      className={styles.root}
      data-testid="sr-overlay-ticker"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      {info.isVideoMode ? (
        <OverlayVideo className={styles.video} />
      ) : (
        <OverlayBackdrop artworkUrl={info.artworkUrl} blur={50} />
      )}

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
        thickness={5}
        valueText={`${info.elapsedLabel} из ${info.durationLabel}`}
        className={styles.progress}
      />
    </div>
  );
}
