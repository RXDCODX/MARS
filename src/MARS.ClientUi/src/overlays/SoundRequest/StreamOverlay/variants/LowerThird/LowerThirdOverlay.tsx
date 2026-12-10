import { Music } from "lucide-react";

import { OverlayIdle, OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./LowerThirdOverlay.module.scss";

/**
 * Вариант «Lower Third»: видео на весь кадр, плашка с треком в левом нижнем
 * углу — как титр в телевизионной трансляции. Ничего не перекрывает центр
 * кадра, где обычно происходит действие.
 */
export function LowerThirdOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return <OverlayIdle />;
  }

  return (
    <div className={styles.root} data-testid="sr-overlay-lower-third">
      {info.isVideoMode && <OverlayVideo className={styles.video} />}

      <div className={styles.plate}>
        <span className={styles.cover}>
          {info.artworkUrl ? (
            <img src={info.artworkUrl} alt="" />
          ) : (
            <Music size={22} aria-hidden="true" />
          )}
        </span>

        <span className={styles.body}>
          <span className={styles.title}>{info.title}</span>
          <span className={styles.meta}>
            {info.authors} · заказал {info.requester}
          </span>
          <OverlayProgress
            ratio={info.progressRatio}
            thickness={3}
            className={styles.progress}
          />
        </span>

        <span className={styles.time}>
          {info.elapsedLabel} / {info.durationLabel}
        </span>
      </div>
    </div>
  );
}
