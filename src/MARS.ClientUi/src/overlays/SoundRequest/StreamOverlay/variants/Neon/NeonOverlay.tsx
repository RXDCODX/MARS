import { BrowserTrackBadge } from "../../../shared";
import { CustomMarquee } from "../../components/CustomMarquee";
import { RequesterInline } from "../../components/RequesterInline";
import { OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./NeonOverlay.module.scss";

/**
 * Вариант «Neon»: видео во весь кадр в неоновых дужках, название — светящаяся
 * вывеска внизу. Длинные названия едут бегущей строкой.
 */
export function NeonOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return null;
  }

  return (
    <div
      className={styles.root}
      data-testid="sr-overlay-neon"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      <OverlayVideo className={styles.video} isHidden={!info.isVideoMode} />

      {!info.isAudioOnly && (
        <>
          <div className={styles.frame} aria-hidden="true">
            <i className={`${styles.corner} ${styles.topLeft}`} />
            <i className={`${styles.corner} ${styles.topRight}`} />
            <i className={`${styles.corner} ${styles.bottomLeft}`} />
            <i className={`${styles.corner} ${styles.bottomRight}`} />
          </div>

          <div className={styles.plate}>
            <div className={styles.titleRow}>
              <CustomMarquee speed={60} trailingGapCount={3}>
                <span className={styles.title}>{info.title}</span>
              </CustomMarquee>
            </div>

            <div className={styles.metaRow}>
              <span className={styles.artist}>{info.authors}</span>
              <span className={styles.requester}>
                {info.isBrowserTrack && info.browserTrack ? (
                  <BrowserTrackBadge view={info.browserTrack} />
                ) : (
                  <>
                    заказал{" "}
                    <RequesterInline
                      requester={info.requester}
                      avatarUrl={info.requesterAvatarUrl}
                      color={info.requesterColor}
                    />
                  </>
                )}
              </span>
              <span className={styles.time}>
                {info.browserTrack
                  ? info.browserTrack.timeLabel
                  : `${info.elapsedLabel} / ${info.durationLabel}`}
              </span>
            </div>

            {info.hasDuration && (
              <OverlayProgress
                className={styles.progress}
                ratio={info.progressRatio}
                thickness={5}
                valueText={
                  info.browserTrack
                    ? info.browserTrack.timeLabel
                    : `${info.elapsedLabel} из ${info.durationLabel}`
                }
              />
            )}
          </div>
        </>
      )}
    </div>
  );
}
