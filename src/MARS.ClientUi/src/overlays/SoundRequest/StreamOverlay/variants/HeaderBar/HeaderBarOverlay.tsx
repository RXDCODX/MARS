import { Music } from "lucide-react";

import { OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./HeaderBarOverlay.module.scss";
import { BrowserTrackBadge } from "../../../shared";
import { RequesterInline } from "../../components/RequesterInline";

/**
 * Вариант «Header Bar»: крупная полоса с треком сверху, видео — под ней.
 *
 * Полоса отделена от видео границей, так что кадр 400×400 делится на две
 * читаемые зоны: информация и картинка. В отличие от «Ticker» строка здесь
 * статичная и содержит обложку.
 */
export function HeaderBarOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return null;
  }

  return (
    <div
      className={styles.root}
      data-testid="sr-overlay-header-bar"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      {!info.isAudioOnly && (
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
        </header>
      )}

      <div className={styles.stage}>
        <OverlayVideo
          className={info.isVideoMode ? styles.video : undefined}
          isHidden={!info.isVideoMode}
        />
      </div>
    </div>
  );
}
