import { BrowserTrackBadge } from "../../../shared";
import { RequesterInline } from "../../components/RequesterInline";
import { OverlayArtwork, OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./CassetteOverlay.module.scss";

/**
 * Вариант «Cassette»: ретро-кассета с крутящимися катушками и бумажной
 * этикеткой. Музыкальный вариант: вместо видео показывает обложку.
 */
export function CassetteOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return null;
  }

  return (
    <div
      className={styles.root}
      data-testid="sr-overlay-cassette"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      <OverlayVideo isHidden />

      {!info.isAudioOnly && (
        <div className={styles.cassette}>
          <div className={styles.label}>
            <OverlayArtwork
              artworkUrl={info.artworkUrl}
              className={styles.art}
            />
            <span className={styles.labelText}>
              <span className={styles.title}>{info.title}</span>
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
            </span>
          </div>

          <div className={styles.window} aria-hidden="true">
            <span className={styles.reel} />
            <span className={styles.tape} />
            <span className={styles.reel} />
          </div>

          <div className={styles.footer}>
            {info.hasDuration && (
              <OverlayProgress
                className={styles.progress}
                ratio={info.progressRatio}
                thickness={4}
                valueText={
                  info.browserTrack
                    ? info.browserTrack.timeLabel
                    : `${info.elapsedLabel} из ${info.durationLabel}`
                }
              />
            )}
            <span className={styles.time}>
              {info.browserTrack
                ? info.browserTrack.timeLabel
                : `${info.elapsedLabel} / ${info.durationLabel}`}
            </span>
          </div>
        </div>
      )}
    </div>
  );
}
