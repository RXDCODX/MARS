import { Music } from "lucide-react";

import { OverlayBackdrop, OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./HeaderBarOverlay.module.scss";

/**
 * Вариант «Header Bar»: крупная полоса с треком сверху, видео — под ней.
 *
 * Полоса отделена от видео границей, так что кадр 400×400 делится на две
 * читаемые зоны: информация и картинка. В отличие от «Ticker» строка здесь
 * статичная и содержит обложку.
 */
export function HeaderBarOverlay() {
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
      data-testid="sr-overlay-header-bar"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      <header className={styles.bar}>
        <span className={styles.cover}>
          {info.artworkUrl ? (
            <img src={info.artworkUrl} alt="" />
          ) : (
            <Music size={26} aria-hidden="true" />
          )}
        </span>

        <span className={styles.body}>
          <span className={styles.title}>{info.title}</span>
          <span className={styles.meta}>
            {info.authors} · заказал {info.requester}
          </span>
        </span>

        <span className={styles.time}>
          {info.elapsedLabel} / {info.durationLabel}
        </span>

        <OverlayProgress
          ratio={info.progressRatio}
          thickness={5}
          valueText={`${info.elapsedLabel} из ${info.durationLabel}`}
          className={styles.progress}
        />
      </header>

      <div className={styles.stage}>
        {info.isVideoMode ? (
          <OverlayVideo className={styles.video} />
        ) : (
          <OverlayBackdrop artworkUrl={info.artworkUrl} blur={50} />
        )}
      </div>
    </div>
  );
}
