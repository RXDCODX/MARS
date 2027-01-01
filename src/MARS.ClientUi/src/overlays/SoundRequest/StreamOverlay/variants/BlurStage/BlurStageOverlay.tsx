import { Music } from "lucide-react";

import { OverlayBackdrop, OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./BlurStageOverlay.module.scss";
import { BrowserTrackBadge } from "../../../shared";
import { RequesterInline } from "../../components/RequesterInline";

/**
 * Вариант «Blur Stage»: видео на весь кадр, подпись снизу лежит на размытой
 * обложке трека.
 *
 * Подпись получает цвет и фактуру обложки через размытие, поэтому в кадре
 * 400×400 читается как часть картинки, а не как ещё одна серая плашка.
 */
export function BlurStageOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return null;
  }

  return (
    <div
      className={styles.root}
      data-testid="sr-overlay-blur-stage"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      <OverlayVideo
        className={info.isVideoMode ? styles.video : undefined}
        isHidden={!info.isVideoMode}
      />

      {!info.isAudioOnly && (
        <div className={styles.caption}>
          <OverlayBackdrop artworkUrl={info.artworkUrl} blur={38} />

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
              {info.authors}
              {info.isBrowserTrack && info.browserTrack ? (
                <>
                  {" "}
                  · <BrowserTrackBadge view={info.browserTrack} />
                </>
              ) : (
                <>
                  {" "}
                  · заказал{" "}
                  <RequesterInline
                    requester={info.requester}
                    avatarUrl={info.requesterAvatarUrl}
                    color={info.requesterColor}
                  />
                </>
              )}
            </span>
          </span>

          <span className={styles.time}>
            {info.browserTrack
              ? info.browserTrack.timeLabel
              : info.hasDuration
                ? `${info.elapsedLabel} / ${info.durationLabel}`
                : info.elapsedLabel}
          </span>

          {info.hasDuration && (
            <OverlayProgress
              ratio={info.progressRatio}
              thickness={5}
              valueText={
                info.browserTrack
                  ? info.browserTrack.timeLabel
                  : `${info.elapsedLabel} из ${info.durationLabel}`
              }
              className={styles.progress}
            />
          )}
        </div>
      )}
    </div>
  );
}
