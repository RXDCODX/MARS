import { Music } from "lucide-react";

import { OverlayIdle, OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./HeaderBarOverlay.module.scss";

/**
 * Вариант «Header Bar»: верхняя полоса на всю ширину, видео — под ней.
 *
 * Замена прежней плашки в 130 px: та же логика «сначала трек, потом видео»,
 * но полоса тоньше и содержит прогресс вместо процента в углу.
 */
export function HeaderBarOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return <OverlayIdle />;
  }

  return (
    <div className={styles.root} data-testid="sr-overlay-header-bar">
      <header className={styles.bar}>
        <span className={styles.cover}>
          {info.artworkUrl ? (
            <img src={info.artworkUrl} alt="" />
          ) : (
            <Music size={20} aria-hidden="true" />
          )}
        </span>

        <span className={styles.body}>
          <span className={styles.title}>{info.title}</span>
          <span className={styles.meta}>
            {info.authors} · заказал {info.requester}
          </span>
        </span>

        <span className={styles.state}>
          {info.isPlaying ? "В эфире" : info.isPaused ? "Пауза" : "Стоп"}
        </span>

        <span className={styles.time}>
          {info.elapsedLabel} / {info.durationLabel}
        </span>

        <OverlayProgress
          ratio={info.progressRatio}
          thickness={4}
          className={styles.progress}
        />
      </header>

      {info.isVideoMode && (
        <div className={styles.stage}>
          <OverlayVideo className={styles.video} />
        </div>
      )}
    </div>
  );
}
