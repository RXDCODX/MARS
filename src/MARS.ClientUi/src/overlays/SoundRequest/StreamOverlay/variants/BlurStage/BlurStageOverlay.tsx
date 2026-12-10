import { Music } from "lucide-react";

import {
  OverlayBackdrop,
  OverlayIdle,
  OverlayProgress,
  OverlayVideo,
} from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./BlurStageOverlay.module.scss";

/**
 * Вариант «Blur Stage»: видео вписано в кадр целиком, а поля заполняет
 * размытая обложка трека.
 *
 * Так вертикальные клипы и записи 4:3 не оставляют чёрных полос, и кадр
 * выглядит цельным даже в OBS с прозрачным фоном.
 */
export function BlurStageOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return <OverlayIdle />;
  }

  return (
    <div className={styles.root} data-testid="sr-overlay-blur-stage">
      <OverlayBackdrop artworkUrl={info.artworkUrl} blur={54} />

      <div className={styles.stage}>
        {info.isVideoMode ? (
          <OverlayVideo className={styles.video} />
        ) : (
          <div className={styles.audioStub}>
            <Music size={72} aria-hidden="true" />
          </div>
        )}
      </div>

      <div className={styles.caption}>
        <span className={styles.cover}>
          {info.artworkUrl ? (
            <img src={info.artworkUrl} alt="" />
          ) : (
            <Music size={18} aria-hidden="true" />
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
      </div>

      <OverlayProgress
        ratio={info.progressRatio}
        thickness={4}
        className={styles.progress}
      />
    </div>
  );
}
