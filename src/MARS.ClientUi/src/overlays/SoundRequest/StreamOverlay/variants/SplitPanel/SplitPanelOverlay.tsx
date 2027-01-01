import { Music } from "lucide-react";

import { OverlayProgress, OverlayVideo } from "../player";
import { useOverlayInfo } from "../useOverlayInfo";

import styles from "./SplitPanelOverlay.module.scss";
import { BrowserTrackBadge } from "../../../shared";
import { RequesterInline } from "../../components/RequesterInline";

/**
 * Вариант «Split Panel»: видео сверху, панель с треком снизу.
 *
 * Две явные зоны вместо плашки поверх картинки: на кадре 400×400 панель
 * получает крупную обложку и крупный заголовок, а видео остаётся отдельным
 * прямоугольником без наложений.
 */
export function SplitPanelOverlay() {
  const info = useOverlayInfo();

  if (!info.hasTrack) {
    return null;
  }

  return (
    <div
      className={styles.root}
      data-testid="sr-overlay-split-panel"
      data-video-state={info.isVideoMode ? "video" : "no-video"}
    >
      <div className={styles.stage}>
        <OverlayVideo
          className={info.isVideoMode ? styles.video : undefined}
          isHidden={!info.isVideoMode}
        />
      </div>

      {!info.isAudioOnly && (
        <aside className={styles.panel}>
          <span className={styles.cover}>
            {info.artworkUrl ? (
              <img src={info.artworkUrl} alt="" />
            ) : (
              <Music size={30} aria-hidden="true" />
            )}
          </span>

          <div className={styles.info}>
            <span className={styles.title}>{info.title}</span>
            <span className={styles.authors}>{info.authors}</span>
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
          </div>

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
        </aside>
      )}
    </div>
  );
}
